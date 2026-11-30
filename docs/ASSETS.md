# Temporary assets

Every mesh, material, and UI panel in `client/` is a placeholder. They are labeled in the running scene with the word TEMPORARY and a `TemporaryVisual` component that says what to replace. Do not ship them.

Nothing here is from a commercial pack. Nothing was copied from the 2D paintings. The 2D paintings stay in the live repository and can be used as reference for the new meshes. They are not imported into this project.

## Replace a building

1. Model the hall in Blender, or another tool you already have. Export FBX or glTF. Keep the pivot at the footprint center, on the ground.
2. Six visual stages, matching `BuildingCatalog.VisualStage`:
   - Stage 1, levels 1–5
   - Stage 2, levels 6–10
   - Stage 3, levels 11–15
   - Stage 4, levels 16–20
   - Stage 5, levels 21–25
   - Stage 6, levels 26–30
3. Put the prefabs under `client/Assets/Art/Buildings/<Kind>/Stage1.prefab` and so on.
4. Stop `BuildingVisuals` from building that kind. The flag `BespokeMesh` on the catalog only means a procedural silhouette exists. A real prefab replaces both the silhouette and the crate.
5. Keep the box collider on the footprint so selection still works. The collider size is `width * 2` by `height * 2` metres. `CityTerrain.Cell` is 2.
6. Delete the TextMesh that says TEMPORARY.

The seven procedural silhouettes are Royal Castle, Farm, Lumber Mill, Stone Quarry, Iron Mine, Gold Mine, and Warehouse. Their boxes live in `MeshRecipes` and `BuildingVisuals` instantiates that list. Iron Mine and Gold Mine share a builder and differ by color. Every other hall is a crate with its name on it.

`docs/previews/city-boxes.png` is a preview render of those recipes, drawn by `tools/MeshPreview` without Unity. The banner on the image says it is not gameplay. Do not treat it as a screenshot of the city scene. The region squad and the battle playback are capsules, and they are not in that picture.

## Terrain, grid, citizens, UI

- `CityTerrain` is a hashed heightfield with a flat bowl in the middle. Replace it with a mesh or terrain tile. Put the collider on layer `Terrain` or the camera will not shorten itself against hills.
- The placement grid is a debug overlay. Hide it when the ground art shows plots.
- Citizens are capsules from a pool of 12. They walk straight lines between doors. There is no NavMesh. A real crowd needs a baked mesh and an animator.
- The HUD is uGUI built in code, dark brown panels and a gold title, using Unity's built-in font. Replace the panels with your own sprites. Keep the 52-pixel buttons. The 2D game used 44-pixel targets. These are larger because the reference resolution is 1920×1080.
- The field panel, the region ground, the four-capsule squad, and the battle capsules are the same kind of placeholder. The squad count on screen is not the company size. The company size is the server's troop row.

## URP

`Assets/Editor/EnsureUrp.cs` creates `Assets/Settings/CastleWarsUrp.asset` the first time the editor loads, if no pipeline is assigned. That generated asset is gitignored. If the script fails, the Console explains it. Assign a Universal Render Pipeline asset by hand before expecting the lit materials to look right. Materials fall back to Standard or Diffuse if the URP shader is missing, so the meshes should still be visible.

## Audio

There is no audio. The live game's cues are dedicated to the public domain. They can be copied in later. Do not add a commercial pack.

## Addressables

The package is referenced. No groups exist, because there is no authored content to put in them. When a building prefab is real, mark it addressable and load it by `Kind/Stage` instead of constructing primitives.
