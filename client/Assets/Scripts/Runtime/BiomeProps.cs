using System.Collections.Generic;
using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// t75u: the low-poly props that tell the four continents apart on the state map, built in code from simple solids
    /// (no images, no bought assets): snow pines, cacti, palms and marsh reeds. Each kind is one cached mesh with a few
    /// sub-meshes, so a whole board of them stays a handful of shared materials and cheap draws on a phone.
    /// Also: the per-continent ground tint and the minimap texture of the whole state.
    /// </summary>
    public static class BiomeProps
    {
        public const string SnowPine = "snow_pine", Cactus = "cactus", Palm = "palm", Reeds = "reeds";
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<PrimitiveType, Mesh> Prims = new Dictionary<PrimitiveType, Mesh>();

        private static readonly Color Bark = new Color(0.42f, 0.30f, 0.20f), Pine = new Color(0.16f, 0.32f, 0.24f), Snow = new Color(0.94f, 0.96f, 1f),
            CactusGreen = new Color(0.34f, 0.55f, 0.30f), Frond = new Color(0.30f, 0.58f, 0.22f), Reed = new Color(0.55f, 0.58f, 0.32f), Cattail = new Color(0.36f, 0.24f, 0.14f);

        /// <summary>The ground colour of a board tile on this continent (n is a 0..1 noise for a little variety).</summary>
        public static Color Ground(string continent, float n)
        {
            switch (continent)
            {
                case Continents.Snow: return Color.Lerp(new Color(0.86f, 0.89f, 0.94f), new Color(0.93f, 0.95f, 0.98f), n);
                case Continents.Desert: return Color.Lerp(new Color(0.84f, 0.70f, 0.46f), new Color(0.90f, 0.78f, 0.54f), n);
                case Continents.Marsh: return Color.Lerp(new Color(0.34f, 0.44f, 0.33f), new Color(0.42f, 0.48f, 0.34f), n);
                case Continents.Jungle: return Color.Lerp(new Color(0.30f, 0.56f, 0.26f), new Color(0.36f, 0.64f, 0.28f), n);
                default: return new Color(0.50f, 0.62f, 0.42f);
            }
        }

        /// <summary>True when the ground is drawn as plain coloured land (snow, sand) rather than the grass atlas.</summary>
        public static bool Plain(string continent) => continent == Continents.Snow || continent == Continents.Desert;

        public static Color MapColour(string continent)
        {
            switch (continent)
            {
                case Continents.Snow: return new Color(0.90f, 0.93f, 0.97f);
                case Continents.Desert: return new Color(0.88f, 0.74f, 0.47f);
                case Continents.Marsh: return new Color(0.36f, 0.47f, 0.36f);
                case Continents.Jungle: return new Color(0.24f, 0.55f, 0.24f);
                default: return new Color(0.22f, 0.42f, 0.62f);
            }
        }

        /// <summary>The whole state at one pixel per <paramref name="cell"/> tiles: four continents, the straits and their bridges.</summary>
        public static Texture2D Minimap(int px, bool readable = false)
        {
            var t = new Texture2D(px, px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "State minimap" };
            float cell = WorldDesk.MapSize / (float)px;
            var bridge = new Color(0.55f, 0.40f, 0.25f);
            for (int y = 0; y < px; y++)
                for (int x = 0; x < px; x++)
                {
                    int sx = (int)(x * cell), sy = (int)(y * cell);
                    string c = Continents.At(sx, sy);
                    var col = c == Continents.Water && Continents.Bridge(sx, sy) ? bridge : MapColour(c);
                    if (c != Continents.Water) col *= 0.94f + 0.06f * Mathf.PerlinNoise(sx * 0.09f, sy * 0.09f);
                    col.a = 1f;
                    t.SetPixel(x, y, col);
                }
            t.Apply(false, !readable);
            return t;
        }

        /// <summary>Places one prop; returns null for an unknown kind.</summary>
        public static GameObject Spawn(string kind, Transform parent, Vector3 pos, float scale, float yaw)
        {
            var mesh = MeshFor(kind, out var colours);
            if (mesh == null) return null;
            var go = new GameObject(kind);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mats = new Material[colours.Length];
            for (int i = 0; i < colours.Length; i++) mats[i] = ArtLibrary.Tinted("LitBase", colours[i]);
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Mesh MeshFor(string kind, out Color[] colours)
        {
            switch (kind)
            {
                case SnowPine: colours = new[] { Bark, Pine, Snow }; break;
                case Cactus: colours = new[] { CactusGreen }; break;
                case Palm: colours = new[] { Bark, Frond }; break;
                case Reeds: colours = new[] { Reed, Cattail }; break;
                default: colours = null; return null;
            }
            if (Meshes.TryGetValue(kind, out var m) && m != null) return m;
            var parts = new List<(Mesh mesh, Matrix4x4 at, int sub)>();
            switch (kind)
            {
                case SnowPine:
                    parts.Add((Prim(PrimitiveType.Cylinder), Matrix4x4.TRS(new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(0.18f, 0.35f, 0.18f)), 0));
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.55f + i * 0.55f, r = 0.75f - i * 0.2f;
                        parts.Add((Cone(), Matrix4x4.TRS(new Vector3(0f, y, 0f), Quaternion.Euler(0f, i * 25f, 0f), new Vector3(r, 0.85f, r)), 1));
                        parts.Add((Cone(), Matrix4x4.TRS(new Vector3(0f, y + 0.42f, 0f), Quaternion.Euler(0f, i * 25f, 0f), new Vector3(r * 0.55f, 0.45f, r * 0.55f)), 2));
                    }
                    break;
                case Cactus:
                    parts.Add((Prim(PrimitiveType.Capsule), Matrix4x4.TRS(new Vector3(0f, 1.1f, 0f), Quaternion.identity, new Vector3(0.36f, 1.1f, 0.36f)), 0));
                    parts.Add((Prim(PrimitiveType.Capsule), Matrix4x4.TRS(new Vector3(0.42f, 1.0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.22f, 0.25f, 0.22f)), 0));
                    parts.Add((Prim(PrimitiveType.Capsule), Matrix4x4.TRS(new Vector3(0.62f, 1.35f, 0f), Quaternion.identity, new Vector3(0.22f, 0.42f, 0.22f)), 0));
                    parts.Add((Prim(PrimitiveType.Capsule), Matrix4x4.TRS(new Vector3(-0.36f, 1.4f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.2f, 0.2f, 0.2f)), 0));
                    parts.Add((Prim(PrimitiveType.Capsule), Matrix4x4.TRS(new Vector3(-0.52f, 1.7f, 0f), Quaternion.identity, new Vector3(0.2f, 0.36f, 0.2f)), 0));
                    break;
                case Palm:
                    for (int i = 0; i < 4; i++)
                        parts.Add((Prim(PrimitiveType.Cylinder), Matrix4x4.TRS(new Vector3(i * i * 0.04f, 0.4f + i * 0.75f, 0f), Quaternion.Euler(0f, 0f, -4f - i * 3f), new Vector3(0.2f - i * 0.02f, 0.4f, 0.2f - i * 0.02f)), 0));
                    for (int i = 0; i < 7; i++)
                    {
                        var rot = Quaternion.Euler(0f, i * (360f / 7f), 0f) * Quaternion.Euler(28f, 0f, 0f);
                        parts.Add((Prim(PrimitiveType.Cube), Matrix4x4.TRS(new Vector3(0.36f, 3.25f, 0f) + rot * new Vector3(0f, -0.1f, 0.7f), rot, new Vector3(0.38f, 0.05f, 1.5f)), 1));
                    }
                    parts.Add((Prim(PrimitiveType.Sphere), Matrix4x4.TRS(new Vector3(0.36f, 3.2f, 0f), Quaternion.identity, Vector3.one * 0.3f), 0));
                    break;
                case Reeds:
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 2.39996f, d = 0.15f + 0.09f * i;
                        var p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                        float h = 0.7f + (i * 37 % 10) * 0.06f;
                        var tilt = Quaternion.Euler((i % 3 - 1) * 7f, 0f, (i % 2 == 0 ? 6f : -5f));
                        parts.Add((Prim(PrimitiveType.Cylinder), Matrix4x4.TRS(p + tilt * new Vector3(0f, h, 0f), tilt, new Vector3(0.05f, h, 0.05f)), 0));
                        if (i % 2 == 0) parts.Add((Prim(PrimitiveType.Capsule), Matrix4x4.TRS(p + tilt * new Vector3(0f, h * 2f - 0.05f, 0f), tilt, new Vector3(0.11f, 0.16f, 0.11f)), 1));
                    }
                    break;
            }
            m = Combine(kind, parts, colours.Length);
            Meshes[kind] = m;
            return m;
        }

        private static Mesh Combine(string name, List<(Mesh mesh, Matrix4x4 at, int sub)> parts, int subs)
        {
            var verts = new List<Vector3>(); var normals = new List<Vector3>();
            var tris = new List<int>[subs];
            for (int s = 0; s < subs; s++) tris[s] = new List<int>();
            foreach (var (mesh, at, sub) in parts)
            {
                int start = verts.Count;
                var normalAt = at.inverse.transpose;
                foreach (var v in mesh.vertices) verts.Add(at.MultiplyPoint3x4(v));
                foreach (var n in mesh.normals) normals.Add(normalAt.MultiplyVector(n).normalized);
                foreach (var i in mesh.triangles) tris[sub].Add(start + i);
            }
            var m = new Mesh { name = "Biome " + name };
            m.SetVertices(verts); m.SetNormals(normals);
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++) m.SetTriangles(tris[s], s);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh Prim(PrimitiveType type)
        {
            if (Prims.TryGetValue(type, out var m) && m != null) return m;
            var go = GameObject.CreatePrimitive(type);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            Prims[type] = m;
            return m;
        }

        private static Mesh _cone;

        /// <summary>A flat-shaded 8-sided cone, base radius 1 at y = 0, tip at y = 1.</summary>
        private static Mesh Cone()
        {
            if (_cone != null) return _cone;
            const int sides = 8;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)); var tip = Vector3.up;
                var normal = Vector3.Cross(tip - p0, p1 - p0).normalized;
                if (normal.y < 0f) normal = -normal;
                int b = v.Count;
                v.Add(p0); v.Add(tip); v.Add(p1); n.Add(normal); n.Add(normal); n.Add(normal);
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
                b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(Vector3.zero); n.Add(Vector3.down); n.Add(Vector3.down); n.Add(Vector3.down);
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
            }
            _cone = new Mesh { name = "Biome cone" };
            _cone.SetVertices(v); _cone.SetNormals(n); _cone.SetTriangles(t, 0);
            // make each side face outward regardless of the winding above
            var tr = _cone.triangles;
            for (int i = 0; i < tr.Length; i += 3)
            {
                var a = _cone.vertices[tr[i]]; var b2 = _cone.vertices[tr[i + 1]]; var c = _cone.vertices[tr[i + 2]];
                var face = Vector3.Cross(b2 - a, c - a);
                var want = _cone.normals[tr[i]];
                if (Vector3.Dot(face, want) < 0f) { int s = tr[i + 1]; tr[i + 1] = tr[i + 2]; tr[i + 2] = s; }
            }
            _cone.triangles = tr;
            _cone.RecalculateBounds();
            return _cone;
        }

        /// <summary>The weather over a continent: drifting snow in Frostmark, rain over the Mirelands; null elsewhere.</summary>
        public static ParticleSystem Weather(string continent, Transform parent, Vector3 centre, float radius)
        {
            bool snow = continent == Continents.Snow, rain = continent == Continents.Marsh;
            if (!snow && !rain) return null;
            var go = new GameObject(snow ? "Snowfall" : "Rain");
            go.transform.SetParent(parent, false);
            go.transform.position = centre + Vector3.up * 60f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.maxParticles = snow ? 600 : 700;
            main.startLifetime = snow ? 9f : 1.6f;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSize3D = true;
            if (snow) { main.startSizeX = 0.35f; main.startSizeY = 0.35f; main.startSizeZ = 0.35f; }
            else { main.startSizeX = 0.06f; main.startSizeY = 2.2f; main.startSizeZ = 0.06f; }
            main.startColor = snow ? new Color(1f, 1f, 1f, 1f) : new Color(0.75f, 0.82f, 0.92f, 1f);
            main.prewarm = true;
            var emission = ps.emission; emission.rateOverTime = snow ? 65f : 420f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(radius * 2f, 1f, radius * 2f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(snow ? -0.8f : -2f, snow ? 1.2f : -1.5f);
            vel.y = new ParticleSystem.MinMaxCurve(snow ? -7f : -40f, snow ? -5f : -36f);
            vel.z = new ParticleSystem.MinMaxCurve(snow ? -0.8f : 0f, snow ? 0.8f : 0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Prim(snow ? PrimitiveType.Sphere : PrimitiveType.Cube);
            r.sharedMaterial = ArtLibrary.Tinted("LitBase", snow ? Color.white : new Color(0.72f, 0.80f, 0.90f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.alignment = ParticleSystemRenderSpace.World;
            ps.Play();
            return ps;
        }
    }
}
