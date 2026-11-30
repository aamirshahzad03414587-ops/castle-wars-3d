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
            Paint(go, Material(material));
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

        public static Dictionary<string, AnimationClip> ClipsFor(string character)
        {
            if (Clips.TryGetValue(character, out var map)) return map;
            map = new Dictionary<string, AnimationClip>();
            foreach (var clip in Resources.LoadAll<AnimationClip>("Art/Characters/" + character))
            {
                if (clip.name.StartsWith("__preview")) continue;
                map[clip.name] = clip;
            }
            Clips[character] = map;
            return map;
        }
    }

    public enum CharacterRole
    {
        Infantry,
        Archer,
        Commander,
        Raider,
        Citizen,
        CitizenWorker
    }

    /// <summary>
    /// A KayKit character with real skinned walk, attack and death clips, played through the Playables API.
    /// Weapons that do not belong to the role are hidden.
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        public CharacterRole Role;
        public string Character;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _current;
        private AnimationClipPlayable _previous;
        private float _fade = 1f;
        private float _fadeSpeed = 6f;
        private string _currentName;
        private Dictionary<string, AnimationClip> _clips;

        public string Current => _currentName;

        public static CharacterRig Create(CharacterRole role, Transform parent, Vector3 localPos, float height = 1f, int variant = 0)
        {
            string character;
            string material;
            string[] keep;
            switch (role)
            {
                case CharacterRole.Infantry:
                    character = "Knight"; material = "Knight"; keep = new[] { "1H_Sword", variant % 2 == 0 ? "Rectangle_Shield" : "Badge_Shield" }; break;
                case CharacterRole.Archer:
                    character = variant % 2 == 0 ? "Rogue" : "RogueHooded"; material = "Rogue"; keep = new[] { "2H_Crossbow" }; break;
                case CharacterRole.Commander:
                    character = "Mage"; material = "Mage"; keep = new[] { "2H_Staff" }; break;
                case CharacterRole.Raider:
                    character = "Barbarian"; material = "Barbarian"; keep = variant % 3 == 0 ? new[] { "2H_Axe" } : new[] { "1H_Axe", "Barbarian_Round_Shield" }; break;
                case CharacterRole.CitizenWorker:
                    character = "Barbarian"; material = "Barbarian"; keep = new[] { "Mug" }; break;
                default:
                    character = variant % 2 == 0 ? "RogueHooded" : "Rogue"; material = "Rogue"; keep = new string[0]; break;
            }
            var go = ArtLibrary.Spawn("Characters/" + character, parent, localPos, 1f, 0f, material);
            go.name = role + " " + character;
            var weapons = new[] { "1H_Sword_Offhand", "Badge_Shield", "Rectangle_Shield", "Round_Shield", "Spike_Shield", "1H_Sword", "2H_Sword",
                "Knife_Offhand", "1H_Crossbow", "2H_Crossbow", "Knife", "Throwable", "Spellbook", "Spellbook_open", "1H_Wand", "2H_Staff",
                "1H_Axe_Offhand", "Barbarian_Round_Shield", "1H_Axe", "2H_Axe", "Mug" };
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (System.Array.IndexOf(weapons, r.name) >= 0) r.gameObject.SetActive(System.Array.IndexOf(keep, r.name) >= 0);
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = false;
            }
            // KayKit characters stand about 2.45 units tall in their own space.
            go.transform.localScale = Vector3.one * (height / 2.45f);
            var rig = go.AddComponent<CharacterRig>();
            rig.Role = role;
            rig.Character = character;
            return rig;
        }

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            if (animator == null) animator = gameObject.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _graph = PlayableGraph.Create(name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            output.SetSourcePlayable(_mixer);
            _graph.Play();
        }

        public void Play(string clipName, float fade = 0.2f, float speed = 1f, float startTime = -1f)
        {
            if (_clips == null) _clips = ArtLibrary.ClipsFor(Character);
            if (!_graph.IsValid()) return;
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
}
