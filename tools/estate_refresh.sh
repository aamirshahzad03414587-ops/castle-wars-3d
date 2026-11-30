#!/bin/bash
# Rebuild the estate halls (tools/build_estate.py; Poly Haven CC0 textures + MegaKit CC0 tiles/wood/plaster) into the Unity project.
cd /workspace/castlewars3d && rm -rf scratch/estate && blender -b --python repo/tools/build_estate.py -- scratch/estate 2>&1 | grep -E "ESTATE|MANIFEST|Error"
D=repo/client/Assets
mkdir -p $D/Resources/Art/Estate/Textures
cp scratch/estate/*.fbx $D/Resources/Art/Estate/ && rm -f $D/Resources/Art/Estate/Textures/*.png; for t in $(python3 -c "import json;[print(v) for i in json.load(open('scratch/estate/materials.json'))['items'] for v in (i['base'],i['normal']) if v]" | sort -u); do cp scratch/estate/Textures/$t.png $D/Resources/Art/Estate/Textures/; done && cp scratch/estate/materials.json $D/Art/EstateMaterials.json
