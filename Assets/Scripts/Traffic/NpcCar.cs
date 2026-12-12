using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Pooled NPC traffic car. Follows the LaneNode graph kinematically
    /// (transform movement, optional kinematic Rigidbody so the player can
    /// collide with it), stops at red/amber stop lines, keeps spacing with a
    /// non-allocating spherecast ahead, yields to pedestrians, and recovers
    /// when blocked (reverse nudge, then teleport back to its lane node).
    /// Cars farther than <see cref="distantDistance"/> from the player update
    /// their AI at 5 Hz with accumulated delta time.
    /// </summary>
    public class NpcCar : MonoBehaviour
    {
        [Header("Tuning")]
        public float maxSpeed = 8f;
        public float acceleration = 5f;
        public float brakeDeceleration = 9f;
        public float turnSpeed = 110f;       // deg/s
        public float arriveRadius = 2.4f;
        public float stopLineGap = 3.2f;     // stop this far before a red line
        public float followGap = 3.4f;       // desired bumper gap
        public float sensorRange = 9f;
        public float distantDistance = 90f;
        public float blockedRecoverSeconds = 6f;
        public LayerMask obstacleMask = ~0;
        public float wheelRadius = 0.34f;

        [Header("Builder-wired (optional)")]
        public Transform player;
        public List<Transform> wheels = new List<Transform>();

        public bool IsActive { get; private set; }
        public float CurrentSpeed { get { return _speed; } }
        public LaneNode CurrentNode { get { return _currentNode; } }
        public LaneNode TargetNode { get { return _targetNode; } }
        public bool IsBlocked { get { return _blockedTimer > 0.5f; } }

        /// <summary>Raised when the car reaches a dead end and deactivates.</summary>
        public event Action<NpcCar> RouteFinished;

        private LaneNode _currentNode;
        private LaneNode _targetNode;
        private float _speed;
        private float _desiredSpeed;
        private float _blockedTimer;
        private float _reverseTimer;
        private int _recoverAttempts;
        private float _hornCooldown;
        private float _distantAccumulator;
        private float _wheelAngle;
        private Rigidbody _rb;
        private MaterialPropertyBlock _paintBlock;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (_rb != null) _rb.isKinematic = true;
            _paintBlock = new MaterialPropertyBlock();
            if (wheels == null) wheels = new List<Transform>();
            if (wheels.Count == 0) CollectWheels();
        }

        private void CollectWheels()
        {
            // Once at spawn-pool creation; descendants named Wheel*.
            Transform[] stack = new Transform[64];
            int count = 0;
            stack[count++] = transform;
            while (count > 0)
            {
                Transform node = stack[--count];
                if (node != transform && node.name.StartsWith("Wheel", StringComparison.Ordinal))
                    wheels.Add(node);
                for (int i = 0; i < node.childCount && count < stack.Length; i++)
                    stack[count++] = node.GetChild(i);
            }
        }

        public void SetPlayer(Transform playerTransform) { player = playerTransform; }

        /// <summary>Tints Body* renderers via property block (colour variants).</summary>
        public void SetColor(Color color)
        {
            if (_paintBlock == null) _paintBlock = new MaterialPropertyBlock();
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!renderers[i].name.StartsWith("Body", StringComparison.Ordinal)) continue;
                _paintBlock.Clear();
                _paintBlock.SetColor("_BaseColor", color);
                _paintBlock.SetColor("_Color", color);
                renderers[i].SetPropertyBlock(_paintBlock);
            }
        }

        /// <summary>Pool activation: place on a lane node and start driving.</summary>
        public void Activate(LaneNode start)
        {
            _currentNode = start;
            _targetNode = start != null ? start.ChooseNext() : null;
            _speed = 0f;
            _desiredSpeed = 0f;
            _blockedTimer = 0f;
            _reverseTimer = 0f;
            _recoverAttempts = 0;
            _distantAccumulator = 0f;
            IsActive = start != null && _targetNode != null;

            if (start != null)
            {
                transform.position = start.Position;
                if (_targetNode != null)
                {
                    Vector3 dir = _targetNode.Position - start.Position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }
            gameObject.SetActive(IsActive);
        }

        public void Deactivate()
        {
            IsActive = false;
            _speed = 0f;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsActive) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Distant AI at 5 Hz with accumulated time (position stays correct).
            if (player != null)
            {
                Vector3 toPlayer = transform.position - player.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > distantDistance * distantDistance)
                {
                    _distantAccumulator += dt;
                    if (_distantAccumulator < 0.2f) return;
                    dt = _distantAccumulator;
                    _distantAccumulator = 0f;
                }
                else
                {
                    _distantAccumulator = 0f;
                }
            }

            Step(dt);
        }

        private void Step(float dt)
        {
            if (_targetNode == null)
            {
                FinishRoute();
                return;
            }

            Vector3 toTarget = _targetNode.Position - transform.position;
            toTarget.y = 0f;
            float distanceToTarget = toTarget.magnitude;

            // ---- Desired speed: lane limit, signal, obstacle spacing ----
            float limit = Mathf.Min(maxSpeed, _targetNode.speedLimit > 0.1f ? _targetNode.speedLimit : maxSpeed);
            if (_currentNode != null && _currentNode.speedLimit > 0.1f)
                limit = Mathf.Min(limit, _currentNode.speedLimit);
            _desiredSpeed = limit;

            if (!_targetNode.CanProceed())
            {
                // Stop before the line; on amber, proceed if already on top of it.
                bool amberCommit = _targetNode.IsAmber() && distanceToTarget < 1.4f;
                if (!amberCommit)
                {
                    float gap = distanceToTarget - stopLineGap;
                    _desiredSpeed = gap <= 0f ? 0f : Mathf.Min(_desiredSpeed, gap * 1.2f);
                }
            }

            float obstacleGap = SenseObstacle();
            if (obstacleGap >= 0f)
            {
                if (obstacleGap <= followGap) _desiredSpeed = 0f;
                else _desiredSpeed = Mathf.Min(_desiredSpeed, (obstacleGap - followGap) * 1.4f);
            }

            // Slow for sharp turns toward the target node.
            if (distanceToTarget > 0.01f)
            {
                float alignment = Vector3.Dot(transform.forward, toTarget / distanceToTarget);
                if (alignment < 0.6f)
                    _desiredSpeed = Mathf.Min(_desiredSpeed, Mathf.Max(1.6f, limit * (alignment + 0.4f)));
            }

            // ---- Blocked recovery ----
            if (_reverseTimer > 0f)
            {
                _reverseTimer -= dt;
                _speed = Mathf.MoveTowards(_speed, -1.6f, brakeDeceleration * dt);
                transform.position += transform.forward * (_speed * dt);
                SpinWheels(dt);
                return;
            }

            bool wantsToMove = _desiredSpeed > 0.6f;
            if (wantsToMove && _speed < 0.3f && obstacleGap >= 0f && obstacleGap <= followGap + 0.4f)
            {
                // Held up by something directly ahead (player / pedestrian / car).
                _blockedTimer += dt;
                MaybeHorn(dt);
                if (_blockedTimer > blockedRecoverSeconds)
                {
                    _blockedTimer = 0f;
                    _recoverAttempts++;
                    if (_recoverAttempts >= 2)
                    {
                        // Last resort: snap back onto the lane graph.
                        _recoverAttempts = 0;
                        if (_currentNode != null)
                        {
                            transform.position = _currentNode.Position;
                            _targetNode = _currentNode.ChooseNext();
                            if (_targetNode == null) { FinishRoute(); return; }
                        }
                    }
                    else
                    {
                        _reverseTimer = 0.9f;
                    }
                }
            }
            else
            {
                _blockedTimer = Mathf.Max(0f, _blockedTimer - dt * 2f);
            }
            _hornCooldown = Mathf.Max(0f, _hornCooldown - dt);

            // ---- Speed + steering + movement ----
            float rate = _desiredSpeed > _speed ? acceleration : brakeDeceleration;
            _speed = Mathf.MoveTowards(_speed, _desiredSpeed, rate * dt);

            if (distanceToTarget > 0.05f && _speed > 0.01f)
            {
                Quaternion desiredRotation = Quaternion.LookRotation(
                    toTarget / distanceToTarget, Vector3.up);
                float maxTurn = turnSpeed * dt * Mathf.Clamp01(_speed / 3f + 0.25f);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, desiredRotation, maxTurn);
            }
            transform.position += transform.forward * (_speed * dt);
            SpinWheels(dt);

            // ---- Node arrival ----
            Vector3 afterMove = _targetNode.Position - transform.position;
            afterMove.y = 0f;
            bool arrived = afterMove.magnitude < arriveRadius;
            bool passed = Vector3.Dot(afterMove, transform.forward) < -arriveRadius;
            if (arrived || passed)
            {
                _currentNode = _targetNode;
                _targetNode = _currentNode.ChooseNext();
                _recoverAttempts = 0;
                if (_targetNode == null) FinishRoute();
            }
        }

        /// <summary>
        /// Non-allocating spherecast ahead. Returns the gap to the nearest
        /// relevant obstacle (vehicle, pedestrian, player, solid prop), or -1
        /// when the road ahead is clear. Own colliders and triggers ignored.
        /// </summary>
        private float SenseObstacle()
        {
            Vector3 origin = transform.position + Vector3.up * 1.0f + transform.forward * 1.6f;
            int hitCount = Physics.SphereCastNonAlloc(
                origin, 0.75f, transform.forward, _hits, sensorRange,
                obstacleMask, QueryTriggerInteraction.Ignore);
            float nearest = -1f;
            for (int i = 0; i < hitCount; i++)
            {
                Transform hitTransform = _hits[i].transform;
                if (hitTransform == null) continue;
                if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                // Ignore flat ground/road surfaces below bumper height.
                if (_hits[i].point.y < 0.25f && _hits[i].normal.y > 0.7f) continue;
                float gap = _hits[i].distance;
                if (nearest < 0f || gap < nearest) nearest = gap;
            }
            return nearest;
        }

        private void MaybeHorn(float dt)
        {
            if (_hornCooldown > 0f || player == null) return;
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 30f * 30f) return;
            // Only honk when the player is actually the thing in front.
            if (Vector3.Dot(transform.forward, toPlayer.normalized) < 0.7f) return;
            AudioManager audio = AudioManager.Instance;
            if (audio != null) audio.PlayAt("Horn", transform.position);
            _hornCooldown = 6f;
        }

        private void SpinWheels(float dt)
        {
            if (wheels == null || wheels.Count == 0) return;
            _wheelAngle = Mathf.Repeat(
                _wheelAngle + _speed / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg * dt, 360f);
            Quaternion rotation = Quaternion.Euler(_wheelAngle, 0f, 0f);
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i] != null) wheels[i].localRotation = rotation;
            }
        }

        private void FinishRoute()
        {
            IsActive = false;
            gameObject.SetActive(false);
            Action<NpcCar> handler = RouteFinished;
            if (handler != null) handler(this);
        }
    }
}
