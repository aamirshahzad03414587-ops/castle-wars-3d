using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// The curtain wall around the whole building grid, built from the kit's stone wall pieces.
    /// It grows with the City Walls hall: a broken low ring while the hall is missing, a full wall
    /// once it stands, corner towers from stage 2 and mid-wall towers with banners from stage 4.
    /// The gate sits where the south road leaves the city.
    /// </summary>
    public sealed class CityRampart : MonoBehaviour
    {
        public const float Margin = 2.6f;
        public const float SegmentLength = 4.4f;

        public static CityRampart Build(Transform parent, int wallLevel)
        {
            var go = new GameObject("City rampart");
            go.transform.SetParent(parent, false);
            var rampart = go.AddComponent<CityRampart>();
            rampart.Raise(wallLevel);
            return rampart;
        }

        public static float GateX => CityTerrain.Center.x;

        private void Raise(int wallLevel)
        {
            int stage = wallLevel <= 0 ? 0 : CastleWars.Simulation.BuildingCatalog.VisualStage(wallLevel);
            float size = CastleWars.Simulation.CityGrid.Size * CityTerrain.Cell;
            float min = -Margin, max = size + Margin;
            float span = max - min;
            int count = Mathf.Max(4, Mathf.RoundToInt(span / SegmentLength));
            float seg = span / count;
            float scale = seg / 2f; // the kit wall piece is 2 units long
            float height = stage == 0 ? 0.55f : 1f;
            var corners = new[] { new Vector3(min, 0f, min), new Vector3(max, 0f, min), new Vector3(max, 0f, max), new Vector3(min, 0f, max) };
            for (int side = 0; side < 4; side++)
            {
                var a = corners[side];
                var b = corners[(side + 1) % 4];
                var dir = (b - a).normalized;
                float yaw = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir)).eulerAngles.y;
                for (int i = 0; i < count; i++)
                {
                    var p = a + dir * (seg * (i + 0.5f));
                    p.y = Ground(p);
                    bool gate = side == 0 && Mathf.Abs(p.x - GateX) < seg * 0.5f;
                    // a ruined ring has gaps
                    if (stage == 0 && !gate && Hash(side * 97 + i) % 3 == 0) continue;
                    var piece = ArtLibrary.Spawn(gate ? "Neutral/wall_straight_gate" : "Neutral/wall_straight", transform, p, 1f, yaw);
                    piece.transform.localScale = new Vector3(scale, scale * height, scale);
                    if (stage >= 4 && !gate && i == count / 2 && side != 0) Tower(p, "Buildings/building_tower_B_blue", scale * 0.95f, yaw, true);
                }
                if (stage >= 2) Tower(a, stage >= 5 ? "Buildings/building_tower_B_blue" : "Buildings/building_tower_A_blue", scale * 1.05f, yaw, stage >= 4);
                else if (stage == 1) Tower(a, "Buildings/building_tower_base_blue", scale * 1.1f, yaw, false);
            }
            if (stage >= 3)
            {
                // gate towers either side of the south gate
                Tower(new Vector3(GateX - seg * 0.75f, 0f, min), "Buildings/building_tower_A_blue", scale * 0.8f, 0f, stage >= 5);
                Tower(new Vector3(GateX + seg * 0.75f, 0f, min), "Buildings/building_tower_A_blue", scale * 0.8f, 0f, stage >= 5);
            }
        }

        private void Tower(Vector3 p, string model, float scale, float yaw, bool flag)
        {
            p.y = Ground(p);
            ArtLibrary.Spawn(model, transform, p, scale, yaw);
            if (flag) ArtLibrary.Spawn("Props/flag_blue", transform, p + Vector3.up * scale * 2.3f, scale * 0.9f, yaw);
        }

        private static float Ground(Vector3 p)
        {
            return CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(p) - 0.05f : 0f;
        }

        private static int Hash(int v)
        {
            unchecked
            {
                v = (v ^ 61) ^ (v >> 16);
                v *= 9;
                v ^= v >> 4;
                v *= 0x27d4eb2d;
                v ^= v >> 15;
                return v & 0x7fffffff;
            }
        }
    }
}
