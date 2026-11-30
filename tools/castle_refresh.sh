#!/bin/bash
# Rebuild the stone castle pieces (tools/build_castle.py; Poly Haven CC0 textures + MegaKit CC0 tiles) into the Unity project.
cd /workspace/castlewars3d && rm -rf scratch/castle && blender -b --python repo/tools/build_castle.py -- scratch/castle 2>&1 | grep -E "BUILT|MANIFEST|Error"
D=repo/client/Assets
mkdir -p $D/Resources/Art/Castle/Textures
cp scratch/castle/*.fbx $D/Resources/Art/Castle/ && rm -f $D/Resources/Art/Castle/Textures/*.png; for t in $(python3 -c "import json;[print(v) for i in json.load(open('scratch/castle/materials.json'))['items'] for v in (i['base'],i['normal']) if v]"); do cp scratch/castle/Textures/$t.png $D/Resources/Art/Castle/Textures/; done && cp scratch/castle/materials.json $D/Art/CastleMaterials.json
