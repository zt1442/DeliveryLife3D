using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Cheap ambient motion for authored environment dressing only:
    /// drifting clouds and circling bird flocks (wing pivots flap).
    /// Everything is placed by the Editor SceneBuilder; this component
    /// generates nothing at runtime, allocates nothing per frame, and
    /// updates a handful of transforms. Wired by
    /// SceneBuilder.BuildEnvironmentDetailing.
    /// </summary>
    public class AmbientLife : MonoBehaviour
    {
        [Header("Builder-wired")]
        public Transform[] clouds;
        public Transform[] birdFlocks;
        public Transform[] wingL;
        public Transform[] wingR;

        [Header("Tuning")]
        public float cloudSpeed = 1.1f;
        public float cloudWrap = 175f;
        public float flockRadius = 46f;
        public float flockSpeed = 0.055f; // rad/s
        public float flapSpeed = 9f;
        public float flapAngle = 38f;

        Vector3[] _flockCentres;
        float[] _flockPhase;
        float _time;

        void Awake()
        {
            if (birdFlocks == null) return;
            _flockCentres = new Vector3[birdFlocks.Length];
            _flockPhase = new float[birdFlocks.Length];
            for (int i = 0; i < birdFlocks.Length; i++)
            {
                if (birdFlocks[i] == null) continue;
                _flockCentres[i] = birdFlocks[i].position;
                _flockPhase[i] = i * 2.1f;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;

            if (clouds != null)
            {
                for (int i = 0; i < clouds.Length; i++)
                {
                    Transform c = clouds[i];
                    if (c == null) continue;
                    Vector3 p = c.position;
                    p.x += cloudSpeed * dt * (0.7f + (i % 4) * 0.18f);
                    if (p.x > cloudWrap) p.x = -cloudWrap;
                    c.position = p;
                }
            }

            if (birdFlocks != null && _flockCentres != null)
            {
                for (int i = 0; i < birdFlocks.Length; i++)
                {
                    Transform f = birdFlocks[i];
                    if (f == null) continue;
                    float a = _flockPhase[i] + _time * flockSpeed * (i % 2 == 0 ? 1f : -1f);
                    float r = flockRadius * (0.75f + (i % 3) * 0.22f);
                    Vector3 centre = _flockCentres[i];
                    Vector3 pos = centre + new Vector3(
                        Mathf.Cos(a) * r,
                        Mathf.Sin(_time * 0.35f + i) * 1.6f,
                        Mathf.Sin(a) * r);
                    Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    if (i % 2 != 0) tangent = -tangent;
                    f.position = pos;
                    if (tangent.sqrMagnitude > 0.001f)
                        f.rotation = Quaternion.LookRotation(tangent, Vector3.up);
                }
            }

            float flap = Mathf.Sin(_time * flapSpeed) * flapAngle;
            if (wingL != null)
                for (int i = 0; i < wingL.Length; i++)
                    if (wingL[i] != null)
                        wingL[i].localRotation = Quaternion.Euler(0f, 0f, flap);
            if (wingR != null)
                for (int i = 0; i < wingR.Length; i++)
                    if (wingR[i] != null)
                        wingR[i].localRotation = Quaternion.Euler(0f, 0f, -flap);
        }
    }
}
