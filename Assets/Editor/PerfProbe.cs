using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.Profiling;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace DeliveryLife.EditorTools
{
    /// <summary>
    /// Repeatable Editor Play-mode performance probe (reconstruction
    /// before/after measurement, same ProfilerRecorder method as the
    /// Phase 1 audit): 640x480, StartGameplay, Gas held through a real
    /// dispatched pointer press, 120 frames sampled. Numbers are Editor
    /// software-rendering (llvmpipe) — draw calls / triangles / batches
    /// transfer to WebGL, frame ms does NOT.
    /// Label read from Logs/perf_label.txt (default "probe").
    /// Output: Logs/perf_&lt;label&gt;.txt. No -quit; exits itself.
    /// </summary>
    [InitializeOnLoad]
    public static class PerfProbe
    {
        static readonly List<string> lines = new List<string>();
        static int frame;
        static double startTime;
        static bool started;
        static ProfilerRecorder drawCalls, batches, setPass, tris, verts, shadowCasters, gcAlloc;
        static readonly List<float> frameMs = new List<float>();
        static float lastRealtime;
        static string label = "probe";
        static bool gasPressed;
        static int lastPlayerFrame = -1;

        static PerfProbe()
        {
            if (SessionState.GetBool("PerfProbeArmed", false)
                && EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool("PerfProbeArmed", false);
                string labelPath = Path.Combine(Directory.GetCurrentDirectory(),
                    "Logs/perf_label.txt");
                if (File.Exists(labelPath))
                    label = File.ReadAllText(labelPath).Trim();
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("Delivery Life/Run Perf Probe")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            SessionState.SetBool("PerfProbeArmed", true);
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            try { TickInner(); }
            catch (Exception e)
            {
                lines.Add("EXCEPTION " + e);
                Finish(1);
            }
        }

        static void TickInner()
        {
            if (!started)
            {
                if (GameBootstrap.Instance == null || !GameBootstrap.Instance.FlowComplete)
                    return;
                Screen.SetResolution(640, 480, false);
                GameBootstrap.Instance.StartGameplay();
                Profiler.enabled = true;
                drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
                shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
                gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                started = true; gasPressed = false;
                frame = 0;
                startTime = Time.realtimeSinceStartup;
                lastRealtime = Time.realtimeSinceStartup;
                lines.Add("StartGameplay called label=" + label);
                CountScene();
                return;
            }

            // EditorApplication.update can tick far faster than rendered
            // frames in batchmode; count real player frames only.
            if (Time.frameCount == lastPlayerFrame) return;
            lastPlayerFrame = Time.frameCount;
            frame++;
            float now = Time.realtimeSinceStartup;
            if (frame > 10) frameMs.Add((now - lastRealtime) * 1000f);
            lastRealtime = now;

            if (!gasPressed && frame >= 5 && frame <= 60) gasPressed = PressGas();
            if (frame % 20 == 0)
            {
                lines.Add("frame " + frame
                    + " unityStatsDrawCalls=" + UnityStats.drawCalls
                    + " unityStatsBatches=" + UnityStats.batches
                    + " unityStatsSetPass=" + UnityStats.setPassCalls
                    + " unityStatsTris=" + UnityStats.triangles
                    + " unityStatsVerts=" + UnityStats.vertices
                    + " unityStatsShadowCasters=" + UnityStats.shadowCasters
                    + " drawCalls=" + drawCalls.LastValue
                    + " setPass=" + setPass.LastValue
                    + " batches=" + batches.LastValue
                    + " tris=" + tris.LastValue
                    + " verts=" + verts.LastValue
                    + " shadowCasters=" + shadowCasters.LastValue
                    + " gcAllocFrame=" + gcAlloc.LastValue
                    + " screen=" + Screen.width + "x" + Screen.height
                    + " speed=" + (GameBootstrap.Instance.vehicle != null
                        ? GameBootstrap.Instance.vehicle.SpeedMs.ToString("F1") : "?"));
            }
            if (frame >= 120)
            {
                frameMs.Sort();
                float avg = 0f;
                foreach (float ms in frameMs) avg += ms;
                avg = frameMs.Count > 0 ? avg / frameMs.Count : 0f;
                float median = frameMs.Count > 0 ? frameMs[frameMs.Count / 2] : 0f;
                float p95 = frameMs.Count > 0
                    ? frameMs[Mathf.Min(frameMs.Count - 1, (int)(frameMs.Count * 0.95f))] : 0f;
                lines.Add("PROFILE frames=120 elapsedRealtime="
                    + (Time.realtimeSinceStartup - startTime).ToString("F1")
                    + " frameMs avg=" + avg.ToString("F1")
                    + " median=" + median.ToString("F1")
                    + " p95=" + p95.ToString("F1")
                    + " drawCalls(last)=" + drawCalls.LastValue
                    + " setPass=" + setPass.LastValue
                    + " batches(last)=" + batches.LastValue
                    + " tris(last)=" + tris.LastValue
                    + " gcAlloc(last)=" + gcAlloc.LastValue);
                CountVisible();
                Finish(0);
            }
        }

        static void CountScene()
        {
            int renderers = 0, enabled = 0, casters = 0, lodGroups = 0, cameras = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                renderers++;
                if (r.enabled && r.gameObject.activeInHierarchy)
                {
                    enabled++;
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                        casters++;
                }
            }
            lodGroups = UnityEngine.Object.FindObjectsByType<LODGroup>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            cameras = UnityEngine.Object.FindObjectsByType<Camera>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            lines.Add("scene renderers=" + renderers + " enabledActive=" + enabled
                + " shadowCastersEnabled=" + casters + " lodGroups=" + lodGroups
                + " cameras=" + cameras
                + " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);
        }

        // Batchmode Game view does not render, so ProfilerRecorder/
        // UnityStats render counters stay 0. Measured alternative:
        // frustum-test every enabled renderer against the gameplay
        // camera at sample time and sum mesh triangles (LOD0/non-LOD
        // only; LOD1+ never draws together with LOD0). This is an
        // upper bound on visible draw calls before SRP batching.
        static void CountVisible()
        {
            var cam = Camera.main;
            if (cam == null) { lines.Add("visible: no main camera"); return; }
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var lod0 = new HashSet<Renderer>();
            var lodAny = new HashSet<Renderer>();
            foreach (var g in UnityEngine.Object.FindObjectsByType<LODGroup>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var lods = g.GetLODs();
                for (int i = 0; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                    {
                        if (r == null) continue;
                        lodAny.Add(r);
                        if (i == 0) lod0.Add(r);
                    }
            }
            int visible = 0;
            long tris = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (lodAny.Contains(r) && !lod0.Contains(r)) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                visible++;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    tris += (long)mf.sharedMesh.GetIndexCount(0) / 3;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null && smr.sharedMesh != null)
                    tris += (long)smr.sharedMesh.GetIndexCount(0) / 3;
            }
            lines.Add("visibleFrustumRenderers=" + visible
                + " visibleTrianglesLOD0=" + tris
                + " cameraPos=" + cam.transform.position);
        }

        static bool PressGas()
        {
            // Real pointer press on the Gas TouchButton (same dispatch
            // path as RealDragPlayModeTest) so the bicycle drives
            // straight while sampling, like the audit sample.
            foreach (var tb in UnityEngine.Object.FindObjectsByType<TouchButton>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!tb.gameObject.activeInHierarchy) continue;
                if (tb.action != "Throttle") continue;
                var rt = tb.transform as RectTransform;
                if (rt == null) continue;
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                Vector2 center = RectTransformUtility.WorldToScreenPoint(
                    null, (corners[0] + corners[2]) * 0.5f);
                var ped = new PointerEventData(EventSystem.current)
                {
                    pointerId = 7,
                    position = center,
                    button = PointerEventData.InputButton.Left,
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(ped, hits);
                GameObject target = hits.Count > 0 ? hits[0].gameObject : tb.gameObject;
                ped.pointerPressRaycast = hits.Count > 0 ? hits[0] : new RaycastResult();
                ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerDownHandler);
                lines.Add("gas pointerDown dispatched to " + target.name
                    + " at " + center + " frame=" + frame);
                return true;
            }
            return false;
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "perf_" + label + ".txt");
            File.WriteAllLines(path, lines.ToArray());
            foreach (string l in lines) Debug.Log("[PerfProbe] " + l);
            Debug.Log("[PerfProbe] wrote " + path);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
