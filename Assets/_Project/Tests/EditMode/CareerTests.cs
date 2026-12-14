using NUnit.Framework;
using Taksi.Core;

namespace Taksi.Tests
{
    public class CareerTests
    {
        [Test]
        public void Xp_LevelsUp_AndGivesSkillPoints()
        {
            var c = new Career();
            int need = CareerLogic.XpToNext(1);
            int gained = CareerLogic.AddXp(c, need + 5);
            Assert.AreEqual(1, gained);
            Assert.AreEqual(2, c.level);
            Assert.AreEqual(1, c.skillPoints);
            Assert.AreEqual(5, c.xp);
            Assert.Greater(CareerLogic.XpToNext(5), CareerLogic.XpToNext(2));
        }

        [Test]
        public void BuySkill_NeedsPoints_AndCaps()
        {
            var c = new Career();
            string msg;
            Assert.IsFalse(CareerLogic.BuySkill(c, SkillId.Sohbet, out msg));
            c.skillPoints = 10;
            for (int i = 0; i < 5; i++) Assert.IsTrue(CareerLogic.BuySkill(c, SkillId.Sohbet, out msg));
            Assert.IsFalse(CareerLogic.BuySkill(c, SkillId.Sohbet, out msg));
            Assert.AreEqual(5, c.Skill(SkillId.Sohbet));
            Assert.AreEqual(5, c.skillPoints);
            Assert.AreEqual(1.4f, CareerLogic.TipMultiplier(c), 0.001f);
        }

        [Test]
        public void Fatigue_RisesWhileDriving_AndRestClears()
        {
            var c = new Career();
            CareerLogic.TickFatigue(c, 600f, true);
            Assert.Greater(c.fatigue, 10f);
            float slow;
            var d = new Career { skills = new[] { 0, 0, 0, 5, 0 } };
            CareerLogic.TickFatigue(d, 600f, true);
            slow = d.fatigue;
            Assert.Less(slow, c.fatigue);
            CareerLogic.Rest(c);
            Assert.AreEqual(0f, c.fatigue);
        }

        [Test]
        public void Missions_AreDeterministic_AndProgress()
        {
            var a = new Career();
            var b = new Career();
            Assert.IsTrue(CareerLogic.EnsureMissions(a, 3));
            CareerLogic.EnsureMissions(b, 3);
            Assert.AreEqual(3, a.missions.Count);
            for (int i = 0; i < 3; i++) Assert.AreEqual(a.missions[i].kind, b.missions[i].kind);
            Assert.IsFalse(CareerLogic.EnsureMissions(a, 3));
            // her türden yolculuk: en az bir görev ilerlemeli
            var r = new RideSummary { Meters = 4000f, Stars = 5, Type = PassengerType.Elderly, Earned = 600f, Clean = true, OnTime = true };
            int before = 0, after = 0;
            foreach (var m in a.missions) before += m.progress;
            for (int i = 0; i < 12; i++) CareerLogic.OnRide(a, r);
            foreach (var m in a.missions) after += m.progress;
            Assert.Greater(after, before);
            Assert.AreEqual(12, a.totalRides);
        }

        [Test]
        public void Fine_ReducesMoney_NotBelowZero()
        {
            var d = SaveData.CreateNew();
            d.money = 200f;
            CareerLogic.ApplyFine(d, CareerLogic.RedLightFine(1f), 10);
            Assert.AreEqual(0f, d.money);
            Assert.AreEqual(10, d.career.penaltyPoints);
        }

        [Test]
        public void Migrator_AddsCareer()
        {
            var d = SaveData.CreateNew();
            d.career = null;
            d = SaveMigrator.Migrate(d);
            Assert.IsNotNull(d.career);
            Assert.AreEqual(1, d.career.level);
            Assert.AreEqual(5, d.career.skills.Length);
        }

        [Test]
        public void Chats_HaveMatchingOptions()
        {
            foreach (var t in Chats.Topics)
            {
                Assert.AreEqual(t.Options.Length, t.Mood.Length);
                Assert.AreEqual(t.Options.Length, t.Replies.Length);
            }
            Assert.IsNotNull(Chats.Pick(-12345));
        }
    }
}
