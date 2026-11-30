using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleWars.Client
{
    /// <summary>
    /// t86u: the region board's hex tiles as real textured prisms instead of the KayKit hex_grass models (their top
    /// faces sample the atlas' lime #D3D945 swatch and read as flat yellow on phones). Each hex gets a Poly Haven
    /// grass, trail or rock top (world-space UVs, so the texture flows across tiles), a narrow bevel and earth
    /// sides, all on device-safe KayKitAtlas Lit copies (see <see cref="GroundMesh"/>). Prisms are batched into one
    /// mesh per material, so the whole island is a handful of draw calls.
    /// </summary>
    public sealed class HexBoardMesh
    {
        private sealed class Batch
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        private readonly Dictionary<Material, Batch> _batches = new Dictionary<Material, Batch>();
        private readonly float _radius; // centre to corner (pointy-top hexes, corners on the z axis)

        public HexBoardMesh(float flatWidth) { _radius = flatWidth / Mathf.Sqrt(3f); }

        private Batch Get(Material m)
        {
            if (!_batches.TryGetValue(m, out var b)) { b = new Batch(); _batches[m] = b; }
            return b;
        }

        private Vector3 Corner(Vector3 c, int i, float r)
        {
            float a = Mathf.Deg2Rad * (90f - 60f * i);
            return c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        /// <summary>One hex: top face at <paramref name="centre"/>.y, sides down to <paramref name="bottom"/>.</summary>
        public void Prism(Vector3 centre, float bottom, Material top, Material side, float topTile, float bevel = 0.18f)
        {
            float inner = _radius * 0.95f;
            var t = Get(top);
            int o = t.V.Count;
            t.V.Add(centre); t.N.Add(Vector3.up); t.U.Add(new Vector2(centre.x, centre.z) / topTile);
            for (int i = 0; i < 6; i++)
            {
                var p = Corner(centre, i, inner);
                t.V.Add(p); t.N.Add(Vector3.up); t.U.Add(new Vector2(p.x, p.z) / topTile);
            }
            for (int i = 0; i < 6; i++) { t.T.Add(o); t.T.Add(o + 1 + i); t.T.Add(o + 1 + (i + 1) % 6); }

            var s = Get(side);
            float bevelY = centre.y - bevel;
            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                var a0 = Corner(centre, i, inner); var a1 = Corner(centre, j, inner);
                var b0 = Corner(centre, i, _radius); b0.y = bevelY; var b1 = Corner(centre, j, _radius); b1.y = bevelY;
                var c0 = b0; c0.y = bottom; var c1 = b1; c1.y = bottom;
                var outward = ((a0 + a1) * 0.5f - centre); outward.y = 0f; outward.Normalize();
                var bevelN = (outward + Vector3.up * 1.2f).normalized;
                float edge = Vector3.Distance(b0, b1);
                float u0 = i * edge / 4f, u1 = (i + 1) * edge / 4f;
                Quad(s, a0, a1, b1, b0, bevelN, new Vector2(u0, 0.05f), new Vector2(u1, 0.05f), new Vector2(u1, 0f), new Vector2(u0, 0f));
                Quad(s, b0, b1, c1, c0, outward, new Vector2(u0, bevelY / 4f), new Vector2(u1, bevelY / 4f), new Vector2(u1, bottom / 4f), new Vector2(u0, bottom / 4f));
            }
        }

        private static void Quad(Batch b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            int o = b.V.Count;
            b.V.Add(p0); b.V.Add(p1); b.V.Add(p2); b.V.Add(p3);
            for (int k = 0; k < 4; k++) b.N.Add(n);
            b.U.Add(u0); b.U.Add(u1); b.U.Add(u2); b.U.Add(u3);
            // p0..p3 run counter-clockwise seen from outside, so wind the triangles the other way (Unity's front face is clockwise)
            b.T.Add(o); b.T.Add(o + 2); b.T.Add(o + 1);
            b.T.Add(o); b.T.Add(o + 3); b.T.Add(o + 2);
        }

        public int Prisms { get; private set; }

        /// <summary>Turns the batches into child objects of <paramref name="parent"/>.</summary>
        public void Build(Transform parent, string name)
        {
            foreach (var kv in _batches)
            {
                var b = kv.Value;
                var mesh = new Mesh { name = name, indexFormat = b.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(b.V); mesh.SetNormals(b.N); mesh.SetUVs(0, b.U); mesh.SetTriangles(b.T, 0);
                mesh.RecalculateBounds(); mesh.RecalculateTangents();
                var go = new GameObject(name + " · " + kv.Key.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }
    }
}
