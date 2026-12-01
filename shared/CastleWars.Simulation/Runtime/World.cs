using System;
using System.Collections.Generic;

namespace CastleWars.Simulation
{
    // ---------------- stored world records (one WorldData per state; jsonb on the server, the phone save offline) ----------------

    [Serializable]
    public sealed class WorldCastle
    {
        public string id = "";
        public string lord = "";
        public string name = "";
        public int x;
        public int y;
        public int keepLevel = 1;
        public int power;
        public string allianceId = "";
        public bool bot;
        /// <summary>M10c: unix seconds of the last keep move (teleport cooldown).</summary>
        public long teleportAt;
        public List<UnitCount> defense = new List<UnitCount>();
        public long shieldUntil;
        public long lastSeen;
        /// <summary>M13: the name a bot lord had before names were made unique (WorldDesk.UniqueNames), for rollback.</summary>
        public string lordWas = "";
        /// <summary>M13: enemy soldiers this lord has defeated (soldier × tier), for the kills ranking.</summary>
        public int kills;
        /// <summary>M13: no chat or alliance mail until then (silenced after reports from several lords).</summary>
        public long silencedUntil;
        public bool welcomed;
        public long allianceMailAt;
        /// <summary>A bot keep's full garrison; losses grow back toward it (WorldDesk.Recover).</summary>
        public List<UnitCount> full = new List<UnitCount>();
        /// <summary>Fractional soldiers owed by regrowth, carried between steps.</summary>
        public double regrow;
    }

    /// <summary>A war raid on the march: soldiers left home at departsAt and fight when the column arrives.</summary>
    [Serializable]
    public sealed class Raid
    {
        public string id = "";
        public string fromId = "";
        public string fromName = "";
        public string targetId = "";
        public string targetName = "";
        public List<UnitCount> troops = new List<UnitCount>();
        public long departsAt;
        public long arrivesAt;
    }

    [Serializable]
    public sealed class ChatLine
    {
        public long at; public string fromId = ""; public string fromName = ""; public string text = ""; public bool system;
        /// <summary>Private (1:1) lines only: who it is for, and whether a bot lord has answered it.</summary>
        public string toId = ""; public string toName = ""; public bool answered;
    }

    [Serializable]
    public sealed class HelpRequest
    {
        public string id = "";
        public string fromId = "";
        public string fromName = "";
        public string kind = "";
        public string label = "";
        public List<string> helpers = new List<string>();
        public int max = 10;
        public int secondsEach = 120;
        public int claimedSeconds;
        public long createdAt;
    }

    [Serializable]
    public sealed class Alliance
    {
        public string id = "";
        public string name = "";
        public string tag = "";
        public string motto = "";
        public string leaderId = "";
        public bool bot;
        public long createdAt;
        public List<string> members = new List<string>();
        public List<ChatLine> chat = new List<ChatLine>();
        public List<HelpRequest> help = new List<HelpRequest>();
    }

    [Serializable]
    public sealed class Reinforcement
    {
        public string id = "";
        public string fromId = "";
        public string fromName = "";
        public string toId = "";
        public string toName = "";
        public string unitId = "";
        public int tier = 1;
        public int count;
        public long at;
        /// <summary>The host sent them home; the sender collects them on its next visit.</summary>
        public bool returning;
    }

    [Serializable] public sealed class WarEntry { public long at; public string text = ""; public int points; public bool ours; }

    [Serializable]
    public sealed class WarScore
    {
        public string key = "";
        public string enemyStateId = "";
        public string enemyStateName = "";
        public int ourScore;
        public int theirScore;
        public long lastBotTick;
        public string lastResult = "";
        public List<WarEntry> log = new List<WarEntry>();
    }

    [Serializable]
    public sealed class WorldData
    {
        public int version = 1;
        public string stateId = "";
        public string stateName = "";
        public int sequence = 1;
        public int cap = KingdomRules.DefaultCastleCap;
        /// <summary>A bot-run border state that stands in when the paired state has no players yet.</summary>
        public bool border;
        public long lastBotTick;
        public int seq;
        public List<WorldCastle> castles = new List<WorldCastle>();
        public List<Alliance> alliances = new List<Alliance>();
        public List<Reinforcement> reinforcements = new List<Reinforcement>();
        public WarScore war = new WarScore();
        public List<Raid> raids = new List<Raid>();
        /// <summary>Unix seconds of the last bot-garrison regrowth step.</summary>
        public long lastRecover;
        /// <summary>Bot lords were added once to fill the state (WorldDesk.FillWithBots); worlds saved before v3d-0.6 fill on their next visit.</summary>
        public bool filled;
        public List<ResourceNode> nodes = new List<ResourceNode>();
        public List<GatherMarch> gathers = new List<GatherMarch>();
        /// <summary>The state-wide Kingdom channel (t74u).</summary>
        public List<ChatLine> kingdomChat = new List<ChatLine>();
        /// <summary>Private 1:1 lines between lords of this state, newest last.</summary>
        public List<ChatLine> dms = new List<ChatLine>();
        /// <summary>Map layout version (WorldDesk.LayoutVersion); 0 = the old single round realm.</summary>
        public int layout;
        /// <summary>M12: rallies, scouts and homeward columns, scout reports and alliance structures (WorldWar.cs).</summary>
        public int warRev;
        public bool territorySeeded;
        public List<Rally> rallies = new List<Rally>();
        public List<WarMarch> marches = new List<WarMarch>();
        public List<ScoutReport> scoutReports = new List<ScoutReport>();
        public List<AllianceStructure> structures = new List<AllianceStructure>();
        /// <summary>M13: bot lord names were made unique once (WorldDesk.UniqueNames).</summary>
        public bool namesUnique;
        /// <summary>M13: mail, chat mutes and reports, timed event scores (WorldSocial.cs).</summary>
        public int socialRev;
        public List<MailItem> mail = new List<MailItem>();
        public List<ChatMute> mutes = new List<ChatMute>();
        public List<ChatReport> chatReports = new List<ChatReport>();
        public List<EventScore> eventScores = new List<EventScore>();
        public List<string> settledEvents = new List<string>();

        public void Normalise()
        {
            WorldDesk.NormaliseWar(this);
            WorldDesk.NormaliseSocial(this);
            if (!namesUnique && castles != null && castles.Count > 0) { WorldDesk.UniqueNames(this); namesUnique = true; }
            if (kingdomChat == null) kingdomChat = new List<ChatLine>();
            if (dms == null) dms = new List<ChatLine>();
            if (castles == null) castles = new List<WorldCastle>();
            if (alliances == null) alliances = new List<Alliance>();
            if (reinforcements == null) reinforcements = new List<Reinforcement>();
            if (war == null) war = new WarScore();
            if (war.log == null) war.log = new List<WarEntry>();
            if (raids == null) raids = new List<Raid>();
            if (nodes == null) nodes = new List<ResourceNode>();
            if (gathers == null) gathers = new List<GatherMarch>();
            foreach (var g in gathers) if (g.troops == null) g.troops = new List<UnitCount>();
            foreach (var r in raids) if (r.troops == null) r.troops = new List<UnitCount>();
            foreach (var c in castles)
            {
                if (c.defense == null) c.defense = new List<UnitCount>();
                if (c.full == null) c.full = new List<UnitCount>();
                // worlds saved before regrowth existed: the garrison they have now is what they grow back to
                if (c.bot && c.full.Count == 0 && c.defense.Count > 0) foreach (var d in c.defense) c.full.Add(new UnitCount { unitId = d.unitId, tier = d.tier, count = d.count });
            }
            foreach (var a in alliances)
            {
                if (a.members == null) a.members = new List<string>();
                if (a.chat == null) a.chat = new List<ChatLine>();
                if (a.help == null) a.help = new List<HelpRequest>();
                foreach (var h in a.help) if (h.helpers == null) h.helpers = new List<string>();
            }
        }

        public WorldCastle Castle(string id)
        {
            foreach (var c in castles) if (c.id == id) return c;
            return null;
        }

        public Alliance AllianceById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var a in alliances) if (a.id == id) return a;
            return null;
        }

        public string NextId(string prefix) => prefix + "-" + (++seq).ToString("0000");
    }

    // ---------------- requests, effects and views ----------------

    [Serializable]
    public sealed class WorldRequest
    {
        public string action = "";
        public string name = "";
        public string tag = "";
        public string allianceId = "";
        public string text = "";
        public string kind = "";
        public string requestId = "";
        public string targetId = "";
        public string reinforcementId = "";
        public List<UnitCount> troops = new List<UnitCount>();
        /// <summary>M10c: a target tile (teleport); -1 when unused.</summary>
        public int x = -1;
        public int y = -1;
        /// <summary>M12: a rally's muster time in seconds (60, 300 or 600).</summary>
        public int seconds;
    }

    /// <summary>The acting lord as the host sees it: who, how strong, what is at home and which timers run.</summary>
    public sealed class WorldActor
    {
        public string Id = "";
        public string Name = "";
        public int KeepLevel = 1;
        public int Power;
        public List<UnitCount> Home = new List<UnitCount>();
        /// <summary>fromIds of the allied soldiers the host still houses (Progress.garrison).</summary>
        public List<string> GarrisonFrom = new List<string>();
        public bool Building;
        public string BuildingLabel = "";
        public bool Researching;
        public string ResearchLabel = "";
        public CommanderEffect Commander;
        public BattleModifiers Mods;
        public int HospitalLevel;
        /// <summary>M12: scouting needs a Watchtower; its level sets how exact the report is.</summary>
        public int WatchtowerLevel;
    }

    public sealed class GarrisonChange
    {
        public string TargetId = "";
        public string FromId = "";
        public string FromName = "";
        public bool Remove;
        public List<UnitCount> Troops = new List<UnitCount>();
    }

    public sealed class DefenderLoss
    {
        public string TargetId = "";
        public List<UnitCount> Lost = new List<UnitCount>();
    }

    /// <summary>What a world action did outside the WorldData: the actor's soldiers and purse, timers, other lords' garrisons.</summary>
    public sealed class WorldEffects
    {
        public List<UnitCount> TroopsOut = new List<UnitCount>();
        public List<UnitCount> TroopsBack = new List<UnitCount>();
        public ResourceBag Spent = new ResourceBag();
        public ResourceBag Granted = new ResourceBag();
        public int BuildSecondsSaved;
        public int ResearchSecondsSaved;
        public List<GarrisonChange> Garrison = new List<GarrisonChange>();
        public List<DefenderLoss> DefenderLosses = new List<DefenderLoss>();
        public BattleReport Battle;
        public string BattleTitle = "";
        /// <summary>Every battle fought in this step (several raids can land in one visit); Battle is the last.</summary>
        public List<WorldBattle> Battles = new List<WorldBattle>();
        public bool EnemyChanged;
        /// <summary>Gather columns that came home in this step, each paid once (the server ledgers each by its id).</summary>
        public List<GatherReturn> Gathered = new List<GatherReturn>();

        public void Merge(WorldEffects o)
        {
            if (o == null) return;
            TroopsOut.AddRange(o.TroopsOut);
            TroopsBack.AddRange(o.TroopsBack);
            Spent = Spent.Add(o.Spent);
            Granted = Granted.Add(o.Granted);
            BuildSecondsSaved += o.BuildSecondsSaved;
            ResearchSecondsSaved += o.ResearchSecondsSaved;
            Garrison.AddRange(o.Garrison);
            DefenderLosses.AddRange(o.DefenderLosses);
            if (o.Battle != null) { Battle = o.Battle; BattleTitle = o.BattleTitle; }
            Battles.AddRange(o.Battles);
            EnemyChanged |= o.EnemyChanged;
            Gathered.AddRange(o.Gathered);
        }
    }

    public sealed class GatherReturn { public string Id = ""; public ResourceId Resource; public int Amount; public int Soldiers; }

    [Serializable]
    public sealed class CastleView
    {
        public string id; public string lord; public string name; public int x; public int y; public int keepLevel; public int power;
        public string allianceId; public string allianceTag; public bool bot; public bool you; public bool ally; public bool enemy;
        public bool shielded; public int distance; public int defenders;
        /// <summary>snow / desert / marsh / jungle (Continents).</summary>
        public string continent;
    }

    [Serializable] public sealed class MapObjectView { public string id; public string kind; public int x; public int y; public int w; public int h; }
    [Serializable] public sealed class ContinentView { public string id; public string name; public string blurb; public int keeps; public int players; public int x; public int y; public bool yours; }

    [Serializable] public sealed class AllianceSummary { public string id; public string name; public string tag; public string motto; public int members; public int power; public string leader; public bool bot; public bool open; }
    [Serializable] public sealed class MemberView { public string id; public string name; public int power; public int keepLevel; public bool leader; public bool bot; public bool you; public int sentByYou; public int room; }
    [Serializable] public sealed class HelpView { public string id; public string fromName; public string kind; public string label; public int helps; public int max; public bool mine; public bool canHelp; public int secondsEach; }
    [Serializable] public sealed class ReinforcementView { public string id; public string toId; public string toName; public string unitId; public int tier; public int count; }

    [Serializable]
    public sealed class WarView
    {
        public bool open; public string startsAt; public string endsAt; public string key; public string enemyStateId; public string enemyStateName;
        public int ourScore; public int theirScore; public string lastResult;
        public int marchSeconds;
        public List<RaidView> marching = new List<RaidView>();
        public List<WarEntry> log = new List<WarEntry>();
        public List<CastleView> targets = new List<CastleView>();
    }

    [Serializable] public sealed class RaidView { public string id; public string targetId; public string targetName; public int count; public long departsAt; public long arrivesAt; public List<UnitCount> troops = new List<UnitCount>(); }

    public sealed class WorldBattle { public BattleReport Report; public string Title = ""; }

    [Serializable]
    public sealed class WorldView
    {
        public string serverNow; public string stateId; public string stateName; public int sequence; public int castleCount; public int cap;
        public int allianceGold;
        public CastleView you = new CastleView();
        public List<CastleView> nearby = new List<CastleView>();
        public bool inAlliance;
        public AllianceSummary alliance = new AllianceSummary();
        public List<MemberView> members = new List<MemberView>();
        public List<ChatLine> chat = new List<ChatLine>();
        public List<HelpView> help = new List<HelpView>();
        public List<AllianceSummary> alliances = new List<AllianceSummary>();
        public List<ReinforcementView> sent = new List<ReinforcementView>();
        public List<UnitCount> home = new List<UnitCount>();
        public WarView war = new WarView();
        public List<NodeView> nodes = new List<NodeView>();
        public List<GatherView> gathers = new List<GatherView>();
        public int gatherSlots;
        public bool chatUnlocked;
        public int chatUnlockLevel;
        public int chatMaxLength;
        public List<ChatLine> kingdomChat = new List<ChatLine>();
        /// <summary>The acting lord's private lines (both directions), newest last.</summary>
        public List<ChatLine> privateChat = new List<ChatLine>();
        /// <summary>t75u: the state map size in tiles and its four continents (keeps and players on each).</summary>
        public int mapSize;
        /// <summary>M10c chunk streaming: the focus tile, chunk size, tile size and the chunks sent ("cx,cy").</summary>
        public int focusX; public int focusY; public int chunkTiles; public int tileMeters;
        public List<string> chunks = new List<string>();
        /// <summary>Every object in the streamed chunks with its LOGICAL tile footprint (anchor x,y; w x h tiles).</summary>
        public List<MapObjectView> objects = new List<MapObjectView>();
        public List<ContinentView> continents = new List<ContinentView>();
        /// <summary>M12: alliance structures and their territory round the streamed chunks (yours always), your
        /// alliance's rallies, your scouts and homeward columns, your scout reports (newest first).</summary>
        public List<StructureView> structures = new List<StructureView>();
        public List<TerritoryView> territories = new List<TerritoryView>();
        public List<RallyView> rallies = new List<RallyView>();
        public List<MarchView> columns = new List<MarchView>();
        public List<ScoutReport> scoutReports = new List<ScoutReport>();
        public string territoryHere = "";
        public int watchtowerLevel; public int scoutFood; public int scoutPrecision; public int rallyCap; public int towerLimit;
        /// <summary>M13: your mailbox (newest first), rankings (top rows plus your own), the running and the next timed
        /// event, the lords you muted and how long you are still silenced.</summary>
        public List<MailView> mail = new List<MailView>();
        public int mailUnread;
        public List<RankRow> rankPower = new List<RankRow>();
        public List<RankRow> rankKills = new List<RankRow>();
        public List<RankRow> rankAlliances = new List<RankRow>();
        public int youPowerRank; public int youKillsRank; public int youAllianceRank; public int kills;
        public TimedEventView events = new TimedEventView();
        public TimedEventView nextEvent = new TimedEventView();
        public List<MuteView> mutes = new List<MuteView>();
        public int silencedFor;
    }

    [Serializable]
    public sealed class WorldReply
    {
        public string error = "";
        public string message = "";
        public string battleTitle = "";
        public string battleWinner = "";
        public string battleSummary = "";
        public WorldView world;
    }
}
