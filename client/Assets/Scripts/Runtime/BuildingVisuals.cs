using CastleWars.Simulation;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Procedural building meshes. Seven core halls have a distinct silhouette.
    /// Everything else is a labeled crate. Stages 1 through 6 add mass.
    /// These are temporary. See docs/ASSETS.md.
    /// </summary>
    public static class BuildingVisuals
    {
        public static BuildingView Create(Transform parent, string instanceId, string kind, int level, int x, int y, int width, int height, bool bespoke)
        {
            var root = new GameObject(kind);
            root.transform.SetParent(parent, false);
            root.transform.position = CityTerrain.CellCenter(x, y, width, height);
            var view = root.AddComponent<BuildingView>();
            view.InstanceId = instanceId;
            view.Kind = kind;
            view.Level = level;
            view.CellX = x;
            view.CellY = y;
            int stage = BuildingCatalog.VisualStage(level);
            view.Stage = stage;
            foreach (var box in MeshRecipes.Boxes(kind, Mathf.Max(1, stage), width, height))
            {
                Block(root.transform, new Vector3(box.X, box.Y, box.Z), new Vector3(box.Width, box.Height, box.Depth), new Color(box.R, box.G, box.B));
            }
            if (!bespoke)
            {
                var flag = new GameObject("Name");
                flag.transform.SetParent(root.transform, false);
                flag.transform.localPosition = new Vector3(0f, 1.6f + stage * 0.15f, 0f);
                var name = flag.AddComponent<TextMesh>();
                name.text = kind;
                name.characterSize = 0.12f;
                name.anchor = TextAnchor.MiddleCenter;
                name.color = Color.white;
                name.fontSize = 32;
            }
            var label = new GameObject("TEMPORARY");
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.2f + stage * 0.35f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.text = "TEMPORARY";
            text.characterSize = 0.18f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(0.86f, 0.72f, 0.38f);
            text.fontSize = 48;
            var note = root.AddComponent<TemporaryVisual>();
            note.ReplacementNote = "Replace " + kind + " stage " + stage + " with an authored mesh. Level " + level + ".";
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(width * CityTerrain.Cell * 0.92f, 1.2f + stage, height * CityTerrain.Cell * 0.92f);
            collider.center = new Vector3(0f, collider.size.y * 0.5f, 0f);
            return view;
        }

        private static void Block(Transform parent, Vector3 local, Vector3 scale, Color color)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "TEMPORARY block";
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = local + new Vector3(0f, scale.y * 0.5f, 0f);
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(color);
            var own = cube.GetComponent<Collider>();
            if (own != null) Object.Destroy(own);
        }
    }
}
