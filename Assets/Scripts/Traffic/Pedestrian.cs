using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Pooled pedestrian walking a sidewalk waypoint loop (route assigned by
    /// TrafficManager from authored sidewalk nodes). At a marked crossing
    /// waypoint the pedestrian waits at the curb until the signal allows
    /// crossing in its travel direction. Procedural bob + limb swing over
    /// optional Body/ArmL/ArmR/LegL/LegR pivots (missing pivots are skipped).
    /// Distant pedestrians update at 5 Hz with accumulated delta time.
    /// </summary>
    public class Pedestrian : MonoBehaviour
    {
        [Header("Tuning")]
        public float walkSpeed = 1.4f;
        public float arriveRadius = 0.6f;
        public float turnSpeed = 240f; // deg/s
        public float distantDistance = 90f;

        [Header("Builder-wired (optional)")]
        public Transform player;
        public Transform body;
        public Transform armL;
        public Transform armR;
        public Transform legL;
        public Transform legR;

        [Header("Animated visual (optional, Kenney Mini)")]
        public Animator animator;

        [Header("Crossing (optional)")]
        public TrafficLightController crossingLight;
        public int crossingApproach;        // 0 = travels NS, 1 = travels EW
        public int crossingWaypointIndex = -1; // far-side waypoint; wait before heading to it

        /// <summary>Sidewalk route (shared list owned by TrafficManager).</summary>
        public List<Transform> route;

        /// <summary>Variant pool index set by TrafficManager (-1 = main pool).</summary>
        [System.NonSerialized] public int poolIndex = -1;

        public bool IsActive { get; private set; }
        public bool IsWaiting { get; private set; }
        public int TargetIndex { get { return _targetIndex; } }

        private int _targetIndex;
        private float _speed;
        private float _phase;
        private float _distantAccumulator;
        private Vector3 _bodyBasePos;
        private Quaternion _armLBase, _armRBase, _legLBase, _legRBase;
        private bool _pivotsCached;

        private bool _animatorWalking;

        private void Awake()
        {
            CachePivots();
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                // NPC sim levels: far peds stop skinning updates
                // (Animator culling) while movement continues at 5 Hz.
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        private void SetAnimatorWalking(bool walking)
        {
            if (animator == null || walking == _animatorWalking) return;
            _animatorWalking = walking;
            animator.SetBool("Walking", walking);
        }

        private void CachePivots()
        {
            if (_pivotsCached) return;
            _pivotsCached = true;
            body = Resolve(body, "Body");
            armL = Resolve(armL, "ArmL");
            armR = Resolve(armR, "ArmR");
            legL = Resolve(legL, "LegL");
            legR = Resolve(legR, "LegR");
            if (body != null) _bodyBasePos = body.localPosition;
            if (armL != null) _armLBase = armL.localRotation;
            if (armR != null) _armRBase = armR.localRotation;
            if (legL != null) _legLBase = legL.localRotation;
            if (legR != null) _legRBase = legR.localRotation;
        }

        private Transform Resolve(Transform wired, string pivotName)
        {
            if (wired != null) return wired;
            Transform[] stack = new Transform[32];
            int count = 0;
            stack[count++] = transform;
            while (count > 0)
            {
                Transform node = stack[--count];
                if (node != transform && node.name == pivotName) return node;
                for (int i = 0; i < node.childCount && count < stack.Length; i++)
                    stack[count++] = node.GetChild(i);
            }
            return null;
        }

        public void SetPlayer(Transform playerTransform) { player = playerTransform; }

        /// <summary>Pool activation on a sidewalk route at a start waypoint.</summary>
        public void Activate(List<Transform> routePoints, int startIndex)
        {
            CachePivots();
            route = routePoints;
            IsActive = route != null && route.Count >= 2;
            IsWaiting = false;
            _distantAccumulator = 0f;
            _speed = walkSpeed * UnityEngine.Random.Range(0.85f, 1.15f);
            _phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            if (IsActive)
            {
                int start = ((startIndex % route.Count) + route.Count) % route.Count;
                transform.position = route[start].position;
                _targetIndex = (start + 1) % route.Count;
                FaceToward(route[_targetIndex].position, 1f);
            }
            gameObject.SetActive(IsActive);
        }

        public void Deactivate()
        {
            IsActive = false;
            IsWaiting = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsActive || route == null || route.Count < 2) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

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
            Transform target = route[_targetIndex];
            if (target == null)
            {
                _targetIndex = (_targetIndex + 1) % route.Count;
                return;
            }

            // Wait at the curb before a signalised crossing.
            IsWaiting = _targetIndex == crossingWaypointIndex
                && crossingLight != null
                && !CanCrossNow();
            if (IsWaiting)
            {
                SetAnimatorWalking(false);
                Animate(dt, 0f);
                return;
            }

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance < arriveRadius)
            {
                _targetIndex = (_targetIndex + 1) % route.Count;
                return;
            }

            FaceToward(target.position, dt);
            float step = Mathf.Min(_speed * dt, distance);
            transform.position += (toTarget / distance) * step;
            SetAnimatorWalking(true);
            Animate(dt, 1f);
        }

        private bool CanCrossNow()
        {
            if (crossingLight == null) return true;
            return crossingApproach == 0
                ? crossingLight.PedestriansCanCrossNS
                : crossingLight.PedestriansCanCrossEW;
        }

        private void FaceToward(Vector3 point, float dt)
        {
            Vector3 dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion desired = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = dt >= 1f
                ? desired
                : Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * dt);
        }

        private void Animate(float dt, float moveBlend)
        {
            _phase += dt * 6.5f * moveBlend;
            float sin = Mathf.Sin(_phase);
            if (body != null)
            {
                float bob = Mathf.Abs(sin) * 0.05f * moveBlend;
                body.localPosition = _bodyBasePos + new Vector3(0f, bob, 0f);
            }
            float armSwing = sin * 24f * moveBlend;
            float legSwing = sin * 30f * moveBlend;
            if (armL != null) armL.localRotation = _armLBase * Quaternion.Euler(armSwing, 0f, 0f);
            if (armR != null) armR.localRotation = _armRBase * Quaternion.Euler(-armSwing, 0f, 0f);
            if (legL != null) legL.localRotation = _legLBase * Quaternion.Euler(-legSwing, 0f, 0f);
            if (legR != null) legR.localRotation = _legRBase * Quaternion.Euler(legSwing, 0f, 0f);
        }
    }
}
