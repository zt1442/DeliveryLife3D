using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeliveryLife.EditorTools
{
    public static class ScreenshotTool
    {
        [MenuItem("Delivery Life/Capture Screenshots")]
        public static void Capture()
        {
            try
            {
                EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
                Directory.CreateDirectory(dir);

                var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
                Camera cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
                if (cam == null) throw new Exception("No main camera in scene");
                var player = GameObject.FindWithTag("Player");
                Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;

                // Menu backdrop: high city overview.
                Shot(cam, Path.Combine(dir, "city_overview.jpg"),
                    new Vector3(-34f, 40f, -56f), new Vector3(12f, 0f, 12f), 55f);
                // Gameplay follow framing behind the player.
                Shot(cam, Path.Combine(dir, "gameplay.jpg"),
                    playerPos + new Vector3(0f, 14f, -13f), playerPos + Vector3.up * 1.2f, 55f);
                // Intersection with signals.
                Shot(cam, Path.Combine(dir, "intersection.jpg"),
                    new Vector3(48f, 24f, -50f), new Vector3(22f, 1f, -22f), 55f);

                Debug.Log("[ScreenshotTool] Captured 3 screenshots to " + dir);
            }
            catch (Exception e)
            {
                Debug.LogError("[ScreenshotTool] FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        static void Shot(Camera cam, string path, Vector3 pos, Vector3 lookAt, float fov)
        {
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            Vector3 prevPos = cam.transform.position;
            Quaternion prevRot = cam.transform.rotation;
            float prevFov = cam.fieldOfView;
            try
            {
                cam.transform.position = pos;
                cam.transform.LookAt(lookAt);
                cam.fieldOfView = fov;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToJPG(88));
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.Log("[ScreenshotTool] " + path);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                cam.transform.position = prevPos;
                cam.transform.rotation = prevRot;
                cam.fieldOfView = prevFov;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
