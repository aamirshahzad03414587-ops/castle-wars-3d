using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CastleWars.Client.EditorTools
{
    /// <summary>Writes Logs/art-report.txt: model bounds, child names and clips. Used to tune ArtLibrary.</summary>
    public static class ArtReport
    {
        [MenuItem("Castle Wars/Diagnostics/Art report")]
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Art" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var b = new Bounds();
                bool first = true;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                }
                sb.AppendLine(Path.GetFileNameWithoutExtension(path) + " size=" + b.size.ToString("F2") + " center=" + b.center.ToString("F2") + " renderers=" + go.GetComponentsInChildren<Renderer>(true).Length);
                if (path.Contains("/Characters/"))
                {
                    sb.AppendLine("  children: " + string.Join(", ", go.GetComponentsInChildren<Renderer>(true).Select(r => r.name)));
                    var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).Select(c => c.name + (c.isLooping ? "*" : ""));
                    sb.AppendLine("  clips: " + string.Join(", ", clips));
                    sb.AppendLine("  animator: " + (go.GetComponent<Animator>() != null) + " avatar=" + (go.GetComponent<Animator>()?.avatar != null));
                }
            }
            File.WriteAllText("Logs/art-report.txt", sb.ToString());
            Debug.Log("[ArtReport] wrote Logs/art-report.txt");
        }
    }
}
