using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleWars.Client
{
    /// <summary>
    /// t83u/t84u: the valley ground drawn as ordinary meshes instead of the Unity terrain renderer. A grass sheet follows
    /// the terrain heights, and dirt lanes and cobbled streets lie on top as their own meshes, cut out of the same
    /// paint weights with marching squares so their edges are smooth. Every piece uses the same URP Lit material set-up
    /// as the buildings (a base texture, no extra keywords), so a phone build always has the shader variant it needs:
    /// the terrain shader's runtime keywords were the likely reason the ground drew pale on a real phone.
    /// Textures: Poly Haven CC0 (aerial grass rock, rocky trail, cobblestone floor 08).
    /// </summary>
    public static class GroundMesh
    {
        public const float GrassTile = 7f, DirtTile = 5f, CobbleTile = 3.2f;
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        public static Material Ground(string texture, Color tint) => Textured("Art/Terrain/" + texture, tint);

        /// <summary>A device-safe Lit copy with a base texture from Resources (any folder) and a tint.</summary>
        public static Material Textured(string resource, Color tint)
        {
            string texture = System.IO.Path.GetFileName(resource);
            string key = resource + "#" + ColorUtility.ToHtmlStringRGB(tint);
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(ArtLibrary.Material("KayKitAtlas")) { name = "Ground " + texture };
            if (ArtLibrary.Lowpoly)
            {
                // t94u: one flat palette, no photo textures (docs/ART.md)
                var flat = Flat(texture) * Color.Lerp(Color.white, tint, 0.35f);
                flat.a = 1f;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
                m.mainTexture = Texture2D.whiteTexture;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", flat); else m.color = flat;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
                Mats[key] = m;
                return m;
            }
            var tex = Resources.Load<Texture2D>(resource);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint); else m.color = tint;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            Mats[key] = m;
            return m;
        }

        /// <summary>The art bible's ground colours, by the old texture's name.</summary>
        public static Color Flat(string texture)
        {
            string t = texture.ToLowerInvariant();
            if (t.Contains("grass")) return new Color(0.42f, 0.62f, 0.26f);
            if (t.Contains("wood")) return new Color(0.52f, 0.34f, 0.19f);
            if (t.Contains("blocks") || t.Contains("slates")) return new Color(0.62f, 0.60f, 0.56f);
            if (t.Contains("cobble")) return new Color(0.70f, 0.67f, 0.60f);
            if (t.Contains("snow")) return new Color(0.93f, 0.96f, 1f);
            if (t.Contains("sand")) return new Color(0.91f, 0.78f, 0.54f);
            if (t.Contains("mud")) return new Color(0.45f, 0.35f, 0.24f);
            if (t.Contains("rock") || t.Contains("trail")) return new Color(0.66f, 0.52f, 0.36f);
            return new Color(0.6f, 0.55f, 0.48f);
        }

        public static Material Grass => Ground("aerial_grass_rock_diff_1k", new Color(0.74f, 1.0f, 0.52f));
        public static Material Dirt => Ground("rocky_trail_diff_1k", new Color(0.95f, 0.90f, 0.84f));
        public static Material Cobble => Ground("cobblestone_floor_08_diff_1k", new Color(0.95f, 0.94f, 0.92f));

        /// <summary>The grass sheet over the whole terrain, one vertex every <paramref name="step"/> metres.</summary>
        public static GameObject Base(Transform parent, Terrain terrain, float step = 2f)
        {
            var data = terrain.terrainData; var origin = terrain.transform.position; float size = data.size.x;
            int n = Mathf.RoundToInt(size / step) + 1;
            var verts = new Vector3[n * n]; var normals = new Vector3[n * n]; var uvs = new Vector2[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)(n - 1), v = j / (float)(n - 1);
                    var p = new Vector3(origin.x + u * size, 0f, origin.z + v * size);
                    p.y = data.GetInterpolatedHeight(u, v) + origin.y;
                    int k = j * n + i;
                    verts[k] = p; normals[k] = data.GetInterpolatedNormal(u, v); uvs[k] = new Vector2(p.x, p.z) / GrassTile;
                }
            var tris = new int[(n - 1) * (n - 1) * 6]; int t = 0;
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            var mesh = new Mesh { name = "Valley grass", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.normals = normals; mesh.uv = uvs; mesh.triangles = tris; mesh.RecalculateBounds();
            return Make(parent, "Ground grass", mesh, Grass);
        }

        /// <summary>One paint layer (weights per alphamap texel) as a mesh lifted a few centimetres above the grass:
        /// every sample cell where the weight crosses <paramref name="threshold"/> is cut by marching squares.</summary>
        public static GameObject Overlay(Transform parent, string name, Terrain terrain, System.Func<int, int, float> weight, int res, int step, float threshold, float lift, float tile, Material material)
        {
            var data = terrain.terrainData; var origin = terrain.transform.position; float size = data.size.x;
            int n = res / step;
            var w = new float[n + 1, n + 1];
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) w[i, j] = weight(Mathf.Min(res - 1, i * step), Mathf.Min(res - 1, j * step));
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var poly = new List<Vector2>(8);
            float cell = size / n;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float w0 = w[i, j], w1 = w[i + 1, j], w2 = w[i + 1, j + 1], w3 = w[i, j + 1];
                    bool in0 = w0 >= threshold, in1 = w1 >= threshold, in2 = w2 >= threshold, in3 = w3 >= threshold;
                    if (!in0 && !in1 && !in2 && !in3) continue;
                    poly.Clear();
                    Walk(poly, in0, in1, w0, w1, new Vector2(i, j), new Vector2(i + 1, j), threshold);
                    Walk(poly, in1, in2, w1, w2, new Vector2(i + 1, j), new Vector2(i + 1, j + 1), threshold);
                    Walk(poly, in2, in3, w2, w3, new Vector2(i + 1, j + 1), new Vector2(i, j + 1), threshold);
                    Walk(poly, in3, in0, w3, w0, new Vector2(i, j + 1), new Vector2(i, j), threshold);
                    if (poly.Count < 3) continue;
                    int start = verts.Count;
                    foreach (var g in poly)
                    {
                        float u = g.x / n, v = g.y / n;
                        var p = new Vector3(origin.x + u * size, data.GetInterpolatedHeight(u, v) + origin.y + lift, origin.z + v * size);
                        verts.Add(p); normals.Add(data.GetInterpolatedNormal(u, v)); uvs.Add(new Vector2(p.x, p.z) / tile);
                    }
                    for (int k = 1; k < poly.Count - 1; k++) { tris.Add(start); tris.Add(start + k + 1); tris.Add(start + k); }
                }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            return Make(parent, name, mesh, material);
        }

        /// <summary>Marching squares along one cell edge: the start corner if it is inside, then the crossing if the edge crosses.</summary>
        private static void Walk(List<Vector2> poly, bool inA, bool inB, float wa, float wb, Vector2 a, Vector2 b, float t)
        {
            if (inA) poly.Add(a);
            if (inA != inB) poly.Add(Vector2.Lerp(a, b, Mathf.Clamp01((t - wa) / (wb - wa))));
        }

        private static GameObject Make(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }
    }
}
