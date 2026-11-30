using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleWars.Client.EditorTools
{
    /// <summary>Batchmode check of the village houses: materials, textures, and a lit render of each to logs/village_*.png.</summary>
    public static class VillageProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var light = new GameObject("sun").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            var cam = new GameObject("cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.5f, 0.55f, 0.6f);
            var rt = new RenderTexture(900, 700, 24); cam.targetTexture = rt;
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { System.Environment.GetEnvironmentVariable("CW_PROBE") ?? "Assets/Resources/Art/Village" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var go = Object.Instantiate(prefab);
                go.transform.rotation = Quaternion.Euler(0, 180, 0); // same as Spawn(): overwrites root rotation
                var b = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    var m = mf.sharedMesh;
                    Debug.Log($"[vprobe] {path} mesh {m.name} v={m.vertexCount} sub={m.subMeshCount} idx={m.indexFormat} normals={m.normals.Length} uv={m.uv.Length} scale={mf.transform.lossyScale}");
                }
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                    foreach (var mat in r.sharedMaterials)
                        Debug.Log($"[vprobe] {path} mat {mat?.name} shader={mat?.shader?.name} base={(mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "-")} tex={(mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null ? mat.GetTexture("_BaseMap").name : "none")} surface={(mat != null && mat.HasProperty("_Surface") ? mat.GetFloat("_Surface") : -1)} cull={(mat != null && mat.HasProperty("_Cull") ? mat.GetFloat("_Cull") : -1)}");
                Debug.Log($"[vprobe] {path} bounds {b}");
                float s = b.extents.magnitude;
                cam.transform.position = b.center + new Vector3(1.1f, 1.0f, -1.3f).normalized * s * 2.6f;
                cam.transform.LookAt(b.center);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(900, 700, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 900, 700), 0, 0); tex.Apply();
                File.WriteAllBytes("/workspace/castlewars3d/logs/village_" + Path.GetFileNameWithoutExtension(path) + ".png", tex.EncodeToPNG());
                RenderTexture.active = null;
                Object.DestroyImmediate(go);
            }
        }
    }
}
