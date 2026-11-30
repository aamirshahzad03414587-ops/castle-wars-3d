using System;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using CastleWars.Simulation;

namespace CastleWars.Client
{
    /// <summary>
    /// Region markers, a representative squad, and a battle playback.
    /// Positions and the winner come from the server. This view does not resolve combat.
    /// </summary>
    public sealed class FieldPresenter : MonoBehaviour
    {
        public const float MapScale = 0.85f;
        public static readonly Vector3 Origin = new Vector3(0f, 0f, -42f);

        private CityApi _api;
        private StrategyCamera _camera;
        private Text _log;
        private FieldDto _field;
        private Canvas _canvas;
        private Transform _map;
        private Transform _squad;
        private Transform _battle;
        private DateTime _serverNow;
        private DateTime _receivedAt;
        private float _nextPoll;
        private bool _playing;

        public void Bind(CityApi api, StrategyCamera camera)
        {
            _api = api;
            _camera = camera;
            BuildMap();
            BuildPanel();
        }

        public void Open()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(true);
            Refresh();
        }

        public void Refresh()
        {
            if (_api == null || string.IsNullOrEmpty(_api.AccessToken)) return;
            _api.Field(Apply, message => { if (_log != null) _log.text = message; });
        }

        private void Update()
        {
            if (_field == null || _playing) return;
            MoveSquad();
            if (Time.unscaledTime < _nextPoll || !SomethingDue()) return;
            _nextPoll = Time.unscaledTime + 2f;
            Refresh();
        }

        private void MoveSquad()
        {
            if (!_field.hasMarch || _squad == null) return;
            var npc = Find(_field.march.npcId);
            if (npc == null) return;
            if (!DateTime.TryParse(_field.march.departsAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var depart)) return;
            if (!DateTime.TryParse(_field.march.arrivesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var arrive)) return;
            var now = _serverNow + (DateTime.UtcNow - _receivedAt);
            double span = (arrive - depart).TotalSeconds;
            float t = span <= 0.01 ? 1f : Mathf.Clamp01((float)((now - depart).TotalSeconds / span));
            _squad.position = Vector3.Lerp(Marker(0, 0), Marker(npc.x, npc.y), t);
        }

        private bool SomethingDue()
        {
            var now = _serverNow + (DateTime.UtcNow - _receivedAt);
            if (_field.hasMarch && DateTime.TryParse(_field.march.arrivesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var arrive) && now >= arrive)
            {
                return true;
            }
            if (_field.training == null) return false;
            for (int i = 0; i < _field.training.Length; i++)
            {
                if (DateTime.TryParse(_field.training[i].finishesAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var finish) && now >= finish)
                {
                    return true;
                }
            }
            return false;
        }

        private void Apply(FieldDto field)
        {
            _field = field;
            if (DateTime.TryParse(field.serverNow, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var server))
            {
                _serverNow = server.ToUniversalTime();
                _receivedAt = DateTime.UtcNow;
            }
            RebuildMarkers();
            if (_field.hasMarch)
            {
                _squad.gameObject.SetActive(true);
            }
            else _squad.gameObject.SetActive(false);
            _log.text = Describe(field);
        }

        private void RebuildMarkers()
        {
            for (int i = _map.childCount - 1; i >= 0; i--)
            {
                if (_map.GetChild(i).name.StartsWith("Camp", StringComparison.Ordinal)) Destroy(_map.GetChild(i).gameObject);
            }
            var home = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            home.name = "Camp home";
            home.transform.SetParent(_map, false);
            home.transform.position = Marker(0, 0);
            home.transform.localScale = new Vector3(0.8f, 0.4f, 0.8f);
            home.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(new Color(0.75f, 0.62f, 0.28f));
            if (_field.npcs == null) return;
            for (int i = 0; i < _field.npcs.Length; i++)
            {
                var npc = _field.npcs[i];
                var pin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pin.name = "Camp " + npc.campId;
                pin.transform.SetParent(_map, false);
                pin.transform.position = Marker(npc.x, npc.y) + Vector3.up * 0.4f;
                pin.transform.localScale = npc.defeated ? new Vector3(0.4f, 0.2f, 0.4f) : new Vector3(0.7f, 0.9f, 0.7f);
                pin.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(npc.defeated ? new Color(0.3f, 0.3f, 0.3f) : new Color(0.55f, 0.18f, 0.14f));
                var label = new GameObject("Name");
                label.transform.SetParent(pin.transform, false);
                label.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                var text = label.AddComponent<TextMesh>();
                text.text = npc.name;
                text.characterSize = 0.15f;
                text.anchor = TextAnchor.MiddleCenter;
                text.color = Color.white;
                text.fontSize = 32;
            }
        }

        private void BuildMap()
        {
            _map = new GameObject("Region map").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "TEMPORARY region ground";
            ground.transform.SetParent(_map, false);
            ground.transform.position = Origin + new Vector3(6f, 0f, 8f);
            ground.transform.localScale = new Vector3(4.5f, 1f, 4.5f);
            ground.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(new Color(0.22f, 0.28f, 0.2f));
            ground.AddComponent<TemporaryVisual>().ReplacementNote = "Region ground is a flat placeholder. NPC pins are server coordinates.";
            _squad = new GameObject("Representative squad").transform;
            _squad.SetParent(_map, false);
            for (int i = 0; i < 4; i++)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "TEMPORARY squad";
                body.transform.SetParent(_squad, false);
                body.transform.localPosition = new Vector3((i % 2) * 0.45f, 0.45f, (i / 2) * 0.45f);
                body.transform.localScale = new Vector3(0.25f, 0.35f, 0.25f);
                body.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(new Color(0.25f, 0.35f, 0.55f));
                var collider = body.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }
            _squad.gameObject.SetActive(false);
            _squad.gameObject.AddComponent<TemporaryVisual>().ReplacementNote = "Four bodies stand in for the whole company. The count is on the server.";
            _battle = new GameObject("Battle stage").transform;
            _battle.SetParent(_map, false);
            _battle.gameObject.SetActive(false);
        }

        private void BuildPanel()
        {
            var canvasGo = new GameObject("Field UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            _canvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;
            canvasGo.SetActive(false);
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();
            var font = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(420f, 640f);
            rect.anchoredPosition = new Vector2(-16f, 40f);
            var image = panel.AddComponent<Image>();
            image.color = new Color(0.08f, 0.07f, 0.06f, 0.9f);
            var textGo = new GameObject("Log");
            textGo.transform.SetParent(panel.transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0f, 0.35f);
            textRect.anchorMax = new Vector2(1f, 1f);
            textRect.offsetMin = new Vector2(12f, 0f);
            textRect.offsetMax = new Vector2(-12f, -12f);
            _log = textGo.AddComponent<Text>();
            _log.font = font;
            _log.fontSize = 16;
            _log.color = new Color(0.92f, 0.86f, 0.72f);
            _log.alignment = TextAnchor.UpperLeft;
            _log.horizontalOverflow = HorizontalWrapMode.Wrap;
            _log.verticalOverflow = VerticalWrapMode.Overflow;
            _log.text = "Field. Train infantry or archers, appoint one commander, then march.";
            Row(panel.transform, font, "Train militia", -20f, () => Train("militia"));
            Row(panel.transform, font, "Train archers", -70f, () => Train("bowmen"));
            Row(panel.transform, font, "Appoint", -120f, Appoint);
            Row(panel.transform, font, "March", -170f, March);
            Row(panel.transform, font, "Watch report", -220f, Watch);
            Row(panel.transform, font, "Back to city", -270f, Close);
        }

        private void Train(string unit)
        {
            _api.Train(unit, 3, 1, "train-" + Guid.NewGuid().ToString("N"), Apply, message => _log.text = message);
        }

        private void Appoint()
        {
            _api.Appoint("a warden of the ruined gate", "appoint-" + Guid.NewGuid().ToString("N"), Apply, message => _log.text = message);
        }

        private void March()
        {
            if (_field == null || _field.npcs == null) return;
            NpcDto target = null;
            for (int i = 0; i < _field.npcs.Length; i++)
            {
                if (!_field.npcs[i].defeated) { target = _field.npcs[i]; break; }
            }
            if (target == null) { _log.text = "No camp left standing."; return; }
            string unit = null;
            int send = 0;
            if (_field.troops != null)
            {
                for (int i = 0; i < _field.troops.Length; i++)
                {
                    var id = _field.troops[i].unitId;
                    if (_field.troops[i].count > 0 && (id == "militia" || id == "bowmen"))
                    {
                        unit = id;
                        send = _field.troops[i].count;
                        break;
                    }
                }
            }
            if (unit == null || send <= 0) { _log.text = "No infantry or archers are home."; return; }
            _camera.FocusOn(Marker(target.x, target.y));
            _api.March(target.id, unit, send, "march-" + Guid.NewGuid().ToString("N"), Apply, message => _log.text = message);
        }

        private void Watch()
        {
            if (_field == null || string.IsNullOrEmpty(_field.reportJson))
            {
                _log.text = "No battle report yet.";
                return;
            }
            var report = JsonUtility.FromJson<ReportEnvelope>(_field.reportJson);
            if (report == null || report.report == null || report.report.rounds == null)
            {
                _log.text = "The report could not be read.";
                return;
            }
            StopAllCoroutines();
            StartCoroutine(Play(report));
        }

        private IEnumerator Play(ReportEnvelope envelope)
        {
            _playing = true;
            _battle.gameObject.SetActive(true);
            _camera.FocusOn(Origin + new Vector3(6f, 0f, 8f));
            ClearBattle();
            var attackers = Group(-2.2f, new Color(0.25f, 0.38f, 0.62f));
            var defenders = Group(2.2f, new Color(0.62f, 0.22f, 0.16f));
            var rounds = envelope.report.rounds;
            for (int i = 0; i < rounds.Length; i++)
            {
                var round = rounds[i];
                attackers.localPosition = new Vector3(-2.2f + 0.25f, 0f, 0f);
                defenders.localPosition = new Vector3(2.2f - 0.25f, 0f, 0f);
                _log.text = "Round " + round.number + " — " + round.note
                    + "\nAttack " + Mathf.RoundToInt(round.attackerDamage) + "  Defend " + Mathf.RoundToInt(round.defenderDamage)
                    + "\nMorale " + Mathf.RoundToInt(round.attackerMorale) + " / " + Mathf.RoundToInt(round.defenderMorale)
                    + "\nThis is the server report. The view does not decide the winner.";
                yield return new WaitForSeconds(1.1f);
                attackers.localPosition = new Vector3(-2.2f, 0f, 0f);
                defenders.localPosition = new Vector3(2.2f, 0f, 0f);
            }
            var reward = "";
            if (envelope.rewards != null)
            {
                for (int i = 0; i < envelope.rewards.Length; i++) reward += envelope.rewards[i].amount + " " + envelope.rewards[i].id + "  ";
            }
            _log.text = envelope.report.summary + " Winner: " + envelope.report.winner
                + (string.IsNullOrEmpty(envelope.report.commanderName) ? "" : "\nCommander " + envelope.report.commanderName)
                + (reward.Length == 0 ? "\nNo reward." : "\nReward " + reward);
            _playing = false;
        }

        private Transform Group(float x, Color color)
        {
            var group = new GameObject("side").transform;
            group.SetParent(_battle, false);
            group.localPosition = new Vector3(x, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(group, false);
                body.transform.localPosition = new Vector3(0f, 0.4f, (i - 1) * 0.5f);
                body.transform.localScale = new Vector3(0.28f, 0.35f, 0.28f);
                body.GetComponent<Renderer>().sharedMaterial = CityMaterials.Make(color);
                var collider = body.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }
            return group;
        }

        private void ClearBattle()
        {
            for (int i = _battle.childCount - 1; i >= 0; i--) Destroy(_battle.GetChild(i).gameObject);
        }

        private void Close()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            if (_camera != null)
            {
                _camera.FocusOn(new Vector3(CityGrid.CastleX * CityTerrain.Cell, 0f, CityGrid.CastleY * CityTerrain.Cell));
            }
        }

        private NpcDto Find(string id)
        {
            if (_field == null || _field.npcs == null) return null;
            for (int i = 0; i < _field.npcs.Length; i++)
            {
                if (_field.npcs[i].id == id) return _field.npcs[i];
            }
            return null;
        }

        private static Vector3 Marker(int x, int y)
        {
            return Origin + new Vector3(x * MapScale, 0f, y * MapScale);
        }

        private static string Describe(FieldDto field)
        {
            var text = "TEMPORARY field panel.\n";
            if (field.troops != null)
            {
                for (int i = 0; i < field.troops.Length; i++) text += field.troops[i].count + " " + field.troops[i].unitId + " T" + field.troops[i].tier + "\n";
            }
            if (field.training != null)
            {
                for (int i = 0; i < field.training.Length; i++) text += "Training " + field.training[i].count + " " + field.training[i].unitId + " until " + field.training[i].finishesAt + "\n";
            }
            text += field.hasCommander ? "Commander " + field.commander.name + "\n" : "No commander.\n";
            if (field.npcs != null)
            {
                for (int i = 0; i < field.npcs.Length; i++)
                {
                    var npc = field.npcs[i];
                    text += (npc.defeated ? "Fallen " : "Camp ") + npc.name + " (" + npc.x + "," + npc.y + ")\n";
                }
            }
            if (field.hasMarch) text += "Marching on " + field.march.npcName + "\n";
            return text;
        }

        private static void Row(Transform parent, Font font, string label, float y, Action click)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 250f + y);
            rect.sizeDelta = new Vector2(220f, 42f);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.42f, 0.3f, 0.12f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            var text = textGo.AddComponent<Text>();
            text.font = font;
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.95f, 0.9f, 0.78f);
            text.fontSize = 16;
        }
    }
}
