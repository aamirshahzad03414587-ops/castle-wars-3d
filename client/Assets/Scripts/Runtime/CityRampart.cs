using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// The curtain wall around the whole building grid, built from the stone castle pieces (tools/build_castle.py).
    /// It grows with the City Walls hall: a broken low ring while the hall is missing, a full wall
    /// once it stands, corner towers from stage 2 and mid-wall towers with banners from stage 4.
    /// The gate sits where the south road leaves the city, beyond the river grounds (t88u).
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

        // Stone pieces from Resources/Art/Castle (tools/build_castle.py) are modelled in metres:
        // the wall is 6 m long and 7.8 m tall, the round tower 6 m across, the gatehouse 14 m wide.
        private const float WallLength = 6f, HeightScale = 0.42f;

        private void Raise(int wallLevel)
        {
            int stage = wallLevel <= 0 ? 0 : CastleWars.Simulation.BuildingCatalog.VisualStage(wallLevel);
            // M10c: the ring follows the unlocked land and moves out with every land unlock
            float min = CityTerrain.LandMin - Margin, max = CityTerrain.LandMax + Margin;
            // t88u: the south wall stands beyond the river grounds; the river passes the east and west walls under water gates
            float south = CityTerrain.SouthWallZ;
            // t91u: always one closed ring of matched segments (no ruined gaps), a tower on every corner, one gatehouse;
            // the wall level only raises the wall and adds mid-wall towers
            float height = (stage <= 1 ? 0.8f : 1f) * HeightScale;
            var corners = new[] { new Vector3(min, 0f, south), new Vector3(max, 0f, south), new Vector3(max, 0f, max), new Vector3(min, 0f, max) };
            // one segment length for the whole ring, so every piece has the same scale
            float target = SegmentLength;
            float scale = target / WallLength;
            for (int side = 0; side < 4; side++)
            {
                var a = corners[side];
                var b = corners[(side + 1) % 4];
                float span = Vector3.Distance(a, b);
                int count = Mathf.Max(4, Mathf.RoundToInt(span / target));
                float seg = span / count;
                var dir = (b - a).normalized;
                // the stone pieces' outer face is their local -Z, so turn it to face away from the city
                float yaw = Quaternion.LookRotation(-Vector3.Cross(Vector3.up, dir)).eulerAngles.y;
                int towerEvery = stage >= 4 ? 4 : stage >= 2 ? 6 : 0;
                for (int i = 0; i < count; i++)
                {
                    var p = a + dir * (seg * (i + 0.5f));
                    bool water = side % 2 == 1 && CityTerrain.RiverDistance(p.x, p.z) < CityTerrain.RiverValley + seg * 0.5f;
                    p.y = water ? 0f : Ground(p) - 0.25f; // sunk a little so no edge floats on a slope
                    bool gate = side == 0 && Mathf.Abs(p.x - GateX) < seg * 0.5f;
                    if (gate)
                    {
                        var g = ArtLibrary.Spawn("Castle/Castle_Gate", transform, p, 1f, yaw, null);
                        float gs = seg * 1.5f / 14.1f;
                        g.transform.localScale = new Vector3(gs, gs * 0.85f, gs);
                        continue;
                    }
                    // sides join without seams: each piece is stretched to its exact segment plus a small overlap
                    var piece = ArtLibrary.Spawn(water ? "Estate/Estate_WaterGate" : "Castle/Castle_Wall", transform, p, 1f, yaw, null);
                    piece.transform.localScale = new Vector3(seg / WallLength * 1.06f, scale * height * 1.08f, scale * 0.8f);
                    bool nearGate = side == 0 && Mathf.Abs(p.x - GateX) < seg * 2.5f;
                    if (towerEvery > 0 && i > 0 && i < count - 1 && i % towerEvery == 0 && !water && !nearGate)
                        Tower(a + dir * (seg * i), "Castle/Castle_Tower", scale * 0.7f, yaw);
                }
                Tower(a, "Castle/Castle_Tower", scale * (stage >= 2 ? 0.85f : 0.75f), yaw);
            }
        }

        private void Tower(Vector3 p, string model, float scale, float yaw)
        {
            p.y = Ground(p) - 0.25f;
            var t = ArtLibrary.Spawn(model, transform, p, 1f, yaw, null);
            float squat = HeightScale * 1.25f;
            t.transform.localScale = new Vector3(scale, scale * squat, scale);
        }

        private static float Ground(Vector3 p)
        {
            return CityTerrain.Instance != null ? CityTerrain.Instance.HeightAt(p) - 0.05f : 0f;
        }

        internal static int Hash(int v)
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
