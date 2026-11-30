using System.Collections.Generic;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Procedural stand-ins. Every mesh created here is a temporary asset.
    /// Replace the pieces described in docs/ASSETS.md. Do not ship these meshes.
    /// </summary>
    public sealed class TemporaryVisual : MonoBehaviour
    {
        public string ReplacementNote;
    }

    public static class CityMaterials
    {
        public static Material Make(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }
    }

    public sealed class CityTerrain : MonoBehaviour
    {
        public const float Cell = 2f;

        public static CityTerrain Create()
        {
            var root = new GameObject("Terrain");
            var terrain = root.AddComponent<CityTerrain>();
            var mesh = BuildMesh();
            var filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CityMaterials.Make(new Color(0.34f, 0.42f, 0.24f));
            var collider = root.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            var layer = LayerMask.NameToLayer("Terrain");
            if (layer >= 0) root.layer = layer;
            root.AddComponent<TemporaryVisual>().ReplacementNote = "Replace this heightfield with authored terrain. It is a deterministic hash, not a finished landscape.";
            return terrain;
        }

        public static Vector3 CellCenter(int x, int y, int width, int height)
        {
            return new Vector3((x + width * 0.5f) * Cell, 0.05f, (y + height * 0.5f) * Cell);
        }

        private static Mesh BuildMesh()
        {
            const int n = 80;
            const float size = 96f;
            var vertices = new Vector3[(n + 1) * (n + 1)];
            var colors = new Color[vertices.Length];
            var uv = new Vector2[vertices.Length];
            int v = 0;
            for (int z = 0; z <= n; z++)
            {
                for (int x = 0; x <= n; x++)
                {
                    float wx = (x / (float)n - 0.5f) * size + 24f;
                    float wz = (z / (float)n - 0.5f) * size + 24f;
                    float dx = (wx - 24f) / 28f;
                    float dz = (wz - 24f) / 28f;
                    float bowl = dx * dx + dz * dz;
                    float height = bowl < 1.1f ? 0f : (bowl - 1.1f) * 3.2f + Noise(x, z) * 1.4f;
                    vertices[v] = new Vector3(wx, height, wz);
                    colors[v] = height < 0.2f ? new Color(0.36f, 0.46f, 0.26f) : new Color(0.42f, 0.38f, 0.30f);
                    uv[v] = new Vector2(x / (float)n, z / (float)n);
                    v++;
                }
            }
            var triangles = new int[n * n * 6];
            int t = 0;
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = z * (n + 1) + x;
                    triangles[t++] = i;
                    triangles[t++] = i + n + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + n + 1;
                    triangles[t++] = i + n + 2;
                }
            }
            var mesh = new Mesh();
            mesh.name = "TEMPORARY City Heightfield";
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Noise(int x, int z)
        {
            int n = x * 374761393 + z * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n & 1023) / 1023f) - 0.5f;
        }
    }

    public sealed class PlacementGrid : MonoBehaviour
    {
        public static PlacementGrid Create()
        {
            var root = new GameObject("Placement Grid");
            var grid = root.AddComponent<PlacementGrid>();
            var mesh = new Mesh { name = "TEMPORARY Placement Grid" };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float y = 0.08f;
            float thin = 0.025f;
            for (int i = 0; i <= CityGrid.Size; i++)
            {
                AddLine(vertices, triangles, new Vector3(0f, y, i * CityTerrain.Cell), new Vector3(CityGrid.Size * CityTerrain.Cell, y, i * CityTerrain.Cell), thin);
                AddLine(vertices, triangles, new Vector3(i * CityTerrain.Cell, y, 0f), new Vector3(i * CityTerrain.Cell, y, CityGrid.Size * CityTerrain.Cell), thin);
            }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = CityMaterials.Make(new Color(0.72f, 0.58f, 0.28f, 0.55f));
            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(CityGrid.Size * CityTerrain.Cell * 0.5f, 0f, CityGrid.Size * CityTerrain.Cell * 0.5f);
            collider.size = new Vector3(CityGrid.Size * CityTerrain.Cell, 0.2f, CityGrid.Size * CityTerrain.Cell);
            root.AddComponent<TemporaryVisual>().ReplacementNote = "The placement grid is a debug overlay. Hide it or replace it with a decal when the city art exists.";
            return grid;
        }

        public bool TryCell(Vector3 world, out int x, out int y)
        {
            x = Mathf.FloorToInt(world.x / CityTerrain.Cell);
            y = Mathf.FloorToInt(world.z / CityTerrain.Cell);
            return x >= 0 && y >= 0 && x < CityGrid.Size && y < CityGrid.Size;
        }

        private static void AddLine(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, float width)
        {
            var side = Vector3.Cross((b - a).normalized, Vector3.up) * width;
            int i = vertices.Count;
            vertices.Add(a - side);
            vertices.Add(a + side);
            vertices.Add(b + side);
            vertices.Add(b - side);
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 3);
        }
    }

    public sealed class BuildingView : MonoBehaviour
    {
        public string InstanceId;
        public string Kind;
        public int Level;
        public int Stage;
        public int CellX;
        public int CellY;
    }
}
