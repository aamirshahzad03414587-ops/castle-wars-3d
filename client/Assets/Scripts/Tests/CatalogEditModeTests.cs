using System;
using System.Linq;
using CastleWars.Client;
using CastleWars.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace CastleWars.Client.Tests
{
    public class CatalogEditModeTests
    {
        [Test]
        public void TheSharedCatalogHasThirtyBuildings()
        {
            Assert.AreEqual(30, BuildingCatalog.All.Count);
            Assert.AreEqual(30, BuildingCatalog.MaxLevel);
        }

        [Test]
        public void ZoomBandsReachTheWorldAltitude()
        {
            Assert.AreEqual(ZoomBand.World, ZoomBands.FromDistance(ZoomBands.DefaultDistance(ZoomBand.World)));
        }

        [Test]
        public void OneHumanKingdomAndFourTroopTypes()
        {
            Assert.AreEqual(1, Civilizations.All.Length);
            Assert.AreEqual("human", Civilizations.All[0].Id);
            CollectionAssert.AreEquivalent(new[] { "archer", "swordsman", "cavalry", "spearman" }, UnitCatalog.All.Select(u => u.Id).ToArray());
            Assert.Greater(UnitMath.Counter(UnitClass.Spear, UnitClass.Cavalry), 1.3f);
            Assert.Greater(UnitMath.Counter(UnitClass.Cavalry, UnitClass.Ranged), 1.3f);
            Assert.Greater(UnitMath.Counter(UnitClass.Ranged, UnitClass.Spear), 1.3f);
        }

        [Test]
        public void OfflineRealmRunsHeroesQuestsReportsThroughTheSharedDesk()
        {
            var realm = new OfflineRealm();
            realm.Reset();
            try
            {
                realm.Handle("POST", "/api/auth/guest", "{\"deviceId\":\"t\",\"displayName\":\"Test\"}", null);
                var start = JsonUtility.FromJson<DeskReply>(realm.Handle("GET", "/api/progress", null, null)).progress;
                Assert.AreEqual(1, start.tickets, "the guaranteed first commander only");
                Assert.AreEqual(15, start.research.Count);
                Assert.AreEqual("t01_farm", start.campaign.stepId);
                Assert.AreEqual(1, start.campaign.chapterNo);
                Assert.AreEqual("T01", start.campaign.tutorial);
                var summon = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"summon\",\"pulls\":1}", "s1-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(summon.error), summon.message);
                Assert.AreEqual(1, summon.newHeroes.Count);
                Assert.AreEqual("Tareth Ruun", summon.newHeroes[0].name, "M11 T10: the first summon is the captain");
                Assert.AreEqual(0, summon.progress.tickets);
                var replay = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"summon\",\"pulls\":1}", "s1-key-1"));
                Assert.AreEqual(0, replay.progress.tickets, "an idempotent replay must not pull twice");
                Assert.IsFalse(string.IsNullOrEmpty(JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_campaign\"}", null)).error), "T01: the farm is still burned");
                RepairKeep(realm, true);
                var oath = JsonUtility.FromJson<DeskReply>(realm.Handle("GET", "/api/progress", null, null));
                Assert.AreEqual("t03_catalog", oath.progress.campaign.stepId);
                Assert.AreEqual(0, oath.progress.tickets);
                Assert.IsFalse(string.IsNullOrEmpty(JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"free_gold\"}", null)).error));

                realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":62,\"y\":59}", null);
                realm.FastForward(TimeSpan.FromHours(12));
                realm.Handle("POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":4,\"tier\":1}", null);
                realm.FastForward(TimeSpan.FromHours(1));
                var field = JsonUtility.FromJson<FieldDto>(realm.Handle("GET", "/api/field", null, null));
                Assert.IsTrue(field.hasCommander, "the summoned hero commands");
                var npc = field.npcs.First(n => n.campId == "broken-toll");
                realm.Handle("POST", "/api/field/march", "{\"npcId\":\"" + npc.id + "\",\"stacks\":[{\"unitId\":\"swordsman\",\"tier\":1,\"count\":4}]}", null);
                realm.FastForward(TimeSpan.FromHours(1));
                var after = JsonUtility.FromJson<DeskReply>(realm.Handle("GET", "/api/progress", null, null)).progress;
                Assert.AreEqual(1, after.reports.Count);
                Assert.AreEqual(1, after.unread);
                StringAssert.Contains("Broken Toll", after.reports[0].title);
                StringAssert.Contains(summon.newHeroes[0].name, after.reports[0].payload);
                Assert.AreEqual(4, after.daily.First(q => q.id == "d_train").progress);
                Assert.AreEqual(1, after.daily.First(q => q.id == "d_battle").progress);
                var claimed = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_quest\",\"questId\":\"d_battle\"}", null));
                Assert.IsTrue(string.IsNullOrEmpty(claimed.error), claimed.message);
                Assert.AreEqual(1, claimed.progress.tickets);
            }
            finally
            {
                realm.Reset();
            }
        }

        [Test]
        public void OfflineRealmRunsAlliancesReinforcementsAndTheWeekendWarWithBotLords()
        {
            var realm = new OfflineRealm();
            realm.Reset();
            var monday = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
            realm.Clock = () => monday;
            try
            {
                realm.Handle("POST", "/api/auth/guest", "{\"deviceId\":\"t\",\"displayName\":\"Test\"}", null);
                var map = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.AreEqual(1000, map.cap);
                Assert.Greater(map.castleCount, 900, "a full bot state stands around the player");
                Assert.LessOrEqual(map.castleCount, 1000);
                Assert.IsFalse(map.inAlliance);
                Assert.Greater(map.nearby.Count, 20);
                Assert.IsFalse(map.war.open, "Monday is outside the war window");
                var open = map.alliances.First(a => a.open);
                var joined = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"join_alliance\",\"allianceId\":\"" + open.id + "\"}", "join-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(joined.error), joined.message);
                Assert.IsTrue(joined.world.inAlliance);
                Assert.Greater(joined.world.members.Count, 1);
                var locked = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"text\":\"Hold the gate\"}", "chat-key-1"));
                Assert.AreEqual("chat_locked", locked.error, "chat opens at keep level 4");
                RepairKeep(realm, true);

                realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":62,\"y\":59}", null);
                var asked = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"request_help\",\"kind\":\"build\"}", "help-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(asked.error), asked.message);
                Assert.IsTrue(asked.world.help.Any(h => h.mine && h.kind == "build"));
                realm.FastForward(TimeSpan.FromHours(12));
                var trained = realm.Handle("POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":4,\"tier\":1}", null);
                Assert.IsTrue(trained.Contains("\"training\":[{"), trained);
                realm.FastForward(TimeSpan.FromHours(1));
                var home = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world.home;
                Assert.AreEqual(4, home.Sum(t => t.count), realm.Handle("GET", "/api/field", null, null));
                var ally = joined.world.members.First(m => m.bot && m.room > 0);
                var sent = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"reinforce\",\"targetId\":\"" + ally.id + "\",\"troops\":[{\"unitId\":\"swordsman\",\"tier\":1,\"count\":3}]}", "reinforce-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(sent.error), sent.message);
                Assert.AreEqual(1, sent.world.home.Sum(t => t.count));
                Assert.AreEqual(3, sent.world.sent.Sum(r => r.count));
                var back = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"recall_reinforcement\",\"targetId\":\"" + ally.id + "\"}", "recall-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(back.error), back.message);
                Assert.AreEqual(4, back.world.home.Sum(t => t.count), back.message + " | " + realm.Handle("GET", "/api/field", null, null));

                var raid = "{\"action\":\"attack\",\"targetId\":\"" + map.war.targets[0].id + "\",\"troops\":[{\"unitId\":\"swordsman\",\"tier\":1,\"count\":4}]}";
                Assert.AreEqual("war_closed", JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", raid, "raid-key-early")).error);
                var friday = new DateTimeOffset(2026, 12, 4, 19, 0, 0, TimeSpan.Zero);
                realm.Clock = () => friday;
                var march = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", raid, "raid-key-war"));
                Assert.IsTrue(string.IsNullOrEmpty(march.error), march.message);
                Assert.IsTrue(march.world.war.open);
                Assert.AreEqual(1, march.world.war.marching.Count, "the column is on the road");
                Assert.IsTrue(string.IsNullOrEmpty(march.battleTitle));
                var arrival = friday.AddSeconds(WorldDesk.RaidMarchSeconds);
                realm.Clock = () => arrival;
                var war = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null));
                StringAssert.StartsWith("War ", war.battleTitle);
                Assert.AreEqual(0, war.world.war.marching.Count);
                Assert.IsTrue(war.world.war.log.Any(l => l.ours));
                var reports = JsonUtility.FromJson<DeskReply>(realm.Handle("GET", "/api/progress", null, null)).progress.reports;
                Assert.IsTrue(reports.Any(r => r.title.StartsWith("War ")));
            }
            finally
            {
                realm.Reset();
            }
        }

        [Test]
        public void VillageHousesAreFlatLowPolyRemakes()
        {
            foreach (var name in new[] { "Cottage", "House", "Townhouse", "Hall", "LongHouse" })
            {
                Assert.IsNull(Resources.Load<GameObject>("Art/Village/" + name), name + ": the old textured house left the build (M10)");
                Assert.IsTrue(ArtLibrary.Alias.TryGetValue("Village/" + name, out var alias), name + " has a low-poly remake");
                var model = Resources.Load<GameObject>("Art/" + alias.Path);
                Assert.IsNotNull(model, alias.Path);
                var go = UnityEngine.Object.Instantiate(model);
                go.transform.rotation = Quaternion.identity;
                var b = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Assert.Greater(b.min.y, -0.5f, name + " sits on the ground");
                Assert.Greater(b.size.y, 2f, name + " is a standing house, height " + b.size.y);
                foreach (var m in go.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials))
                    Assert.IsTrue(m == null || !m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null, name + " " + m.name + " is flat (no photo texture)");
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EveryTroopTypeHasAHumanModel()
        {
            foreach (var unit in UnitCatalog.All)
            {
                var role = FieldPresenter.RoleFor(unit.Id);
                foreach (bool enemy in new[] { false, true })
                {
                    var path = CharacterRig.ModelPath(role, enemy);
                    var model = Resources.Load<GameObject>("Art/" + path);
                    Assert.IsNotNull(model, unit.Id + " -> " + path);
                    var animator = model.GetComponent<Animator>();
                    Assert.IsTrue(animator != null && animator.avatar != null && animator.avatar.isHuman, path + " must be a Humanoid avatar");
                }
            }
            Assert.IsNotNull(Resources.Load<GameObject>("Art/Animals/Horse"));
            Assert.IsNotNull(Resources.Load<GameObject>("Art/Weapons/Bow"));
            Assert.IsNotNull(Resources.Load<GameObject>("Art/Weapons/Spear"));
            Assert.IsNotNull(Resources.Load<GameObject>("Art/Weapons/Longsword"));
            var clips = Resources.LoadAll<AnimationClip>("Art/Anim/UAL1").Concat(Resources.LoadAll<AnimationClip>("Art/Anim/UAL2")).Select(c => c.name).ToList();
            foreach (var pair in ArtLibrary.HumanAliases) Assert.Contains(pair.Value, clips, pair.Key + " -> " + pair.Value);
        }

        [Test]
        public void OfflineRealmPlaysTheRealRulesEndToEnd()
        {
            var realm = new OfflineRealm();
            realm.Reset();
            try
            {
                var auth = JsonUtility.FromJson<AuthDto>(realm.Handle("POST", "/api/auth/guest", "{\"deviceId\":\"t\",\"displayName\":\"Test\"}", null));
                Assert.IsFalse(string.IsNullOrEmpty(auth.accessToken));
                var city = JsonUtility.FromJson<CityPayloadDto>(realm.Handle("GET", "/api/city", null, null));
                Assert.AreEqual(4, city.buildings.Length, "M11: the ruin, the burned farm and two roofless cottages");
                Assert.AreEqual(1, city.buildings.Count(b => b.kind == "RoyalCastle" && b.level == 0));
                Assert.AreEqual(0, city.castleLevel);
                var onRuin = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":62,\"y\":59}", "k0"));
                Assert.IsFalse(string.IsNullOrEmpty(onRuin.error), "nothing is built on a ruin");
                RepairKeep(realm, true);

                var placed = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":62,\"y\":59}", "k1"));
                Assert.IsTrue(string.IsNullOrEmpty(placed.error), placed.message);
                var overlap = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Farm\",\"x\":62,\"y\":59}", "k2"));
                Assert.IsFalse(string.IsNullOrEmpty(overlap.error));
                var replay = realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":62,\"y\":59}", "k1");
                Assert.AreEqual(5, JsonUtility.FromJson<MutationDto>(replay).city.buildings.Length);

                realm.FastForward(TimeSpan.FromHours(12));
                var field = JsonUtility.FromJson<FieldDto>(realm.Handle("POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":4,\"tier\":1}", null));
                Assert.IsTrue(string.IsNullOrEmpty(field.error), field.message);
                var removed = JsonUtility.FromJson<FieldDto>(realm.Handle("POST", "/api/field/train", "{\"unitId\":\"militia\",\"count\":6,\"tier\":1}", null));
                Assert.IsFalse(string.IsNullOrEmpty(removed.error));
                realm.FastForward(TimeSpan.FromHours(1));
                field = JsonUtility.FromJson<FieldDto>(realm.Handle("GET", "/api/field", null, null));
                Assert.AreEqual(4, field.troops[0].count);

                var npc = field.npcs.First(n => n.campId == "broken-toll");
                field = JsonUtility.FromJson<FieldDto>(realm.Handle("POST", "/api/field/march", "{\"npcId\":\"" + npc.id + "\",\"stacks\":[{\"unitId\":\"swordsman\",\"tier\":1,\"count\":4}]}", null));
                Assert.IsTrue(field.hasMarch, field.message);
                realm.FastForward(TimeSpan.FromHours(1));
                field = JsonUtility.FromJson<FieldDto>(realm.Handle("GET", "/api/field", null, null));
                Assert.IsFalse(field.hasMarch);
                Assert.IsTrue(field.hasReport);
                var report = JsonUtility.FromJson<ReportEnvelope>(field.reportJson);
                Assert.AreEqual("attacker", report.report.winner);
                Assert.IsTrue(field.npcs.First(n => n.id == npc.id).defeated);
            }
            finally
            {
                realm.Reset();
            }
        }

        [Test]
        public void OfflineRealmGathersFromAMapSiteOnAFullStateMap()
        {
            var realm = new OfflineRealm();
            realm.Reset();
            try
            {
                realm.Handle("POST", "/api/auth/guest", "{\"deviceId\":\"g\",\"displayName\":\"Gatherer\"}", null);
                var first = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.Greater(first.castleCount, 900, "the state map is full of lords");
                Assert.AreEqual(0, first.you.keepLevel, "a new lord starts at level 0");
                Assert.IsTrue(first.you.shielded, "under the beginner shield");
                Assert.Greater(first.nodes.Count, 20);
                CollectionAssert.IsSubsetOf(new[] { "food", "lumber", "stone", "ore" }, first.nodes.Select(n => n.kind).Distinct().ToArray());
                Assert.AreEqual(0, first.home.Sum(t => t.count), "no troops are handed out");

                RepairKeep(realm, true);
                var placed = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":62,\"y\":59}", "g-barracks-1"));
                Assert.IsTrue(string.IsNullOrEmpty(placed.error), placed.message);
                realm.FastForward(TimeSpan.FromHours(1));
                var trained = JsonUtility.FromJson<FieldDto>(realm.Handle("POST", "/api/field/train", "{\"unitId\":\"swordsman\",\"count\":4,\"tier\":1}", null));
                Assert.IsTrue(string.IsNullOrEmpty(trained.error), trained.message);
                Assert.AreEqual(1, trained.training.Length, "the company drills before it can march");
                realm.FastForward(TimeSpan.FromMinutes(2));

                var w = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.AreEqual(4, w.home.Sum(t => t.count));
                var site = w.nodes.First(n => n.kind == "lumber" && !n.occupied);
                var sent = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", JsonUtility.ToJson(new WorldRequest { action = "gather", targetId = site.id, troops = w.home }), "g-march-1"));
                Assert.IsTrue(string.IsNullOrEmpty(sent.error), sent.message);
                Assert.AreEqual(1, sent.world.gathers.Count);
                Assert.AreEqual(0, sent.world.home.Sum(t => t.count));
                int carry = sent.world.gathers[0].capacity;
                Assert.Greater(carry, 0);
                float lumber = JsonUtility.FromJson<CityPayloadDto>(realm.Handle("GET", "/api/city", null, null)).resources.First(r => r.id == "lumber").amount;

                realm.FastForward(TimeSpan.FromHours(3));
                var back = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.AreEqual(0, back.gathers.Count);
                Assert.AreEqual(4, back.home.Sum(t => t.count));
                Assert.AreEqual(site.amount - carry, back.nodes.First(n => n.id == site.id).amount);
                float after = JsonUtility.FromJson<CityPayloadDto>(realm.Handle("GET", "/api/city", null, null)).resources.First(r => r.id == "lumber").amount;
                Assert.GreaterOrEqual(after, lumber + carry, "the cargo is in the stores");
            }
            finally
            {
                realm.Reset();
            }
        }

        /// <summary>The real opening: repair the level-0 keep through the upgrade route, let the masons finish, optionally swear the oath.</summary>
        [Test]
        public void OfflineRealmRunsTheShopSpeedUpsAndTheThreeChats()
        {
            var realm = new OfflineRealm();
            realm.Reset();
            var now = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
            realm.Clock = () => now;
            try
            {
                realm.Handle("POST", "/api/auth/guest", "{\"deviceId\":\"t\",\"displayName\":\"Test\"}", null);
                RepairKeep(realm, true);
                var p = JsonUtility.FromJson<DeskReply>(realm.Handle("GET", "/api/progress", null, null)).progress;
                Assert.AreEqual("t03_catalog", p.campaign.stepId);
                Assert.IsTrue(p.items.Any(i => i.id == "speed_build_5m" && i.count == 1), "the harvest pays a speed-up");
                Assert.AreEqual("nothing_running", JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"use_item\",\"itemId\":\"speed_build_5m\",\"target\":\"build\",\"count\":1}", "use-key-0")).error);
                var placed = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"LumberMill\",\"x\":54,\"y\":54}", "farm-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(placed.error), placed.message);
                p = JsonUtility.FromJson<DeskReply>(realm.Handle("GET", "/api/progress", null, null)).progress;
                Assert.Greater(p.buildSecondsLeft, 0, "the mill is on the scaffold");
                var used = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"use_item\",\"itemId\":\"speed_build_5m\",\"target\":\"build\",\"count\":1}", "use-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(used.error), used.message);
                Assert.Greater(used.secondsSaved, 0);
                Assert.IsFalse(used.progress.items.Any(i => i.id == "speed_build_5m"), "the item is spent");
                var city = JsonUtility.FromJson<CityPayloadDto>(realm.Handle("GET", "/api/city", null, null));
                Assert.IsTrue(city.buildings.Any(b => b.kind == "LumberMill" && b.level == 1), "the real build timer moved and the mill finished");
                var quest = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_campaign\"}", null));
                Assert.IsTrue(string.IsNullOrEmpty(quest.error), quest.message);

                var login = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_login\"}", "login-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(login.error), login.message);
                Assert.AreEqual("claimed", JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_login\"}", "login-key-2")).error);
                int gold = login.progress.gold;
                Assert.Greater(gold, 0);
                var crate = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"buy\",\"offerId\":\"crate_food\",\"count\":1}", "buy-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(crate.error), crate.message);
                Assert.AreEqual(gold - 20, crate.progress.gold);
                Assert.AreEqual("coming_soon", JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"buy\",\"offerId\":\"pack_gold_100\",\"count\":1}", "buy-key-2")).error, "no real-money purchase path");

                realm.Lift(4, 500);
                var map = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.IsTrue(map.chatUnlocked);
                Assert.AreEqual("no_alliance", JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"kind\":\"alliance\",\"text\":\"Hello\"}", "chat-key-a")).error);
                var kingdom = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"kind\":\"kingdom\",\"text\":\"Well met, damn it\"}", "chat-key-k"));
                Assert.IsTrue(string.IsNullOrEmpty(kingdom.error), kingdom.message);
                Assert.IsTrue(kingdom.world.kingdomChat.Any(c => c.text == "Well met, d*** it"), "the profanity filter masks the word");
                Assert.AreEqual("rate_limited", JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"kind\":\"kingdom\",\"text\":\"again\"}", "chat-key-k2")).error);
                Assert.AreEqual("too_long", JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"kind\":\"kingdom\",\"text\":\"" + new string('a', 201) + "\"}", "chat-key-k3")).error);
                now = now.AddSeconds(10);
                var bot = map.nearby.First(c => c.bot);
                var dm = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"kind\":\"private\",\"targetId\":\"" + bot.id + "\",\"text\":\"Shall we trade?\"}", "chat-key-p"));
                Assert.IsTrue(string.IsNullOrEmpty(dm.error), dm.message);
                Assert.IsTrue(dm.world.privateChat.Any(c => c.toId == bot.id));
                now = now.AddMinutes(25);
                var later = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.IsTrue(later.privateChat.Any(c => c.fromId == bot.id && c.toId == later.you.id), "the bot lord answers");
                now = now.AddHours(3);
                later = JsonUtility.FromJson<WorldReply>(realm.Handle("GET", "/api/world", null, null)).world;
                Assert.Greater(later.kingdomChat.Count(c => c.fromId != later.you.id), 0, "bot lords talk in the kingdom channel");
                var joined = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"join_alliance\",\"allianceId\":\"" + map.alliances.First(a => a.open).id + "\"}", "join-key-2"));
                Assert.IsTrue(string.IsNullOrEmpty(joined.error), joined.message);
                var ally = JsonUtility.FromJson<WorldReply>(realm.Handle("POST", "/api/world", "{\"action\":\"chat\",\"kind\":\"alliance\",\"text\":\"Hold the gate\"}", "chat-key-a2"));
                Assert.IsTrue(string.IsNullOrEmpty(ally.error), ally.message);
                Assert.IsTrue(ally.world.chat.Any(c => c.text == "Hold the gate"));
            }
            finally
            {
                realm.Reset();
            }
        }

        /// <summary>M11 opening through the offline realm: repair the burned farm (5 s), claim T01, bring the harvest in
        /// (story mark) and claim T02, repair the keep, optionally swear the oath.</summary>
        private static void RepairKeep(OfflineRealm realm, bool oath)
        {
            var city = JsonUtility.FromJson<CityPayloadDto>(realm.Handle("GET", "/api/city", null, null));
            var farm = city.buildings.First(b => b.kind == "Farm");
            Assert.AreEqual(0, farm.level, "the starter farm is burned");
            Assert.AreEqual(2, city.buildings.Count(b => b.kind == "House" && b.level == 0), "two roofless cottages");
            var fix = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings/" + farm.id + "/upgrade", "{}", "fix-" + Guid.NewGuid().ToString("N")));
            Assert.IsTrue(string.IsNullOrEmpty(fix.error), fix.message);
            realm.FastForward(TimeSpan.FromSeconds(6));
            Claim(realm);
            var mark = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"story_mark\",\"stepId\":\"t02_harvest\"}", "mark-" + Guid.NewGuid().ToString("N")));
            Assert.IsTrue(string.IsNullOrEmpty(mark.error), mark.message);
            Claim(realm);
            var keep = city.buildings.First(b => b.kind == "RoyalCastle");
            Assert.AreEqual(0, keep.level, "a new lord starts on a ruin");
            var repair = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings/" + keep.id + "/upgrade", "{}", "repair-" + Guid.NewGuid().ToString("N")));
            Assert.IsTrue(string.IsNullOrEmpty(repair.error), repair.message);
            realm.FastForward(TimeSpan.FromMinutes(1));
            Assert.AreEqual(1, JsonUtility.FromJson<CityPayloadDto>(realm.Handle("GET", "/api/city", null, null)).castleLevel);
            if (!oath) return;
            Claim(realm);
        }

        private static void Claim(OfflineRealm realm)
        {
            var r = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_campaign\"}", null));
            Assert.IsTrue(string.IsNullOrEmpty(r.error), r.message);
        }
    
        [Test]
        public void FourContinentPropsAndTheStateMinimapAreRealMeshes()
        {
            var root = new GameObject("props test").transform;
            try
            {
                foreach (var kind in new[] { BiomeProps.SnowPine, BiomeProps.Cactus, BiomeProps.Palm, BiomeProps.Reeds })
                {
                    var go = BiomeProps.Spawn(kind, root, Vector3.zero, 1f, 0f);
                    Assert.IsNotNull(go, kind);
                    var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                    Assert.Greater(mesh.vertexCount, 40, kind);
                    Assert.AreEqual(mesh.subMeshCount, go.GetComponent<MeshRenderer>().sharedMaterials.Length, kind);
                    Assert.Greater(mesh.bounds.size.y, 0.8f, kind);
                }
                var tex = BiomeProps.Minimap(80, true);
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (var id in Continents.All)
                {
                    var c = Continents.Centre(Continents.Index(id));
                    var px = tex.GetPixel(c.x * 80 / WorldDesk.MapSize, c.y * 80 / WorldDesk.MapSize);
                    seen.Add(Mathf.RoundToInt(px.r * 10f) + "," + Mathf.RoundToInt(px.g * 10f) + "," + Mathf.RoundToInt(px.b * 10f));
                }
                Assert.AreEqual(4, seen.Count, "four distinct continents on the minimap");
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
}
}
