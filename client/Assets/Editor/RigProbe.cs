using UnityEngine;
namespace CastleWars.Client.EditorTools
{
    /// <summary>Batchmode diagnostic: logs native sizes of kit pieces.</summary>
    public static class RigProbe
    {
        public static void Run()
        {
            foreach (var p in new[] { "Neutral/wall_straight", "Neutral/wall_straight_gate", "Neutral/wall_corner_A_outside", "Neutral/fence_wood_straight", "Neutral/fence_wood_straight_gate", "Neutral/fence_stone_straight", "Buildings/building_tower_A_blue", "Buildings/building_tower_B_blue", "Buildings/building_castle_blue", "Buildings/building_home_A_blue", "Buildings/building_barracks_blue", "Tiles/hex_grass" })
            {
                var go = ArtLibrary.Spawn(p, null, Vector3.zero, 1f, 0f, null);
                var b = ArtLibrary.LocalBounds(go);
                Debug.Log("[probe] " + p + " size=" + b.size.ToString("F2") + " center=" + b.center.ToString("F2"));
                Object.DestroyImmediate(go);
            }
        }
    }
}
