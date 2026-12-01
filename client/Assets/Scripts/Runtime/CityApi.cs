using System;
using System.Collections;
using System.Text;
using CastleWars.Simulation;
using UnityEngine;
using UnityEngine.Networking;

namespace CastleWars.Client
{
    [Serializable]
    public class ResourceDto
    {
        public string id;
        public float amount;
    }

    [Serializable]
    public class StorageDto
    {
        public string id;
        public float cap;
        public float protectedAmount;
        public float perHour;
    }

    [Serializable]
    public class CostDto
    {
        public string id;
        public int amount;
    }

    [Serializable]
    public class BuildingDto
    {
        public string id;
        public string kind;
        public string name;
        public int level;
        public int x;
        public int y;
        public int width;
        public int height;
        public int stage;
        public bool busy;
        public string finishesAt;
        public int nextLevel;
        public int nextSeconds;
        public bool canUpgrade;
        public string blockCode;
        public string blockMessage;
        public bool bespokeMesh;
        public CostDto[] costs;
        public CostDto[] needs;
        public CostDto[] perHour;
        public CostDto[] nextPerHour;
        /// <summary>M15: "" when DEMOLISH is allowed, else why not.</summary>
        public string demolishBlock;
        public bool canMove;
        /// <summary>M15: what CANCEL returns while masons are at work.</summary>
        public CostDto[] cancelRefund;
        /// <summary>M10c: 0/90/180/270 and the footprint class.</summary>
        public int rotation;
        public string footprint;
    }

    [Serializable]
    public class BuildOptionDto
    {
        public string kind;
        public string name;
        public int width;
        public int height;
        public int seconds;
        public bool available;
        public string blockCode;
        public string blockMessage;
        public bool bespokeMesh;
        public CostDto[] costs;
        /// <summary>M10c: footprint class, how many may stand, how many stand, laid at once.</summary>
        public string footprint;
        public int maxCount = 1;
        public int count;
        public bool instant;
    }

    /// <summary>M10c: the castle interior grid (128-tile frame of 4 m tiles, centred unlocked square).</summary>
    [Serializable]
    public class GridDto
    {
        public int frame = 128;
        public int tileMeters = 4;
        public int size = 32;
        public int offset = 48;
        public int maxSize = 128;
        public int nextSize;
        public int nextKeepLevel;
        public CostDto[] nextCosts;
    }

    [Serializable]
    public class CityPayloadDto
    {
        public string serverNow;
        public string accountId;
        public string displayName;
        public bool isGuest;
        public string stateId;
        public string stateName;
        public int castleLevel;
        public int queueSlots;
        public int queueUsed;
        public int power;
        public string castleSkinId;
        public string legionSkinId;
        public bool cosmeticsAffectStats;
        public ResourceDto[] resources;
        public StorageDto[] storage;
        public BuildingDto[] buildings;
        public BuildOptionDto[] buildOptions;
        /// <summary>M10b: citizens housed, happiness 0-100, mood line.</summary>
        public int citizens;
        public int happiness = 100;
        public string mood;
        public GridDto grid;
    }

    [Serializable]
    public class MutationDto
    {
        public bool replayed;
        public string error;
        public string message;
        public CityPayloadDto city;
    }

    [Serializable]
    public class AuthDto
    {
        public string accessToken;
        public string refreshToken;
        public string expiresAt;
        public string accountId;
        public string displayName;
        public bool isGuest;
        public string stateId;
        public string error;
        public string message;
    }

    [Serializable]
    public class GuestRequestDto
    {
        public string deviceId;
        public string displayName;
    }

    [Serializable]
    public class EmailRequestDto
    {
        public string email;
        public string password;
        public string displayName;
    }

    [Serializable]
    public class AppointDto
    {
        public string description;
    }

    [Serializable]
    public class FieldDto
    {
        public string serverNow;
        public string error;
        public string message;
        public StackDto[] troops;
        public TrainingDto[] training;
        public bool hasCommander;
        public CommanderDto commander;
        public NpcDto[] npcs;
        public bool hasMarch;
        public MarchDto march;
        public bool hasReport;
        public string reportJson;
    }

    [Serializable]
    public class StackDto
    {
        public string unitId;
        public int tier;
        public int count;
    }

    [Serializable]
    public class TrainingDto
    {
        public string id;
        public string unitId;
        public int tier;
        public int count;
        public string hall;
        public string finishesAt;
    }

    [Serializable]
    public class CommanderDto
    {
        public string id;
        public string name;
        public string title;
        public string role;
        public string rarity;
        public int power;
        public string abilityName;
        public string abilityType;
    }

    [Serializable]
    public class NpcDto
    {
        public string id;
        public string campId;
        public string name;
        public int x;
        public int y;
        public string terrain;
        public int level;
        public bool defeated;
        public StackDto[] troops;
    }

    [Serializable]
    public class MarchDto
    {
        public string id;
        public string npcId;
        public string npcName;
        public string departsAt;
        public string arrivesAt;
        public StackDto[] troops;
    }

    [Serializable]
    public class ReportEnvelope
    {
        public string npcName;
        public ReportBody report;
        public CostDto[] rewards;
    }

    [Serializable]
    public class ReportBody
    {
        public string winner;
        public string summary;
        public string commanderName;
        public string terrain;
        public RoundDto[] rounds;
        public CasualtyDto[] attacker;
        public CasualtyDto[] defender;
    }

    [Serializable]
    public class CasualtyDto
    {
        public string unitId;
        public int tier;
        public int lost;
        public int remaining;
    }

    [Serializable]
    public class RoundDto
    {
        public int number;
        public float attackerDamage;
        public float defenderDamage;
        public float attackerMorale;
        public float defenderMorale;
        public string note;
    }

    [Serializable]
    public class PlaceRequestDto
    {
        public string buildingId;
        public int x;
        public int y;
        public int rotation;
    }

    [Serializable]
    public class MoveRequestDto
    {
        public int x;
        public int y;
        public int rotation;
    }

    [Serializable]
    public class RotateRequestDto
    {
        public int rotation;
    }

    /// <summary>
    /// Talks to the ASP.NET API. The client displays what the server returns.
    /// It does not grant resources, finish buildings, or keep a second copy of the rules.
    /// </summary>
    public sealed class CityApi : MonoBehaviour
    {
        public string BaseUrl = "http://127.0.0.1:5088";
        public string AccessToken;
        /// <summary>When set, every route is answered on the device by the offline realm instead of over HTTP.</summary>
        public OfflineRealm Offline;
        public bool IsOffline => Offline != null;

        public void Guest(string deviceId, string displayName, Action<AuthDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new GuestRequestDto { deviceId = deviceId, displayName = displayName });
            StartCoroutine(Post("/api/auth/guest", body, null, text =>
            {
                var auth = JsonUtility.FromJson<AuthDto>(text);
                if (auth == null || string.IsNullOrEmpty(auth.accessToken)) fail(auth != null && !string.IsNullOrEmpty(auth.message) ? auth.message : "The server did not return a token.");
                else ok(auth);
            }, fail));
        }

        public void Register(string email, string password, string displayName, Action<AuthDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new EmailRequestDto { email = email, password = password, displayName = displayName });
            StartCoroutine(Post("/api/auth/register", body, null, text => FinishAuth(text, ok, fail), fail));
        }

        public void Login(string email, string password, Action<AuthDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new EmailRequestDto { email = email, password = password });
            StartCoroutine(Post("/api/auth/login", body, null, text => FinishAuth(text, ok, fail), fail));
        }

        public void GetCity(Action<CityPayloadDto> ok, Action<string> fail)
        {
            StartCoroutine(Send("GET", "/api/city", null, null, text =>
            {
                var city = JsonUtility.FromJson<CityPayloadDto>(text);
                if (city == null || city.buildings == null) fail("The city payload could not be read.");
                else ok(city);
            }, fail));
        }

        public void Place(string kind, int x, int y, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail) => Place(kind, x, y, 0, idempotencyKey, ok, fail);

        public void Place(string kind, int x, int y, int rotation, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new PlaceRequestDto { buildingId = kind, x = x, y = y, rotation = rotation });
            StartCoroutine(Post("/api/city/buildings", body, idempotencyKey, text => FinishCity(text, ok, fail), fail));
        }

        /// <summary>M10c: turn a hall in place (server-checked).</summary>
        public void Rotate(string buildingId, int rotation, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new RotateRequestDto { rotation = rotation });
            StartCoroutine(Post("/api/city/buildings/" + buildingId + "/rotate", body, idempotencyKey, text => FinishCity(text, ok, fail), fail));
        }

        /// <summary>M15: stop the masons (half the level's cost back), tear a hall down, or move it (all server-checked).</summary>
        public void CancelWork(string buildingId, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail) =>
            StartCoroutine(Post("/api/city/buildings/" + buildingId + "/cancel", "{}", idempotencyKey, text => FinishCity(text, ok, fail), fail));

        public void Demolish(string buildingId, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail) =>
            StartCoroutine(Post("/api/city/buildings/" + buildingId + "/demolish", "{}", idempotencyKey, text => FinishCity(text, ok, fail), fail));

        public void Move(string buildingId, int x, int y, int rotation, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new MoveRequestDto { x = x, y = y, rotation = rotation });
            StartCoroutine(Post("/api/city/buildings/" + buildingId + "/move", body, idempotencyKey, text => FinishCity(text, ok, fail), fail));
        }

        /// <summary>M10c: buy the next ring of land.</summary>
        public void UnlockLand(string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail)
        {
            StartCoroutine(Post("/api/city/land/unlock", "{}", idempotencyKey, text => FinishCity(text, ok, fail), fail));
        }

        public void Upgrade(string buildingId, string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail)
        {
            StartCoroutine(Post("/api/city/buildings/" + buildingId + "/upgrade", "{}", idempotencyKey, text => FinishCity(text, ok, fail), fail));
        }

        public void Field(Action<FieldDto> ok, Action<string> fail)
        {
            StartCoroutine(Send("GET", "/api/field", null, null, text =>
            {
                var field = JsonUtility.FromJson<FieldDto>(text);
                if (field == null) fail("The field could not be read.");
                else ok(field);
            }, fail));
        }

        public void Train(string unitId, int count, int tier, string key, Action<FieldDto> ok, Action<string> fail)
        {
            var body = "{\"unitId\":\"" + unitId + "\",\"count\":" + count + ",\"tier\":" + tier + "}";
            StartCoroutine(Post("/api/field/train", body, key, text => FinishField(text, ok, fail), fail));
        }

        public void Appoint(string description, string key, Action<FieldDto> ok, Action<string> fail)
        {
            var body = JsonUtility.ToJson(new AppointDto { description = description });
            StartCoroutine(Post("/api/field/commander", body, key, text => FinishField(text, ok, fail), fail));
        }

        public void March(string npcId, string unitId, int count, string key, Action<FieldDto> ok, Action<string> fail)
        {
            var body = "{\"npcId\":\"" + npcId + "\",\"stacks\":[{\"unitId\":\"" + unitId + "\",\"tier\":1,\"count\":" + count + "}]}";
            StartCoroutine(Post("/api/field/march", body, key, text => FinishField(text, ok, fail), fail));
        }

        public void MarchRaw(string json, string key, Action<FieldDto> ok, Action<string> fail)
        {
            StartCoroutine(Post("/api/field/march", json, key, text => FinishField(text, ok, fail), fail));
        }

        public void Progress(Action<DeskReply> ok, Action<string> fail)
        {
            StartCoroutine(Send("GET", "/api/progress", null, null, text => FinishDesk(text, ok, fail), fail));
        }

        /// <summary>Heroes, research, hospital, quests, campaign, reports: one route, decided by the shared ProgressionDesk.</summary>
        public void ProgressAct(DeskRequest request, string key, Action<DeskReply> ok, Action<string> fail)
        {
            StartCoroutine(Post("/api/progress", JsonUtility.ToJson(request), key, text => FinishDesk(text, ok, fail), fail));
        }

        /// <summary>GET /health on the online server (no sign-in), for the TEST button.</summary>
        public void Health(Action<string> ok, Action<string> fail)
        {
            var offline = Offline;
            Offline = null;
            StartCoroutine(Send("GET", "/health", null, null, text => ok(text), fail));
            Offline = offline;
        }

        /// <summary>Alliances, the state map and the weekly war: one route, decided by the shared WorldDesk (bot lords offline).</summary>
        public void World(Action<WorldReply> ok, Action<string> fail) => World(-1, -1, ok, fail);

        /// <summary>M10c: the state map streamed round a tile (chunks of 32 tiles round x,y; -1,-1 is your keep).</summary>
        public void World(int x, int y, Action<WorldReply> ok, Action<string> fail)
        {
            string path = x >= 0 && y >= 0 ? "/api/world?x=" + x + "&y=" + y : "/api/world";
            StartCoroutine(Send("GET", path, null, null, text => FinishWorld(text, ok, fail), fail));
        }

        public void WorldAct(WorldRequest request, string key, Action<WorldReply> ok, Action<string> fail)
        {
            StartCoroutine(Post("/api/world", JsonUtility.ToJson(request), key, text => FinishWorld(text, ok, fail), fail));
        }

        private static void FinishWorld(string text, Action<WorldReply> ok, Action<string> fail)
        {
            WorldReply reply = null;
            try { reply = JsonUtility.FromJson<WorldReply>(text); } catch (Exception) { reply = null; }
            if (reply == null || (reply.world == null && string.IsNullOrEmpty(reply.error))) { fail("The state map could not be read."); return; }
            ok(reply);
        }

        private static void FinishDesk(string text, Action<DeskReply> ok, Action<string> fail)
        {
            DeskReply reply = null;
            try { reply = JsonUtility.FromJson<DeskReply>(text); } catch (Exception) { reply = null; }
            if (reply == null || (reply.progress == null && string.IsNullOrEmpty(reply.error))) { fail("The kingdom ledger could not be read."); return; }
            ok(reply);
        }

        public void Collect(string idempotencyKey, Action<CityPayloadDto> ok, Action<string> fail)
        {
            StartCoroutine(Post("/api/city/collect", "{}", idempotencyKey, text => FinishCity(text, ok, fail), fail));
        }

        private static void FinishAuth(string text, Action<AuthDto> ok, Action<string> fail)
        {
            var auth = JsonUtility.FromJson<AuthDto>(text);
            if (auth == null || string.IsNullOrEmpty(auth.accessToken)) fail(auth != null && !string.IsNullOrEmpty(auth.message) ? auth.message : "Sign-in failed.");
            else ok(auth);
        }

        private static void FinishField(string text, Action<FieldDto> ok, Action<string> fail)
        {
            var field = JsonUtility.FromJson<FieldDto>(text);
            if (field != null && !string.IsNullOrEmpty(field.error))
            {
                fail(string.IsNullOrEmpty(field.message) ? field.error : field.message);
                return;
            }
            if (field == null) fail("The field answer could not be read.");
            else ok(field);
        }

        private static void FinishCity(string text, Action<CityPayloadDto> ok, Action<string> fail)
        {
            var mutation = JsonUtility.FromJson<MutationDto>(text);
            if (mutation != null && !string.IsNullOrEmpty(mutation.error))
            {
                fail(string.IsNullOrEmpty(mutation.message) ? mutation.error : mutation.message);
                return;
            }
            if (mutation == null || mutation.city == null || mutation.city.buildings == null)
            {
                fail("The server answer could not be read.");
                return;
            }
            ok(mutation.city);
        }

        private IEnumerator Post(string path, string json, string idempotencyKey, Action<string> ok, Action<string> fail)
        {
            yield return Send("POST", path, json, idempotencyKey, ok, fail);
        }

        private IEnumerator Send(string method, string path, string json, string idempotencyKey, Action<string> ok, Action<string> fail)
        {
            if (Offline != null)
            {
                yield return null;
                ok(Offline.Handle(method, path, json, idempotencyKey));
                yield break;
            }
            var url = BaseUrl.TrimEnd('/') + path;
            using (var request = new UnityWebRequest(url, method))
            {
                if (!string.IsNullOrEmpty(json))
                {
                    var bytes = Encoding.UTF8.GetBytes(json);
                    request.uploadHandler = new UploadHandlerRaw(bytes);
                }
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(AccessToken)) request.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                if (!string.IsNullOrEmpty(idempotencyKey)) request.SetRequestHeader("Idempotency-Key", idempotencyKey);
                // a free Render web service sleeps after 15 idle minutes and takes about a minute to wake
                request.timeout = 75;
                yield return request.SendWebRequest();
                var text = request.downloadHandler != null ? request.downloadHandler.text : "";
                if (request.result != UnityWebRequest.Result.Success)
                {
                    var parsed = JsonUtility.FromJson<AuthDto>(text);
                    var message = parsed != null && !string.IsNullOrEmpty(parsed.message) ? parsed.message : request.error;
                    if (string.IsNullOrEmpty(message)) message = "The realm did not answer.";
                    fail(message + " (" + url + ")");
                }
                else ok(text);
            }
        }
    }
}
