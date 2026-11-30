using System.Collections.Generic;
using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Team colours so a player can tell the sides apart at phone distance: the kingdom wears royal blue
    /// (blue brigandine, blue plumes), bandits wear crimson (crimson ranger cloth, red-dyed gambesons and hose).
    /// Recoloured textures are hue rotations of the original free textures (tools/team_textures.py).
    /// Materials are cloned once per source material and team, so a battle shares a handful of materials.
    /// </summary>
    public static class TeamColors
    {
        public static readonly Color KingdomBlue = new Color(0.10f, 0.22f, 0.62f);
        public static readonly Color BanditCrimson = new Color(0.52f, 0.06f, 0.06f);

        private static readonly Dictionary<(int, bool), Material> Cache = new Dictionary<(int, bool), Material>();
        private static Texture2D _blueBrig, _crimsonRanger;

        public static void Apply(GameObject go, bool enemy)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    var swapped = For(m, enemy);
                    if (swapped != m) { mats[i] = swapped; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public static Material For(Material m, bool enemy)
        {
            string name = Bare(m.name);
            if (!Rule(name, enemy, out var tint, out var texture)) return m;
            var key = (m.GetInstanceID(), enemy);
            if (Cache.TryGetValue(key, out var made) && made != null) return made;
            made = new Material(m) { name = m.name + (enemy ? " (bandit)" : " (kingdom)") };
            if (texture != null) { made.SetTexture("_BaseMap", texture); made.mainTexture = texture; }
            if (tint.HasValue) made.SetColor("_BaseColor", tint.Value);
            Cache[key] = made;
            return made;
        }

        /// <summary>True when this material is team cloth; outputs the replacement tint and/or texture.</summary>
        public static bool Rule(string name, bool enemy, out Color? tint, out Texture2D texture)
        {
            tint = null;
            texture = null;
            if (!enemy)
            {
                if (name == "Brig_Red") { texture = BlueBrig(); return texture != null; }
                if (name.StartsWith("Plume")) { tint = KingdomBlue; return true; }
                return false;
            }
            if (name.StartsWith("MI_Ranger")) { texture = CrimsonRanger(); return texture != null; }
            if (name.StartsWith("Plume")) { tint = new Color(0.62f, 0.05f, 0.05f); return true; }
            // bandit mail and plate are dark, rust-browned iron rather than the kingdom's bright steel
            if (name == "Mail" || name == "Plate") { tint = new Color(0.30f, 0.22f, 0.18f); return true; }
            // bandit shields are painted over in crimson (the chain-mail swordsman has no cloth to dye)
            if (name.StartsWith("Shield_") && name != "Shield_Back") { tint = new Color(0.95f, 0.28f, 0.24f); return true; }
            if (name.StartsWith("Cloth_") || name.StartsWith("Gambeson_") || name.StartsWith("Hose_") || name.StartsWith("Wool_") || name == "Brig_Red")
            {
                tint = BanditCrimson;
                return true;
            }
            return false;
        }

        private static string Bare(string name)
        {
            int cut = name.IndexOf(" (", System.StringComparison.Ordinal);
            if (cut > 0) name = name.Substring(0, cut);
            int dot = name.LastIndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        private static Texture2D BlueBrig() => _blueBrig != null ? _blueBrig : (_blueBrig = Resources.Load<Texture2D>("Art/Humans/TeamTextures/brigB"));
        private static Texture2D CrimsonRanger() => _crimsonRanger != null ? _crimsonRanger : (_crimsonRanger = Resources.Load<Texture2D>("Art/Humans/TeamTextures/T_Ranger_Bandit"));
    }
}
