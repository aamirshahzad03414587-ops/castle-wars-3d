using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CastleWars.Client.EditorTools
{
    /// <summary>Batchmode check that the realistic humans import as valid Humanoid avatars and the UAL clips exist.</summary>
    public static class HumanProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh();
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Art/Humans", "Assets/Resources/Art/Anim" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).Select(c => c.name + (c.isLooping ? "*" : "")).ToArray();
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var b = new Bounds();
                foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                var mats = go.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name + ":" + m.shader.name).Distinct();
                Debug.Log($"[probe] {path} avatar={(avatar != null ? avatar.isValid + "/" + avatar.isHuman : "none")} size={b.size} clips={clips.Length} {string.Join(",", clips)} mats={string.Join(",", mats)}");
            }
        }
    }
}
