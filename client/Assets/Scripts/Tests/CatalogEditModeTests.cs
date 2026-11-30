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
        public void TheSharedCatalogHasTwentyFiveBuildings()
        {
            Assert.AreEqual(25, BuildingCatalog.All.Count);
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
                Assert.AreEqual(3, start.tickets);
                Assert.AreEqual(15, start.research.Count);
                Assert.AreEqual("c1_oath", start.campaign.stepId);
                var summon = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"summon\",\"pulls\":1}", "s1-key-1"));
                Assert.IsTrue(string.IsNullOrEmpty(summon.error), summon.message);
                Assert.AreEqual(1, summon.newHeroes.Count);
                Assert.AreEqual(2, summon.progress.tickets);
                var replay = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"summon\",\"pulls\":1}", "s1-key-1"));
                Assert.AreEqual(2, replay.progress.tickets, "an idempotent replay must not pull twice");
                var oath = JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"claim_campaign\"}", null));
                Assert.AreEqual(3, oath.progress.tickets);
                Assert.IsFalse(string.IsNullOrEmpty(JsonUtility.FromJson<DeskReply>(realm.Handle("POST", "/api/progress", "{\"action\":\"free_gold\"}", null)).error));

                realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":14,\"y\":11}", null);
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
                Assert.AreEqual(4, claimed.progress.tickets);
            }
            finally
            {
                realm.Reset();
            }
        }

        [Test]
        public void VillageHousesStandUprightWithTexturedMaterials()
        {
            foreach (var name in new[] { "Cottage", "House", "Townhouse", "Hall", "LongHouse", "Manor" })
            {
                var model = Resources.Load<GameObject>("Art/Village/" + name);
                Assert.IsNotNull(model, name);
                var go = UnityEngine.Object.Instantiate(model);
                go.transform.rotation = Quaternion.identity; // Spawn() overwrites the root rotation, so the mesh itself must be Y-up
                var b = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Assert.Greater(b.min.y, -0.5f, name + " sits on the ground");
                Assert.Greater(b.size.y, 5f, name + " is a standing house, height " + b.size.y);
                var mats = go.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).ToList();
                Assert.IsTrue(mats.Any(m => m != null && m.name.StartsWith("MI_RoundTiles") && m.GetTexture("_BaseMap") != null), name + " has a textured tile roof");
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
                Assert.AreEqual(1, city.buildings.Length);
                Assert.AreEqual("RoyalCastle", city.buildings[0].kind);

                var placed = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":14,\"y\":11}", "k1"));
                Assert.IsTrue(string.IsNullOrEmpty(placed.error), placed.message);
                var overlap = JsonUtility.FromJson<MutationDto>(realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Farm\",\"x\":14,\"y\":11}", "k2"));
                Assert.IsFalse(string.IsNullOrEmpty(overlap.error));
                var replay = realm.Handle("POST", "/api/city/buildings", "{\"buildingId\":\"Barracks\",\"x\":14,\"y\":11}", "k1");
                Assert.AreEqual(2, JsonUtility.FromJson<MutationDto>(replay).city.buildings.Length);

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
    }
}
