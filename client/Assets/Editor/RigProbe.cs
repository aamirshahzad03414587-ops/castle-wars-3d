using UnityEngine;
namespace CastleWars.Client.EditorTools
{
    /// <summary>Batchmode diagnostic: logs where the attached weapons and the cavalry seat end up.</summary>
    public static class RigProbe
    {
        public static void Run()
        {
            foreach (var role in new[] { CharacterRole.Archer, CharacterRole.Spearman, CharacterRole.Cavalry })
            foreach (var enemy in new[] { false, true })
            {
                var rig = CharacterRig.Create(role, null, Vector3.zero, 1.9f, 0, enemy);
                Debug.Log("[probe] " + role + " enemy=" + enemy + " root=" + rig.name);
                foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.gameObject.activeInHierarchy) continue;
                    Debug.Log("[probe]   " + r.name + " " + r.GetType().Name + " bounds c=" + r.bounds.center.ToString("F2") + " s=" + r.bounds.size.ToString("F2") + " mats=" + r.sharedMaterials.Length + " first=" + (r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "null"));
                }
                Object.DestroyImmediate(rig.Mount != null ? rig.Mount.gameObject : rig.gameObject);
            }
        }
    }
}
