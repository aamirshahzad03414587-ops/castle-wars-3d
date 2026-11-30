using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace CastleWars.Client
{
    /// <summary>
    /// Loads the CC0 models under Resources/Art (KayKit, see docs/ASSETS.md) and the shared URP materials
    /// that ProjectSetup writes under Resources/Materials. Every spawned model gets a real lit material.
    /// </summary>
    public static class ArtLibrary
    {
        private static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Dictionary<string, AnimationClip>> Clips = new Dictionary<string, Dictionary<string, AnimationClip>>();

        /// <summary>A tinted copy of a shared material (cached), e.g. to calm the bright kit grass on the region board.</summary>
        public static Material Tinted(string name, Color tint)
        {
            string key = name + "#" + ColorUtility.ToHtmlStringRGB(tint);
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Material(name)) { name = key };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            else m.color = tint;
            Mats[key] = m;
            return m;
        }

        public static Material Material(string name)
        {
            if (Mats.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Materials/" + name);
            if (m == null)
            {
                Debug.LogWarning("Castle Wars: missing material " + name + ". Run Castle Wars/Setup/2 Configure project.");
                m = Resources.Load<Material>("Materials/LitBase");
            }
            Mats[name] = m;
            return m;
        }

        public static GameObject Prefab(string path)
        {
            if (Prefabs.TryGetValue(path, out var p)) return p;
            p = Resources.Load<GameObject>("Art/" + path);
            if (p == null) Debug.LogWarning("Castle Wars: missing model Art/" + path);
            Prefabs[path] = p;
            return p;
        }

        /// <summary>Instantiates a model, gives it the atlas material and casts shadows.</summary>
        public static GameObject Spawn(string path, Transform parent, Vector3 localPos, float scale = 1f, float yaw = 0f, string material = "KayKitAtlas")
        {
            var prefab = Prefab(path);
            GameObject go;
            if (prefab == null)
            {
                go = new GameObject("missing " + path);
            }
            else
            {
                go = Object.Instantiate(prefab);
                go.name = prefab.name;
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (material != null) Paint(go, Material(material));
            else foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true; }
            return go;
        }

        public static void Paint(GameObject go, Material material, bool shadows = true)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                if (mats.Length == 0) mats = new Material[1];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        public static Bounds LocalBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>
        /// The battle and city code speaks in clip names from the first art pass (Walking_A, 1H_Melee_Attack_Chop...).
        /// Realistic humans play the Quaternius Universal Animation Library through Humanoid retargeting; this maps
        /// each of those names to the UAL clip that shows the same action.
        /// </summary>
        public static readonly Dictionary<string, string> HumanAliases = new Dictionary<string, string>
        {
            { "Idle", "Idle_Loop" }, { "Walking_A", "Walk_Loop" }, { "Walking_B", "Walk_Loop" }, { "Walking_C", "Walk_Loop" }, { "Walking", "Walk_Loop" },
            { "Running_A", "Jog_Fwd_Loop" }, { "Running_B", "Jog_Fwd_Loop" }, { "Running", "Jog_Fwd_Loop" },
            { "1H_Melee_Attack_Chop", "Sword_Regular_A" }, { "1H_Melee_Attack_Slice_Diagonal", "Sword_Regular_B" },
            { "1H_Melee_Attack_Slice_Horizontal", "Sword_Regular_C" }, { "1H_Melee_Attack_Stab", "Sword_Attack" },
            { "2H_Melee_Attack_Chop", "Sword_Heavy_Combo" }, { "2H_Melee_Idle", "Sword_Idle" },
            { "Hit_A", "Hit_Chest" }, { "Hit_B", "Hit_Head" }, { "Hit", "Hit_Chest" }, { "Block_Hit", "Sword_Block" },
            { "Blocking", "Idle_Shield_Loop" }, { "Block", "Shield_OneShot" },
            { "Death_A", "Death01" }, { "Death_B", "Death01" }, { "Death", "Death01" },
            { "Cheer", "Yes" }, { "PickUp", "PickUp_Table" }, { "Sit_Chair_Idle", "Sitting_Idle_Loop" },
            { "1H_Ranged_Aiming", "Pistol_Aim_Neutral" }, { "1H_Ranged_Shoot", "Pistol_Shoot" }, { "1H_Ranged_Reload", "Pistol_Reload" }
        };

        public static Dictionary<string, AnimationClip> ClipsFor(string character)
        {
            if (character != null && character.StartsWith("Human:")) character = "Human";
            if (Clips.TryGetValue(character, out var map)) return map;
            map = new Dictionary<string, AnimationClip>();
            if (character == "Human")
            {
                foreach (var file in new[] { "Art/Anim/UAL1", "Art/Anim/UAL2" })
                    foreach (var clip in Resources.LoadAll<AnimationClip>(file))
                        if (!clip.name.StartsWith("__preview")) map[clip.name] = clip;
                foreach (var pair in HumanAliases)
                    if (!map.ContainsKey(pair.Key) && map.TryGetValue(pair.Value, out var aliased)) map[pair.Key] = aliased;
                Clips[character] = map;
                return map;
            }
            var folder = character == "Horse" ? "Art/Animals/" : "Art/Characters/";
            foreach (var clip in Resources.LoadAll<AnimationClip>(folder + character))
            {
                if (clip.name.StartsWith("__preview")) continue;
                var name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                map[name] = clip;
            }
            Clips[character] = map;
            return map;
        }
    }

    /// <summary>
    /// Who a rig is. The four troop types (swordsman, spearman, archer, cavalry) exist for both the
    /// player's kingdom (Knights and Rogues) and the human bandit camps (Barbarians). All are human.
    /// </summary>
    public enum CharacterRole
    {
        Swordsman,
        Spearman,
        Archer,
        Cavalry,
        Commander,
        Citizen,
        CitizenWorker
    }

    /// <summary>
    /// A KayKit character with real skinned walk, attack and death clips, played through the Playables API.
    /// Weapons that do not belong to the role are hidden; spear and bow (Quaternius, CC0) are attached to the
    /// hand slots. Cavalry rides a rigged, animated Quaternius horse. An upper-body overlay lets a rider swing
    /// a sword while the legs stay in the saddle.
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        public CharacterRole Role;
        public bool Enemy;
        public string Character;
        public CharacterRig Mount;
        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _layers;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _current;
        private AnimationClipPlayable _previous;
        private AnimationClipPlayable _overlay;
        private float _overlayUntil;
        private float _fade = 1f;
        private float _fadeSpeed = 6f;
        private string _currentName;
        private Dictionary<string, AnimationClip> _clips;
        private static AvatarMask _upperBody;
        private static AvatarMask _humanUpper;

        public string Current => _currentName;
        public bool Mounted => Mount != null;

        private static readonly string[] Weapons = { "1H_Sword_Offhand", "Badge_Shield", "Rectangle_Shield", "Round_Shield", "Spike_Shield", "1H_Sword", "2H_Sword",
            "Knife_Offhand", "1H_Crossbow", "2H_Crossbow", "Knife", "Throwable", "Spellbook", "Spellbook_open", "1H_Wand", "2H_Staff",
            "1H_Axe_Offhand", "Barbarian_Round_Shield", "1H_Axe", "2H_Axe", "Mug" };

        /// <summary>
        /// Realistic-proportion humans (default): vinish.dev knights (CC BY 4.0) and Quaternius outfits (CC0), animated
        /// by the Quaternius Universal Animation Library. False falls back to the stylised KayKit figures.
        /// </summary>
        public static bool Realistic = true;
        /// <summary>The realistic models are about 1.8 m tall in their own space.</summary>
        public const float HumanModelHeight = 1.8f;
        /// <summary>Realistic figures are slimmer than the stylised ones, so they stand a little taller on the board.</summary>
        public static float HumanBoost = 1.12f;

        /// <summary>The model used for a role: Art/Humans/&lt;name&gt; when realistic, Art/Characters/&lt;name&gt; otherwise.</summary>
        public static string CharacterFor(CharacterRole role, bool enemy = false, int variant = 0)
        {
            if (Realistic)
            {
                switch (role)
                {
                    case CharacterRole.Swordsman: return enemy ? "BanditSwordsman" : "Swordsman";
                    case CharacterRole.Spearman: return enemy ? "BanditSpearman" : "Spearman";
                    case CharacterRole.Archer: return "Archer";
                    case CharacterRole.Cavalry: return enemy ? "BanditRider" : "Rider";
                    case CharacterRole.Commander: return "Commander";
                    case CharacterRole.CitizenWorker: return "Peasant";
                    default: return variant % 2 == 0 ? "Peasant" : "Townsman";
                }
            }
            if (enemy && role != CharacterRole.Citizen && role != CharacterRole.CitizenWorker) return "Barbarian";
            switch (role)
            {
                case CharacterRole.Archer: return variant % 2 == 0 ? "Rogue" : "RogueHooded";
                case CharacterRole.Citizen: return variant % 2 == 0 ? "RogueHooded" : "Rogue";
                case CharacterRole.CitizenWorker: return "Barbarian";
                default: return "Knight";
            }
        }

        public static string ModelPath(CharacterRole role, bool enemy = false, int variant = 0)
            => (Realistic ? "Humans/" : "Characters/") + CharacterFor(role, enemy, variant);

        public static CharacterRig Create(CharacterRole role, Transform parent, Vector3 localPos, float height = 1f, int variant = 0, bool enemy = false)
        {
            if (role == CharacterRole.Cavalry) return CreateCavalry(parent, localPos, height, variant, enemy);
            if (Realistic) return CreateHuman(role, role, parent, localPos, height, variant, enemy);
            string character = CharacterFor(role, enemy, variant);
            string material = character == "RogueHooded" ? "Rogue" : character;
            string[] keep;
            switch (role)
            {
                case CharacterRole.Swordsman: keep = enemy ? new[] { "1H_Axe", "Barbarian_Round_Shield" } : new[] { "1H_Sword", "Badge_Shield" }; break;
                case CharacterRole.Spearman: keep = enemy ? new[] { "Barbarian_Round_Shield" } : new[] { "Rectangle_Shield" }; break;
                case CharacterRole.Archer: keep = new string[0]; break;
                case CharacterRole.Commander: keep = new[] { "2H_Sword" }; break;
                case CharacterRole.CitizenWorker: keep = new[] { "Mug" }; break;
                default: keep = new string[0]; break;
            }
            var go = ArtLibrary.Spawn("Characters/" + character, parent, localPos, 1f, 0f, material);
            go.name = (enemy ? "Bandit " : "") + role + " " + character;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (System.Array.IndexOf(Weapons, r.name) >= 0) r.gameObject.SetActive(System.Array.IndexOf(keep, r.name) >= 0);
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = false;
            }
            if (role == CharacterRole.Spearman) Attach(go, "handslot.r", "Weapons/Spear", 3.6f, 0.36f, Vector3.up);
            if (role == CharacterRole.Archer) Attach(go, "handslot.l", "Weapons/Bow", 1.55f, 0.5f, Vector3.up);
            // KayKit characters stand about 2.45 units tall in their own space.
            go.transform.localScale = Vector3.one * (height / 2.45f);
            var rig = go.AddComponent<CharacterRig>();
            rig.Role = role;
            rig.Enemy = enemy;
            rig.Character = character;
            return rig;
        }

        /// <summary>A realistic human with its own textured materials and real hand-held weapons.</summary>
        private static CharacterRig CreateHuman(CharacterRole role, CharacterRole modelRole, Transform parent, Vector3 localPos, float height, int variant, bool enemy)
        {
            string model = CharacterFor(modelRole, enemy, variant);
            var go = ArtLibrary.Spawn("Humans/" + model, parent, localPos, 1f, 0f, null);
            go.name = (enemy ? "Bandit " : "") + role + " " + model;
            go.transform.localScale = Vector3.one * (height * HumanBoost / HumanModelHeight);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = false;
            }
            bool soldier = role != CharacterRole.Citizen && role != CharacterRole.CitizenWorker;
            if (soldier) TeamColors.Apply(go, enemy);
            var animator = go.GetComponent<Animator>();
            if (animator != null && animator.isHuman)
            {
                var right = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                switch (role)
                {
                    case CharacterRole.Swordsman:
                    case CharacterRole.Commander:
                    case CharacterRole.Cavalry:
                        Hold(go, right, animator.GetBoneTransform(HumanBodyBones.RightLowerArm), "Weapons/Longsword", 0.95f, 0.1f, false);
                        break;
                    case CharacterRole.Spearman:
                        // the man-at-arms carries his own skinned spear; the bandit spearman gets the Quaternius spear
                        if (enemy) Hold(go, right, animator.GetBoneTransform(HumanBodyBones.RightLowerArm), "Weapons/Spear", 2.5f, 0.4f, false);
                        break;
                    case CharacterRole.Archer:
                        Hold(go, left, animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), "Weapons/Bow", 1.45f, 0.5f, true);
                        break;
                }
            }
            var rig = go.AddComponent<CharacterRig>();
            rig.Role = role;
            rig.Enemy = enemy;
            rig.Character = "Human:" + model;
            return rig;
        }

        /// <summary>
        /// Puts a weapon in a fist. The models are in bind pose when spawned, where every thumb points forward,
        /// so the shaft or blade is laid along the character's forward axis through the palm and then parented
        /// to the hand: from then on the real animation carries it. A bow's belly faces along the forearm.
        /// </summary>
        private static void Hold(GameObject character, Transform hand, Transform forearm, string model, float lengthMetres, float grip, bool bow)
        {
            if (hand == null || forearm == null) return;
            var item = ArtLibrary.Spawn(model, null, Vector3.zero, 1f, 0f, null);
            item.name = model.Substring(model.LastIndexOf('/') + 1);
            var mf = item.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { Object.Destroy(item); return; }
            var bounds = mf.sharedMesh.bounds;
            var ext = bounds.size;
            int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
            int thinAxis = ext.x <= ext.y && ext.x <= ext.z ? 0 : ext.y <= ext.z ? 1 : 2;
            if (thinAxis == axis) thinAxis = (axis + 1) % 3;
            var alongLocal = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            var thinLocal = thinAxis == 0 ? Vector3.right : thinAxis == 1 ? Vector3.up : Vector3.forward;
            // t89u: point the business end away from the palm. The sword's wide end is its crossguard (the hilt), the
            // spear's wide end is its head; without this the blade could run back through the soldier's body.
            int wide = WideEnd(mf.sharedMesh, axis);
            if (wide != 0) alongLocal *= model.EndsWith("Longsword") ? -wide : wide;
            float scaleWorld = Mathf.Abs(character.transform.lossyScale.y);
            float have = mf.transform.TransformVector(alongLocal * ext[axis]).magnitude;
            if (have > 1e-5f) item.transform.localScale *= lengthMetres * scaleWorld / have;
            if (model.EndsWith("Longsword"))
            {
                // a little broader blade and guard so the sword reads at phone distance
                var t = mf.transform;
                var s3 = t.localScale;
                for (int k = 0; k < 3; k++) if (k != axis) s3[k] *= 1.6f;
                t.localScale = s3;
            }
            if (bow)
            {
                // thicker limbs so the bow reads at phone distance
                var t = mf.transform;
                var thinWorldAxis = thinLocal;
                var s3 = t.localScale;
                s3[thinAxis] *= 2.2f;
                int third = 3 - axis - thinAxis;
                s3[third] *= 1.6f;
                t.localScale = s3;
            }
            var forward = character.transform.forward;
            var forearmDir = (hand.position - forearm.position).normalized;
            var alongWorld = mf.transform.TransformDirection(alongLocal).normalized;
            var thinWorld = mf.transform.TransformDirection(thinLocal).normalized;
            // rotate the item so its long axis is the thumb direction and (for a bow) its thin axis runs along the forearm
            var from = Quaternion.LookRotation(alongWorld, thinWorld);
            var to = Quaternion.LookRotation(forward, bow ? forearmDir : Vector3.Cross(forward, forearmDir).normalized);
            item.transform.rotation = (to * Quaternion.Inverse(from)) * item.transform.rotation;
            var palm = hand.position + forearmDir * 0.085f * scaleWorld;
            var gripWorld = mf.transform.TransformPoint(bounds.center + alongLocal * ext[axis] * (grip - 0.5f));
            item.transform.position += palm - gripWorld;
            item.transform.SetParent(hand, true);
        }

        /// <summary>+1 when the mesh is wider (across its long axis) at its max end, -1 at its min end, 0 if unknown.</summary>
        public static int WideEnd(Mesh mesh, int axis)
        {
            if (mesh == null || !mesh.isReadable) return 0;
            var v = mesh.vertices;
            var b = mesh.bounds;
            float lo = b.min[axis], len = b.size[axis];
            if (len <= 1e-6f || v.Length == 0) return 0;
            float wLo = 0f, wHi = 0f;
            for (int i = 0; i < v.Length; i++)
            {
                float t = (v[i][axis] - lo) / len;
                float w = 0f;
                for (int k = 0; k < 3; k++) if (k != axis) w = Mathf.Max(w, Mathf.Abs(v[i][k] - b.center[k]));
                if (t < 0.3f) wLo = Mathf.Max(wLo, w);
                else if (t > 0.7f) wHi = Mathf.Max(wHi, w);
            }
            if (Mathf.Abs(wHi - wLo) < 1e-5f) return 0;
            return wHi > wLo ? 1 : -1;
        }

        /// <summary>A knight (or bandit) seated on an animated horse. The returned rig is the horse; Rider is its child.</summary>
        private static CharacterRig CreateCavalry(Transform parent, Vector3 localPos, float height, int variant, bool enemy)
        {
            var horse = ArtLibrary.Spawn("Animals/Horse", parent, localPos, 1f, HorseYaw, null);
            horse.name = enemy ? "Bandit Cavalry" : "Cavalry";
            // scale the horse so its length is about one and a half riders
            var b = ArtLibrary.LocalBounds(horse);
            float length = Mathf.Max(b.size.x, b.size.z);
            float s = length > 0.01f ? (height * 1.75f) / length : 1f;
            horse.transform.localScale = Vector3.one * s;
            var horseRig = horse.AddComponent<CharacterRig>();
            horseRig.Role = CharacterRole.Cavalry;
            horseRig.Enemy = enemy;
            horseRig.Character = "Horse";

            var rider = Realistic
                ? CreateHuman(CharacterRole.Cavalry, CharacterRole.Cavalry, parent, localPos, height, variant, enemy)
                : Create(CharacterRole.Swordsman, parent, localPos, height, variant, enemy);
            rider.name = "Rider";
            rider.Mount = horseRig;
            horseRig.Rider = rider;
            var holder = horse.AddComponent<CavalryRoot>();
            holder.Horse = horseRig;
            holder.Rider = rider;
            holder.Seat = FindDeep(horse.transform, "Back") ?? FindDeep(horse.transform, "Torso") ?? horse.transform;
            holder.Height = height;
            return horseRig;
        }

        /// <summary>Turns the rig to face a world direction (horses carry their own model yaw).</summary>
        public void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(direction.normalized) * Quaternion.Euler(0f, Character == "Horse" ? HorseYaw : 0f, 0f);
        }

        private static void Attach(GameObject character, string bone, string model, float lengthInCharacterUnits, float grip, Vector3 axisHint)
        {
            var slot = FindDeep(character.transform, bone);
            if (slot == null) return;
            var item = ArtLibrary.Spawn(model, slot, Vector3.zero, 1f, 0f, null);
            item.name = model.Substring(model.LastIndexOf('/') + 1);
            var mf = item.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var bounds = mf.sharedMesh.bounds;
            var ext = bounds.size;
            int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
            var along = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            // Work in world space so bone scales (FBX unit conversions) cannot blow the weapon up.
            float wantWorld = lengthInCharacterUnits * Mathf.Abs(character.transform.lossyScale.y);
            float haveWorld = mf.transform.TransformVector(along * ext[axis]).magnitude;
            if (haveWorld > 1e-5f) item.transform.localScale *= wantWorld / haveWorld;
            int thinAxis = ext.x <= ext.y && ext.x <= ext.z ? 0 : ext.y <= ext.z ? 1 : 2;
            if (thinAxis == axis) thinAxis = (axis + 1) % 3;
            var thin = thinAxis == 0 ? Vector3.right : thinAxis == 1 ? Vector3.up : Vector3.forward;
            var hold = item.AddComponent<WeaponHold>();
            hold.Slot = slot;
            hold.Character = character.transform;
            hold.Spear = model.EndsWith("Spear");
            hold.Axis = item.transform.InverseTransformDirection(mf.transform.TransformDirection(along)).normalized;
            hold.Thin = item.transform.InverseTransformDirection(mf.transform.TransformDirection(thin)).normalized;
            hold.Grip = item.transform.InverseTransformPoint(mf.transform.TransformPoint(bounds.center + along * ext[axis] * (grip - 0.5f)));
            hold.LateUpdate();
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = FindDeep(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AlwaysAnimate ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
            _graph = PlayableGraph.Create(name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 2);
            _graph.Connect(_mixer, 0, _layers, 0);
            _layers.SetInputWeight(0, 1f);
            _layers.SetInputWeight(1, 0f);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            output.SetSourcePlayable(_layers);
            _graph.Play();
        }

        public CharacterRig Rider;
        public static float HorseYaw = 0f;
        /// <summary>Capture mode renders the camera by hand, so visibility culling would freeze every pose.</summary>
        public static bool AlwaysAnimate;

        public void Play(string clipName, float fade = 0.2f, float speed = 1f, float startTime = -1f)
        {
            if (Character == "Horse")
            {
                string riderClip = clipName;
                if (clipName.StartsWith("Walking")) clipName = "Walk";
                else if (clipName.StartsWith("Running")) clipName = "Gallop";
                else if (clipName.Contains("Attack")) clipName = "Attack_Kick";
                else if (clipName.StartsWith("Hit")) clipName = "Idle_HitReact_Left";
                else if (clipName.StartsWith("Death")) clipName = "Death";
                else if (clipName == "Cheer") clipName = "Idle_2";
                else clipName = "Idle";
                if (Rider != null) Rider.Play(riderClip, fade, speed, startTime);
            }
            else if (Mounted && !clipName.StartsWith("Death"))
            {
                // a rider keeps the saddle pose; arm work goes through the upper-body overlay
                if (clipName.Contains("Attack") || clipName.Contains("Hit") || clipName.Contains("Block") || clipName == "Cheer") Overlay(clipName, speed);
                clipName = "Sit_Chair_Idle";
            }
            if (_clips == null) _clips = ArtLibrary.ClipsFor(Character);
            if (!_graph.IsValid()) return;
            if (!_clips.ContainsKey(clipName) && Character == "Horse") Debug.LogWarning("Horse clip missing: " + clipName + " have " + string.Join(",", _clips.Keys));
            if (clipName == _currentName && _current.IsValid())
            {
                _current.SetSpeed(speed);
                return;
            }
            if (!_clips.TryGetValue(clipName, out var clip)) return;
            if (_previous.IsValid())
            {
                _graph.Disconnect(_mixer, 1);
                _previous.Destroy();
            }
            if (_current.IsValid())
            {
                _graph.Disconnect(_mixer, 0);
                _previous = _current;
                _graph.Connect(_previous, 0, _mixer, 1);
            }
            _current = AnimationClipPlayable.Create(_graph, clip);
            _current.SetSpeed(speed);
            if (startTime >= 0f) _current.SetTime(startTime * clip.length);
            if (!clip.isLooping) _current.SetDuration(clip.length);
            _graph.Connect(_current, 0, _mixer, 0);
            _currentName = clipName;
            _fade = fade <= 0f || !_previous.IsValid() ? 1f : 0f;
            _fadeSpeed = fade <= 0f ? 100f : 1f / fade;
            Blend();
        }

        /// <summary>Plays a clip on the arms, chest and head only (for riders).</summary>
        public void Overlay(string clipName, float speed = 1f)
        {
            if (_clips == null) _clips = ArtLibrary.ClipsFor(Character);
            if (!_graph.IsValid() || !_clips.TryGetValue(clipName, out var clip)) return;
            if (GetComponent<Animator>() is Animator a && a.isHuman)
            {
                if (_humanUpper == null)
                {
                    _humanUpper = new AvatarMask();
                    for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                        _humanUpper.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head
                            || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                            || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
                }
            }
            else if (_upperBody == null)
            {
                var chest = FindDeep(transform, "chest");
                var paths = new List<string>();
                if (chest != null) Collect(transform, chest, paths);
                _upperBody = new AvatarMask { transformCount = paths.Count };
                for (int i = 0; i < paths.Count; i++)
                {
                    _upperBody.SetTransformPath(i, paths[i]);
                    _upperBody.SetTransformActive(i, true);
                }
            }
            if (_overlay.IsValid())
            {
                _graph.Disconnect(_layers, 1);
                _overlay.Destroy();
            }
            _overlay = AnimationClipPlayable.Create(_graph, clip);
            _overlay.SetSpeed(speed);
            _overlay.SetDuration(clip.length);
            _graph.Connect(_overlay, 0, _layers, 1);
            var animatorForMask = GetComponent<Animator>();
            _layers.SetLayerMaskFromAvatarMask(1, animatorForMask != null && animatorForMask.isHuman ? _humanUpper : _upperBody);
            _layers.SetInputWeight(1, 1f);
            _overlayUntil = Time.time + clip.length / Mathf.Max(0.01f, speed);
        }

        private static void Collect(Transform root, Transform node, List<string> paths)
        {
            paths.Add(Path(root, node));
            for (int i = 0; i < node.childCount; i++) Collect(root, node.GetChild(i), paths);
        }

        private static string Path(Transform root, Transform node)
        {
            var parts = new List<string>();
            for (var t = node; t != null && t != root; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        /// <summary>Evaluates the graph immediately so a pose is visible in the very next render.</summary>
        public void Evaluate(float dt = 0f)
        {
            if (_graph.IsValid()) _graph.Evaluate(dt);
        }

        public float ClipLength(string clipName)
        {
            if (_clips == null) _clips = ArtLibrary.ClipsFor(Character);
            return _clips.TryGetValue(clipName, out var clip) ? clip.length : 1f;
        }

        private void Update()
        {
            if (_fade < 1f)
            {
                _fade = Mathf.Min(1f, _fade + Time.deltaTime * _fadeSpeed);
                Blend();
            }
            if (_overlay.IsValid() && Time.time > _overlayUntil)
            {
                float w = Mathf.MoveTowards(_layers.GetInputWeight(1), 0f, Time.deltaTime * 5f);
                _layers.SetInputWeight(1, w);
            }
        }

        private void Blend()
        {
            _mixer.SetInputWeight(0, _fade);
            _mixer.SetInputWeight(1, _previous.IsValid() ? 1f - _fade : 0f);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }

    /// <summary>
    /// Holds a bow or spear the way a person would, whatever the hand bone is doing: the grip stays in the
    /// hand, the bow stands upright facing the target, the spear rides upright and drops level to stab.
    /// </summary>
    public sealed class WeaponHold : MonoBehaviour
    {
        public Transform Slot;
        public Transform Character;
        public bool Spear;
        public Vector3 Axis = Vector3.up;
        public Vector3 Thin = Vector3.right;
        public Vector3 Grip;
        private CharacterRig _rig;
        private float _level;

        public void LateUpdate()
        {
            if (Slot == null || Character == null) return;
            if (_rig == null) _rig = Character.GetComponent<CharacterRig>();
            var forward = Character.forward;
            var right = Character.right;
            Vector3 along;
            if (Spear)
            {
                bool striking = _rig != null && _rig.Current != null && _rig.Current.Contains("Attack");
                _level = Mathf.MoveTowards(_level, striking ? 1f : 0f, Time.deltaTime * 6f);
                along = Vector3.Slerp((Vector3.up * 1f + forward * 0.28f).normalized, (forward + Vector3.up * 0.12f).normalized, _level);
            }
            else
            {
                along = Vector3.up;
            }
            var local = Quaternion.LookRotation(Axis, Thin);
            // a bow is turned three-eighths toward the viewer side so its curve reads from the front and the side
            var flat = Spear ? right : (right + forward * 1.2f).normalized;
            var world = Quaternion.LookRotation(along, Vector3.ProjectOnPlane(flat, along).normalized);
            transform.rotation = world * Quaternion.Inverse(local);
            transform.position += Slot.position - transform.TransformPoint(Grip);
        }
    }

    /// <summary>
    /// Keeps a rider in the saddle of an animated horse and translates troop clips into horse clips:
    /// walking becomes Walk, running becomes Gallop, attacks become a rider swing plus a horse kick.
    /// </summary>
    public sealed class CavalryRoot : MonoBehaviour
    {
        public CharacterRig Horse;
        public CharacterRig Rider;
        public Transform Seat;
        public float Height = 1f;
        public static float SeatDrop = 0.36f;
        public static float SeatForward = 0f;

        private void LateUpdate()
        {
            if (Seat == null || Rider == null) return;
            var facing = transform.rotation * Quaternion.Inverse(Quaternion.Euler(0f, CharacterRig.HorseYaw, 0f));
            Rider.transform.rotation = facing;
            Rider.transform.position = Seat.position + Vector3.down * (SeatDrop * Height) + facing * Vector3.forward * (SeatForward * Height);
        }

        private void OnDisable()
        {
            if (Rider != null) Rider.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (Rider != null) Rider.gameObject.SetActive(true);
        }

        private void OnDestroy()
        {
            if (Rider != null) Destroy(Rider.gameObject);
        }
    }
}
