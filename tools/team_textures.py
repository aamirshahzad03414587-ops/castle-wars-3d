# Team-colour variants of CC0/CC-BY textures (hue rotation only): kingdom blue brigandine, bandit crimson ranger.
from PIL import Image
import numpy as np, sys, os
os.chdir(sys.argv[1] if len(sys.argv) > 1 else '.')
def shift(src, dst, hue_from, hue_to, width, sat_boost=1.0, val=1.0):
    im = Image.open(src).convert('RGB')
    hsv = np.array(im.convert('HSV')).astype(np.float32) / 255.0
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    d = np.abs(((h - hue_from + 0.5) % 1.0) - 0.5)
    mask = (d < width) & (s > 0.12)
    h2 = np.where(mask, (h - hue_from + hue_to) % 1.0, h)
    s2 = np.where(mask, np.clip(s * sat_boost, 0, 1), s)
    v2 = np.where(mask, np.clip(v * val, 0, 1), v)
    out = (np.stack([h2, s2, v2], -1) * 255).astype('uint8')
    Image.fromarray(out, 'HSV').convert('RGB').save(dst)
    print(dst, round(float(mask.mean()), 3), im.size)
os.makedirs('TeamTextures', exist_ok=True)
shift('Textures/brigR.png', 'TeamTextures/brigB.png', 0.0, 0.62, 0.09, 1.0, 0.95)
shift('Textures/T_Ranger_BaseColor.png', 'TeamTextures/T_Ranger_Bandit.png', 0.28, 0.005, 0.14, 1.15, 0.85)
