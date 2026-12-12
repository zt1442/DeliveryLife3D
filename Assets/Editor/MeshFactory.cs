using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Authored shaped-geometry factory for the art polish pass (Workstream B).
    /// Replaces raw Cube/Capsule/Sphere primitives for hero assets with lathe
    /// profiles, swept tubes, rounded (beveled) boxes, torus arcs, extrusions
    /// and merged static detail (window grids, spokes, fences...).
    ///
    /// Every mesh is saved as an asset under Assets/Meshes/ and cached by key,
    /// so identical geometry is shared between prefabs/scene instances and
    /// survives prefab/scene serialization (unsaved runtime meshes would be
    /// lost on reload). <see cref="ResetForBuild"/> wipes the folder; it is
    /// called once at the start of SceneBuilder.BuildPrefabs, before any
    /// prefab or scene object references the new meshes.
    ///
    /// Conventions: forward is +Z, up is +Y. Torus rings lie in the YZ plane
    /// (axle along X) so they drop straight into wheel pivots that spin about
    /// X. All builders emit smooth analytic normals where the surface is
    /// curved and simple UVs (materials are flat matte colours).
    /// </summary>
    public static class MeshFactory
    {
        public const string MeshDir = "Assets/Meshes";

        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        /// <summary>One piece of a merged mesh: geometry + placement.</summary>
        public struct Part
        {
            public Mesh mesh;
            public Matrix4x4 matrix;
            public Part(Mesh m, Vector3 pos, Quaternion rot, Vector3 scale)
            {
                mesh = m;
                matrix = Matrix4x4.TRS(pos, rot, scale);
            }
            public Part(Mesh m, Vector3 pos)
                : this(m, pos, Quaternion.identity, Vector3.one) { }
            public Part(Mesh m, Vector3 pos, Vector3 euler)
                : this(m, pos, Quaternion.Euler(euler), Vector3.one) { }
        }

        // ------------------------------------------------------------ cache
        public static void ResetForBuild()
        {
            Cache.Clear();
            if (!AssetDatabase.IsValidFolder(MeshDir))
                AssetDatabase.CreateFolder("Assets", "Meshes");
            string[] guids = AssetDatabase.FindAssets("", new[] { MeshDir });
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p))
                    AssetDatabase.DeleteAsset(p);
            }
            AssetDatabase.Refresh();
        }

        static Mesh Save(string key, Mesh mesh)
        {
            string safe = key.Replace('/', '_').Replace('\\', '_').Replace(' ', '_');
            mesh.name = safe;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, MeshDir + "/" + safe + ".asset");
            Cache[key] = mesh;
            return mesh;
        }

        static Mesh Get(string key, Func<Mesh> build)
        {
            Mesh m;
            if (Cache.TryGetValue(key, out m) && m != null) return m;
            return Save(key, build());
        }

        static string F(float v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------ mesh assembly helper
        class Builder
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> tris = new List<int>();

            public int Add(Vector3 p, Vector3 n, Vector2 uv)
            {
                verts.Add(p); normals.Add(n); uvs.Add(uv);
                return verts.Count - 1;
            }

            public void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(b, d, c); }

            public Mesh ToMesh()
            {
                var m = new Mesh();
                if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                return m;
            }
        }

        // ------------------------------------------------------------ rounded box
        /// <summary>Box with uniformly rounded edges/corners (bevel look).</summary>
        public static Mesh RoundedBox(float w, float h, float d, float radius, int seg = 3)
        {
            radius = Mathf.Min(radius, Mathf.Min(w, Mathf.Min(h, d)) * 0.5f);
            float r = radius;
            string key = "RBox_" + F(w) + "_" + F(h) + "_" + F(d) + "_" + F(r) + "_" + seg;
            return Get(key, () =>
            {
                var b = new Builder();
                Vector3 half = new Vector3(w, h, d) * 0.5f;
                Vector3 inner = half - new Vector3(r, r, r);
                // Face table: centre, u-span, v-span with u x v = outward normal.
                Vector3[] centres =
                {
                    new Vector3(half.x, 0, 0), new Vector3(-half.x, 0, 0),
                    new Vector3(0, half.y, 0), new Vector3(0, -half.y, 0),
                    new Vector3(0, 0, half.z), new Vector3(0, 0, -half.z),
                };
                Vector3[] us =
                {
                    new Vector3(0, 0, -d), new Vector3(0, 0, d),
                    new Vector3(w, 0, 0), new Vector3(w, 0, 0),
                    new Vector3(w, 0, 0), new Vector3(-w, 0, 0),
                };
                Vector3[] vs =
                {
                    new Vector3(0, h, 0), new Vector3(0, h, 0),
                    new Vector3(0, 0, -d), new Vector3(0, 0, d),
                    new Vector3(0, h, 0), new Vector3(0, h, 0),
                };
                for (int f = 0; f < 6; f++)
                {
                    int start = b.verts.Count;
                    for (int j = 0; j <= seg; j++)
                        for (int i = 0; i <= seg; i++)
                        {
                            Vector3 p = centres[f] + us[f] * (i / (float)seg - 0.5f)
                                                  + vs[f] * (j / (float)seg - 0.5f);
                            Vector3 c = new Vector3(
                                Mathf.Clamp(p.x, -inner.x, inner.x),
                                Mathf.Clamp(p.y, -inner.y, inner.y),
                                Mathf.Clamp(p.z, -inner.z, inner.z));
                            Vector3 off = p - c;
                            Vector3 n = off.sqrMagnitude > 1e-8f ? off.normalized : Vector3.up;
                            b.Add(c + n * r, n, new Vector2(i / (float)seg, j / (float)seg));
                        }
                    for (int j = 0; j < seg; j++)
                        for (int i = 0; i < seg; i++)
                        {
                            int a = start + j * (seg + 1) + i;
                            b.Quad(a, a + 1, a + seg + 1, a + seg + 2);
                        }
                }
                return b.ToMesh();
            });
        }

        // ------------------------------------------------------------ lathe / revolve
        /// <summary>
        /// Revolve a profile (x = radius &gt;= 0, y = height, ordered
        /// bottom to top) around the Y axis. Analytic smooth normals.
        /// Radius-0 profile points close the surface at the axis.
        /// </summary>
        public static Mesh Lathe(string key, Vector2[] profile, int seg = 20)
        {
            return Get("Lathe_" + key, () =>
            {
                var b = new Builder();
                int rows = profile.Length;
                for (int i = 0; i < rows; i++)
                {
                    // Profile tangent -> in-plane outward normal (dy, -dr).
                    Vector2 prev = profile[Mathf.Max(0, i - 1)];
                    Vector2 next = profile[Mathf.Min(rows - 1, i + 1)];
                    Vector2 t = next - prev;
                    Vector2 n2 = new Vector2(t.y, -t.x);
                    if (n2.sqrMagnitude < 1e-8f) n2 = new Vector2(1f, 0f);
                    n2.Normalize();
                    for (int j = 0; j <= seg; j++)
                    {
                        float a = j / (float)seg * Mathf.PI * 2f;
                        float s = Mathf.Sin(a), c = Mathf.Cos(a);
                        b.Add(new Vector3(profile[i].x * s, profile[i].y, profile[i].x * c),
                              new Vector3(n2.x * s, n2.y, n2.x * c),
                              new Vector2(j / (float)seg, i / (float)Mathf.Max(1, rows - 1)));
                    }
                }
                for (int i = 0; i < rows - 1; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = i * (seg + 1) + j;
                        b.Quad(a, a + 1, a + seg + 1, a + seg + 2);
                    }
                return b.ToMesh();
            });
        }

        /// <summary>Ellipsoid (scaled sphere) with analytic normals.</summary>
        public static Mesh Ellipsoid(float rx, float ry, float rz, int seg = 18, int rings = 12)
        {
            string key = "Ellip_" + F(rx) + "_" + F(ry) + "_" + F(rz) + "_" + seg + "_" + rings;
            return Get(key, () =>
            {
                var b = new Builder();
                for (int i = 0; i <= rings; i++)
                {
                    float phi = i / (float)rings * Mathf.PI; // 0 top .. PI bottom
                    float y = Mathf.Cos(phi), rr = Mathf.Sin(phi);
                    for (int j = 0; j <= seg; j++)
                    {
                        float a = j / (float)seg * Mathf.PI * 2f;
                        float s = Mathf.Sin(a), c = Mathf.Cos(a);
                        Vector3 p = new Vector3(rx * rr * s, ry * y, rz * rr * c);
                        Vector3 n = new Vector3(p.x / (rx * rx), p.y / (ry * ry), p.z / (rz * rz));
                        if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
                        b.Add(p, n.normalized, new Vector2(j / (float)seg, i / (float)rings));
                    }
                }
                // Rows run top->bottom, so winding flips vs Lathe.
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = i * (seg + 1) + j;
                        b.Quad(a, a + seg + 1, a + 1, a + seg + 2);
                    }
                return b.ToMesh();
            });
        }

        /// <summary>Vertical capsule centred at origin, total height = length + 2r.</summary>
        public static Mesh CapsuleY(float r, float length, int seg = 14)
        {
            string key = "Caps_" + F(r) + "_" + F(length) + "_" + seg;
            return Get(key, () =>
            {
                var profile = new List<Vector2>();
                float half = length * 0.5f;
                for (int i = 0; i <= 4; i++)
                {
                    float a = -Mathf.PI * 0.5f + i / 4f * Mathf.PI * 0.5f;
                    profile.Add(new Vector2(Mathf.Max(0f, r * Mathf.Cos(a)), -half + r * Mathf.Sin(a)));
                }
                for (int i = 1; i <= 4; i++)
                {
                    float a = i / 4f * Mathf.PI * 0.5f;
                    profile.Add(new Vector2(Mathf.Max(0f, r * Mathf.Cos(a)), half + r * Mathf.Sin(a)));
                }
                // Reuse lathe builder through a unique temp key is wasteful; build inline.
                return LatheMesh(profile.ToArray(), seg);
            });
        }

        /// <summary>Tapered vertical tube, origin at bottom centre, rounded caps optional.</summary>
        public static Mesh TaperedY(string key, float rBottom, float rTop, float height,
            int seg = 14, bool roundBottom = false, bool roundTop = false)
        {
            return Get("Taper_" + key, () =>
            {
                var profile = new List<Vector2>();
                if (roundBottom)
                {
                    profile.Add(new Vector2(0f, -rBottom * 0.85f));
                    profile.Add(new Vector2(rBottom * 0.72f, -rBottom * 0.55f));
                }
                else profile.Add(new Vector2(0f, 0f));
                profile.Add(new Vector2(rBottom, 0f));
                profile.Add(new Vector2(Mathf.Lerp(rBottom, rTop, 0.5f), height * 0.5f));
                profile.Add(new Vector2(rTop, height));
                if (roundTop)
                {
                    profile.Add(new Vector2(rTop * 0.72f, height + rTop * 0.55f));
                    profile.Add(new Vector2(0f, height + rTop * 0.85f));
                }
                else profile.Add(new Vector2(0f, height));
                return LatheMesh(profile.ToArray(), seg);
            });
        }

        static Mesh LatheMesh(Vector2[] profile, int seg)
        {
            var b = new Builder();
            int rows = profile.Length;
            for (int i = 0; i < rows; i++)
            {
                Vector2 prev = profile[Mathf.Max(0, i - 1)];
                Vector2 next = profile[Mathf.Min(rows - 1, i + 1)];
                Vector2 t = next - prev;
                Vector2 n2 = new Vector2(t.y, -t.x);
                if (n2.sqrMagnitude < 1e-8f) n2 = new Vector2(1f, 0f);
                n2.Normalize();
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    float s = Mathf.Sin(a), c = Mathf.Cos(a);
                    b.Add(new Vector3(profile[i].x * s, profile[i].y, profile[i].x * c),
                          new Vector3(n2.x * s, n2.y, n2.x * c),
                          new Vector2(j / (float)seg, i / (float)Mathf.Max(1, rows - 1)));
                }
            }
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * (seg + 1) + j;
                    b.Quad(a, a + 1, a + seg + 1, a + seg + 2);
                }
            return b.ToMesh();
        }

        // ------------------------------------------------------------ swept tube
        /// <summary>
        /// Tube swept along a polyline (limbs, frame tubes, handlebars,
        /// straps, branches). Radius lerps r0-&gt;r1; optional rounded caps.
        /// Frames are parallel-transported to avoid twisting.
        /// </summary>
        public static Mesh Tube(string key, Vector3[] points, float r0, float r1,
            int seg = 10, bool roundCaps = true)
        {
            return Get("Tube_" + key, () =>
            {
                // Stations: centre, radius, tangent.
                var centres = new List<Vector3>();
                var radii = new List<float>();
                var tangents = new List<Vector3>();
                int n = points.Length;
                for (int i = 0; i < n; i++)
                {
                    Vector3 t;
                    if (i == 0) t = points[1] - points[0];
                    else if (i == n - 1) t = points[n - 1] - points[n - 2];
                    else t = points[i + 1] - points[i - 1];
                    tangents.Add(t.sqrMagnitude > 1e-8f ? t.normalized : Vector3.forward);
                    centres.Add(points[i]);
                    radii.Add(Mathf.Lerp(r0, r1, n == 1 ? 0f : i / (float)(n - 1)));
                }
                if (roundCaps)
                {
                    // Prepend/append hemisphere stations.
                    Vector3 t0 = tangents[0], t1 = tangents[tangents.Count - 1];
                    centres.Insert(0, points[0] - t0 * r0 * 0.55f); radii.Insert(0, r0 * 0.72f); tangents.Insert(0, t0);
                    centres.Insert(0, points[0] - t0 * r0 * 0.9f); radii.Insert(0, 0.001f); tangents.Insert(0, t0);
                    centres.Add(points[n - 1] + t1 * r1 * 0.55f); radii.Add(r1 * 0.72f); tangents.Add(t1);
                    centres.Add(points[n - 1] + t1 * r1 * 0.9f); radii.Add(0.001f); tangents.Add(t1);
                }
                var b = new Builder();
                Vector3 normal = Vector3.Cross(tangents[0],
                    Mathf.Abs(tangents[0].y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                for (int i = 0; i < centres.Count; i++)
                {
                    Vector3 t = tangents[i];
                    normal = (normal - t * Vector3.Dot(normal, t));
                    if (normal.sqrMagnitude < 1e-6f)
                        normal = Vector3.Cross(t, Vector3.up);
                    normal.Normalize();
                    Vector3 binormal = Vector3.Cross(t, normal);
                    for (int j = 0; j <= seg; j++)
                    {
                        float a = j / (float)seg * Mathf.PI * 2f;
                        Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                        b.Add(centres[i] + dir * radii[i], dir,
                              new Vector2(j / (float)seg, i / (float)Mathf.Max(1, centres.Count - 1)));
                    }
                }
                for (int i = 0; i < centres.Count - 1; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = i * (seg + 1) + j;
                        b.Quad(a, a + 1, a + seg + 1, a + seg + 2);
                    }
                return b.ToMesh();
            });
        }

        /// <summary>Straight tapered tube between two points (spokes, stays, posts).</summary>
        public static Mesh TubeBetween(string key, Vector3 a, Vector3 b, float r0, float r1,
            int seg = 8, bool roundCaps = false)
        {
            return Tube(key, new[] { a, b }, r0, r1, seg, roundCaps);
        }

        // ------------------------------------------------------------ torus (axle = X)
        /// <summary>
        /// Torus in the YZ plane (axle along X): wheel tyres/rims, mudguard
        /// arcs, steering wheels, wreaths. Arc starts at +Y and sweeps toward
        /// +Z; rotate the part to position an arc.
        /// </summary>
        public static Mesh TorusX(float ringR, float tubeR, int seg = 28, int tubeSeg = 10,
            float arcDeg = 360f)
        {
            string key = "Torus_" + F(ringR) + "_" + F(tubeR) + "_" + seg + "_" + tubeSeg + "_" + F(arcDeg);
            return Get(key, () =>
            {
                var b = new Builder();
                bool closed = arcDeg >= 359.9f;
                int steps = closed ? seg : Mathf.Max(2, Mathf.RoundToInt(seg * arcDeg / 360f));
                for (int i = 0; i <= steps; i++)
                {
                    float th = i / (float)steps * arcDeg * Mathf.Deg2Rad;
                    Vector3 centre = new Vector3(0f, ringR * Mathf.Cos(th), ringR * Mathf.Sin(th));
                    Vector3 radial = new Vector3(0f, Mathf.Cos(th), Mathf.Sin(th));
                    for (int j = 0; j <= tubeSeg; j++)
                    {
                        float ph = j / (float)tubeSeg * Mathf.PI * 2f;
                        Vector3 dir = radial * Mathf.Cos(ph) + Vector3.right * Mathf.Sin(ph);
                        b.Add(centre + dir * tubeR, dir,
                              new Vector2(i / (float)steps, j / (float)tubeSeg));
                    }
                }
                for (int i = 0; i < steps; i++)
                    for (int j = 0; j < tubeSeg; j++)
                    {
                        int a = i * (tubeSeg + 1) + j;
                        // (a, nextTheta, nextPhi) winding: outward (see header notes).
                        b.Tri(a, a + tubeSeg + 1, a + 1);
                        b.Tri(a + tubeSeg + 1, a + tubeSeg + 2, a + 1);
                    }
                return b.ToMesh();
            });
        }

        // ------------------------------------------------------------ flat shapes
        /// <summary>Flat disc facing +Z (signs, logos, plates, manholes rotated flat).</summary>
        public static Mesh Disc(float r, int seg = 24)
        {
            return Get("Disc_" + F(r) + "_" + seg, () =>
            {
                var b = new Builder();
                int centre = b.Add(Vector3.zero, Vector3.forward, new Vector2(0.5f, 0.5f));
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    b.Add(new Vector3(r * Mathf.Sin(a), r * Mathf.Cos(a), 0f), Vector3.forward,
                          new Vector2(0.5f + 0.5f * Mathf.Sin(a), 0.5f + 0.5f * Mathf.Cos(a)));
                }
                for (int j = 0; j < seg; j++) b.Tri(centre, centre + 2 + j, centre + 1 + j);
                return b.ToMesh();
            });
        }

        /// <summary>Flat ring facing +Z (pickup zones, helipad rings, wreath base).</summary>
        public static Mesh Ring(float rInner, float rOuter, int seg = 32)
        {
            return Get("Ring_" + F(rInner) + "_" + F(rOuter) + "_" + seg, () =>
            {
                var b = new Builder();
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    float s = Mathf.Sin(a), c = Mathf.Cos(a);
                    b.Add(new Vector3(rInner * s, rInner * c, 0f), Vector3.forward, new Vector2(0f, j / (float)seg));
                    b.Add(new Vector3(rOuter * s, rOuter * c, 0f), Vector3.forward, new Vector2(1f, j / (float)seg));
                }
                for (int j = 0; j < seg; j++)
                {
                    int a = j * 2;
                    b.Tri(a, a + 3, a + 1);
                    b.Tri(a, a + 2, a + 3);
                }
                return b.ToMesh();
            });
        }

        // ------------------------------------------------------------ extrusion
        /// <summary>
        /// Extrude a simple polygon (XY plane, counter-clockwise seen from
        /// +Z) along Z, centred. Ear-clipped caps, flat-shaded walls.
        /// Used for car side profiles, signs, bench sides, roof prisms.
        /// </summary>
        public static Mesh Extrude(string key, Vector2[] polygon, float depth)
        {
            return Get("Extrude_" + key, () =>
            {
                var b = new Builder();
                int n = polygon.Length;
                float hz = depth * 0.5f;
                // Caps.
                List<int> capTris = EarClip(polygon);
                int frontStart = b.verts.Count;
                for (int i = 0; i < n; i++)
                    b.Add(new Vector3(polygon[i].x, polygon[i].y, hz), Vector3.forward, polygon[i]);
                for (int i = 0; i < capTris.Count; i += 3)
                    b.Tri(frontStart + capTris[i], frontStart + capTris[i + 1], frontStart + capTris[i + 2]);
                int backStart = b.verts.Count;
                for (int i = 0; i < n; i++)
                    b.Add(new Vector3(polygon[i].x, polygon[i].y, -hz), Vector3.back, polygon[i]);
                for (int i = 0; i < capTris.Count; i += 3)
                    b.Tri(backStart + capTris[i], backStart + capTris[i + 2], backStart + capTris[i + 1]);
                // Walls.
                for (int i = 0; i < n; i++)
                {
                    Vector2 p0 = polygon[i], p1 = polygon[(i + 1) % n];
                    Vector2 edge = p1 - p0;
                    Vector3 nrm = new Vector3(edge.y, -edge.x, 0f);
                    if (nrm.sqrMagnitude < 1e-8f) continue;
                    nrm.Normalize();
                    int a = b.Add(new Vector3(p0.x, p0.y, -hz), nrm, Vector2.zero);
                    int c = b.Add(new Vector3(p1.x, p1.y, -hz), nrm, Vector2.right);
                    int d = b.Add(new Vector3(p1.x, p1.y, hz), nrm, Vector2.one);
                    int e = b.Add(new Vector3(p0.x, p0.y, hz), nrm, Vector2.up);
                    b.Tri(a, c, d);
                    b.Tri(a, d, e);
                }
                return b.ToMesh();
            });
        }

        static List<int> EarClip(Vector2[] poly)
        {
            var result = new List<int>();
            int n = poly.Length;
            if (n < 3) return result;
            // Signed area: ensure CCW index order.
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % n];
                area += p.x * q.y - q.x * p.y;
            }
            var idx = new List<int>();
            for (int i = 0; i < n; i++) idx.Add(area >= 0f ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count];
                    int i1 = idx[i];
                    int i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[i0], bpt = poly[i1], c = poly[i2];
                    float cross = (bpt.x - a.x) * (c.y - a.y) - (bpt.y - a.y) * (c.x - a.x);
                    if (cross <= 1e-9f) continue; // reflex or degenerate
                    bool ear = true;
                    for (int k = 0; k < idx.Count; k++)
                    {
                        int ik = idx[k];
                        if (ik == i0 || ik == i1 || ik == i2) continue;
                        if (PointInTri(poly[ik], a, bpt, c)) { ear = false; break; }
                    }
                    if (!ear) continue;
                    result.Add(i0); result.Add(i1); result.Add(i2);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break; // malformed polygon: fall through to fan
            }
            if (idx.Count == 3)
            {
                result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]);
            }
            else if (idx.Count > 3)
            {
                for (int i = 1; i < idx.Count - 1; i++)
                {
                    result.Add(idx[0]); result.Add(idx[i]); result.Add(idx[i + 1]);
                }
            }
            return result;
        }

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < -1e-9f || d2 < -1e-9f || d3 < -1e-9f;
            bool pos = d1 > 1e-9f || d2 > 1e-9f || d3 > 1e-9f;
            return !(neg && pos);
        }

        /// <summary>Triangular roof prism: ridge along Z, base w (X) by d (Z), height h.</summary>
        public static Mesh RoofPrism(float w, float d, float h)
        {
            string key = "RoofPrism_" + F(w) + "_" + F(d) + "_" + F(h);
            return Extrude(key, new[]
            {
                new Vector2(-w * 0.5f, 0f), new Vector2(w * 0.5f, 0f), new Vector2(0f, h),
            }, d);
        }

        /// <summary>Four-sided pyramid roof, base w by d, apex centred.</summary>
        public static Mesh Pyramid(float w, float d, float h)
        {
            string key = "Pyramid_" + F(w) + "_" + F(d) + "_" + F(h);
            return Get(key, () =>
            {
                var b = new Builder();
                Vector3[] corners =
                {
                    new Vector3(-w / 2, 0, -d / 2), new Vector3(w / 2, 0, -d / 2),
                    new Vector3(w / 2, 0, d / 2), new Vector3(-w / 2, 0, d / 2),
                };
                Vector3 apex = new Vector3(0f, h, 0f);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p0 = corners[i], p1 = corners[(i + 1) % 4];
                    Vector3 nrm = Vector3.Cross(apex - p0, p1 - p0).normalized;
                    int a = b.Add(p0, nrm, Vector2.zero);
                    int c = b.Add(p1, nrm, Vector2.right);
                    int t = b.Add(apex, nrm, new Vector2(0.5f, 1f));
                    b.Tri(a, t, c);
                }
                return b.ToMesh();
            });
        }

        // ------------------------------------------------------------ combine
        /// <summary>
        /// Merge many placed parts into one mesh (one draw call). The caller
        /// supplies a unique key; identical merges are shared.
        /// </summary>
        public static Mesh Combine(string key, List<Part> parts)
        {
            return Get("Combine_" + key, () =>
            {
                var b = new Builder();
                foreach (Part part in parts)
                {
                    if (part.mesh == null) continue;
                    Vector3[] vs = part.mesh.vertices;
                    Vector3[] ns = part.mesh.normals;
                    Vector2[] uvs = part.mesh.uv;
                    int[] ts = part.mesh.triangles;
                    Matrix4x4 normalMatrix = part.matrix.inverse.transpose;
                    int start = b.verts.Count;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        Vector3 nrm = i < ns.Length
                            ? normalMatrix.MultiplyVector(ns[i]).normalized
                            : Vector3.up;
                        b.Add(part.matrix.MultiplyPoint3x4(vs[i]), nrm,
                              i < uvs.Length ? uvs[i] : Vector2.zero);
                    }
                    for (int i = 0; i < ts.Length; i++) b.tris.Add(start + ts[i]);
                }
                return b.ToMesh();
            });
        }
    }
}
