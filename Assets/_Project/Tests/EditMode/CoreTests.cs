using System.Collections.Generic;
using NUnit.Framework;
using Taksi.Core;

namespace Taksi.Tests
{
    // Unity'ye bağımlı değil: hem Unity Test Runner'da hem ci/CoreTests (dotnet test) içinde koşar.

    public class CityLayoutTests
    {
        [Test]
        public void EveryCity_HasGarageRepairGasAndPlaces()
        {
            foreach (var def in GameData.Cities)
            {
                var c = CityLayout.Generate(def);
                Assert.IsNotNull(c.GarageLot, def.Name + " garaj yok");
                Assert.IsNotNull(c.RepairLot, def.Name + " tamirhane yok");
                Assert.IsNotNull(c.GasLot, def.Name + " benzinlik yok");
                Assert.Greater(c.Places.Count, 30, def.Name + " yer sayısı az");
                Assert.Greater(c.Lots.Count, 30, def.Name + " parsel az");
            }
        }

        [Test]
        public void Generation_IsDeterministic()
        {
            var a = CityLayout.Generate(GameData.Cities[0]);
            var b = CityLayout.Generate(GameData.Cities[0]);
            Assert.AreEqual(a.Lots.Count, b.Lots.Count);
            for (int i = 0; i < a.Lots.Count; i++)
            {
                Assert.AreEqual(a.Lots[i].Kind, b.Lots[i].Kind);
                Assert.AreEqual(a.Lots[i].Center.x, b.Lots[i].Center.x, 1e-4f);
            }
        }

        [Test]
        public void AllNodes_AreReachable()
        {
            foreach (var def in GameData.Cities)
            {
                var g = CityLayout.Generate(def).Graph;
                for (int i = 1; i < g.Nodes.Count; i++)
                    Assert.Greater(g.FindPath(0, i).Count, 0, def.Name + " düğüm " + i + " ulaşılamıyor");
            }
        }

        [Test]
        public void Lots_DoNotOverlapRoads()
        {
            foreach (var def in GameData.Cities)
            {
                var c = CityLayout.Generate(def);
                foreach (var lot in c.Lots)
                {
                    if (lot.Kind == LotKind.Park || lot.Kind == LotKind.Mosque || lot.Kind == LotKind.ClockTower) continue;
                    // ön cephe noktası yolda olmamalı
                    Assert.IsFalse(c.OnRoad(lot.Center), def.Name + " parsel yola taşıyor: " + lot.Kind + " " + lot.Center);
                }
            }
        }

        [Test]
        public void Curbs_AreNextToRoad()
        {
            var c = CityLayout.Generate(GameData.Cities[1]);
            foreach (var p in c.Places)
            {
                var onRoadSide = p.Curb + (p.Curb - p.Door).Normalized * 1.5f;
                Assert.IsTrue(c.OnRoad(onRoadSide) || c.BlockAt(onRoadSide) == null, p.Name + " bordürü yol kenarında değil");
            }
        }
    }

    public class RoadGraphTests
    {
        [Test]
        public void Route_ConnectsStartAndEnd()
        {
            var c = CityLayout.Generate(GameData.Cities[0]);
            var g = c.Graph;
            var a = c.Places[0].Curb;
            var b = c.Places[c.Places.Count - 1].Curb;
            float len;
            var r = g.Route(a, b, out len);
            Assert.GreaterOrEqual(r.Count, 2);
            Assert.AreEqual(a.x, r[0].x, 1e-3f);
            Assert.AreEqual(b.y, r[r.Count - 1].y, 1e-3f);
            Assert.GreaterOrEqual(len, V2.Distance(a, b) - 0.01f, "rota kuş uçuşundan kısa olamaz");
        }

        [Test]
        public void LaneSegment_IsOnRightSide()
        {
            var c = CityLayout.Generate(GameData.Cities[0]);
            var g = c.Graph;
            var e = g.Edges[0];
            V2 s, t;
            g.LaneSegment(e, e.A, 0, out s, out t);
            V2 dir = (g.Nodes[e.B].Pos - g.Nodes[e.A].Pos).Normalized;
            V2 off = s - g.Nodes[e.A].Pos;
            Assert.Greater(V2.Dot(off, dir.Right), 0.5f, "sağdan trafik: şerit yönün sağında olmalı");
        }
    }

    public class EconomyTests
    {
        [Test]
        public void Money_FormatsTurkishStyle()
        {
            Assert.AreEqual("1.234 TL", Economy.Money(1234f));
            Assert.AreEqual("0 TL", Economy.Money(0f));
            Assert.AreEqual("12.345,50 TL", Economy.Money2(12345.5f));
            Assert.AreEqual("1.000.000 TL", Economy.Money(1000000f));
        }

        [Test]
        public void Meter_GrowsWithDistanceAndCity()
        {
            float a = Economy.Meter(1000f, 0f, 1f);
            float b = Economy.Meter(2000f, 0f, 1f);
            float c = Economy.Meter(1000f, 0f, 2f);
            Assert.Greater(b, a);
            Assert.AreEqual(a * 2f, c, 1e-3f);
        }

        [Test]
        public void Tip_IsZeroForAngryPassenger_AndCapped()
        {
            Assert.AreEqual(0f, Economy.TipRate(30f, 1f, PassengerType.Normal), 1e-5f);
            Assert.LessOrEqual(Economy.TipRate(100f, 1f, PassengerType.Tourist), 0.35f);
            Assert.Greater(Economy.TipRate(100f, 0.5f, PassengerType.Normal), Economy.TipRate(100f, 0f, PassengerType.Normal));
        }

        [Test]
        public void Ride_CrashLowersMood_AndAbortPaysHalf()
        {
            var r = new RideState { Type = PassengerType.Normal, CityMultiplier = 1f };
            r.Tick(60f, 10f, 13.9f, 0f, false);
            r.Crash(6f);
            Assert.Less(r.Mood, 100f);
            var ok = RideMath.Finish(r, 0f, false);
            var ab = RideMath.Finish(r, 0f, true);
            Assert.AreEqual(System.Math.Round(ok.Fare * 0.5f), ab.Fare, 1f);
            Assert.AreEqual(0f, ab.Tip);
        }

        [Test]
        public void Stars_Map()
        {
            Assert.AreEqual(5, Economy.Stars(95f));
            Assert.AreEqual(1, Economy.Stars(5f));
        }
    }

    public class ShopTests
    {
        [Test]
        public void BuyCar_NeedsMoney_ThenSelects()
        {
            var d = SaveData.CreateNew();
            d.money = 100f;
            string msg;
            Assert.IsFalse(Shop.BuyCar(d, "marti", out msg));
            d.money = 50000f;
            Assert.IsTrue(Shop.BuyCar(d, "marti", out msg));
            Assert.AreEqual("marti", d.currentCar);
            Assert.AreEqual(50000f - GameData.Car("marti").Price, d.money, 0.01f);
        }

        [Test]
        public void Upgrade_StopsAtMax()
        {
            var d = SaveData.CreateNew();
            d.money = 1e9f;
            string msg;
            var def = GameData.Upgrade(UpgradeId.FuelTank);
            for (int i = 0; i < def.MaxLevel; i++) Assert.IsTrue(Shop.BuyUpgrade(d, UpgradeId.FuelTank, out msg));
            Assert.IsFalse(Shop.BuyUpgrade(d, UpgradeId.FuelTank, out msg));
            Assert.AreEqual(def.MaxLevel, d.Current.Level(UpgradeId.FuelTank));
        }

        [Test]
        public void Refuel_FillsToCapacity_AndCharges()
        {
            var d = SaveData.CreateNew();
            d.Current.fuel = 10f;
            d.money = 10000f;
            float cost;
            string msg;
            Assert.IsTrue(Shop.Refuel(d, 999f, out cost, out msg));
            Assert.AreEqual(Shop.TankCapacity(d), d.Current.fuel, 0.01f);
            Assert.Greater(cost, 0f);
        }

        [Test]
        public void Repair_ClearsDamage()
        {
            var d = SaveData.CreateNew();
            d.Current.damage = 0.5f;
            d.money = 100000f;
            float cost;
            string msg;
            Assert.IsTrue(Shop.Repair(d, out cost, out msg));
            Assert.AreEqual(0f, d.Current.damage);
        }

        [Test]
        public void UnlockCity_AddsCity()
        {
            var d = SaveData.CreateNew();
            d.money = 1e7f;
            string msg;
            Assert.IsTrue(Shop.UnlockCity(d, "ankara", out msg));
            Assert.Contains("ankara", d.unlockedCities);
        }

        [Test]
        public void Migrator_RepairsBrokenSave()
        {
            var d = new SaveData { ownedCars = null, unlockedCities = new List<string>(), currentCar = "yok", money = float.NaN };
            d = SaveMigrator.Migrate(d);
            Assert.Contains("serce", d.ownedCars);
            Assert.Contains("trabzon", d.unlockedCities);
            Assert.AreEqual("serce", d.currentCar);
            Assert.IsFalse(float.IsNaN(d.money));
        }
    }
}
