#!/bin/bash
# Rebuild the Medieval Village MegaKit houses (CC0) and copy them into the Unity project.
cd /workspace/castlewars3d && rm -rf scratch/village && blender -b --python tools/build_village.py -- scratch/village 2>&1 | grep -E "BUILT|MANIFEST|Error"
D=repo/client/Assets
cp scratch/village/*.fbx $D/Resources/Art/Village/ && cp scratch/village/Textures/*.png $D/Resources/Art/Village/Textures/ && cp scratch/village/materials.json $D/Art/VillageMaterials.json
