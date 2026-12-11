using NUnit.Framework;
using UnityEngine;

namespace SabiNoHate.Tests
{
    public sealed class LogicTests
    {
        static WeaponState Weapon() => new(30, 150, 600f, 2f);

        [TestCase(1f / 30f)]
        [TestCase(1f / 60f)]
        [TestCase(1f / 144f)]
        public void 連射速度はfpsが違っても同じ(float dt)
        {
            var weapon = new WeaponState(1000, 0, 600f, 2f);
            int shots = 0;
            for (float t = 0f; t < 5f; t += dt)
            {
                weapon.Tick(dt);
                if (weapon.TryFire()) shots++;
            }
            Assert.That(shots, Is.InRange(49, 52)); // 毎分600発 = 5秒で50発
        }

        [Test]
        public void リロードは予備弾だけ補充する()
        {
            var weapon = new WeaponState(30, 10, 600f, 2f);
            for (int i = 0; i < 25; i++) { weapon.Tick(0.2f); Assert.IsTrue(weapon.TryFire()); }
            Assert.IsTrue(weapon.TryReload());
            Assert.IsFalse(weapon.TryFire(), "リロード中は撃てない");
            weapon.Tick(2.1f);
            Assert.AreEqual(15, weapon.Magazine);
            Assert.AreEqual(0, weapon.Reserve);
        }

        [Test]
        public void 満タンではリロードしない() => Assert.IsFalse(Weapon().TryReload());

        [Test]
        public void 反動は必ず元の照準に戻る()
        {
            var recoil = new Recoil();
            for (int i = 0; i < 30; i++) { recoil.Kick(0.75f, 0.2f); for (int f = 0; f < 6; f++) recoil.Tick(1f / 60f); }
            Assert.Greater(recoil.Offset.y, 0.3f);
            for (int f = 0; f < 120; f++) recoil.Tick(1f / 60f);
            Assert.AreEqual(Vector2.zero, recoil.Offset);
        }

        static EnemySenses Sees(float distance, float health = 1f) => new() { HasTarget = true, CanSee = true, Distance = distance, HealthRatio = health };

        static EnemyBrain Chasing(float random)
        {
            var brain = new EnemyBrain(() => random);
            brain.Tick(Sees(40f), 0.01f);
            Assert.AreEqual(EnemyState.Alert, brain.State);
            brain.Tick(Sees(40f), EnemyBrain.AlertSeconds);
            Assert.AreEqual(EnemyState.Chase, brain.State);
            return brain;
        }

        [Test]
        public void 銃声を聞くと見えていなくても気づく()
        {
            var brain = new EnemyBrain(() => 0f);
            var senses = new EnemySenses { HasTarget = true, Distance = 30f, HealthRatio = 1f };
            brain.Tick(senses, 0.1f);
            Assert.AreEqual(EnemyState.Idle, brain.State);
            senses.Heard = true;
            brain.Tick(senses, 0.1f);
            Assert.AreEqual(EnemyState.Alert, brain.State);
        }

        [Test]
        public void 突進が壁にぶつかると炉心が開き_時間がたつと閉じる()
        {
            var brain = Chasing(0f);
            brain.Tick(Sees(10f), 0.01f);
            Assert.AreEqual(EnemyState.ChargeWindup, brain.State);
            brain.Tick(Sees(10f), brain.ChargeWindupSeconds);
            Assert.AreEqual(EnemyState.Charge, brain.State);
            Assert.IsFalse(brain.CoreOpen);
            var wall = Sees(5f);
            wall.HitWall = true;
            brain.Tick(wall, 0.01f);
            Assert.AreEqual(EnemyState.Stunned, brain.State);
            Assert.IsTrue(brain.CoreOpen);
            brain.Tick(Sees(5f), EnemyBrain.StunSeconds);
            Assert.IsFalse(brain.CoreOpen);
        }

        [Test]
        public void 近いとなぎ払い_攻撃判定は1回だけ出る()
        {
            var brain = Chasing(0f);
            int strikes = 0;
            brain.Struck += _ => strikes++;
            brain.Tick(Sees(2f), 0.01f);
            Assert.AreEqual(EnemyState.Swipe, brain.State);
            for (float t = 0f; t < EnemyBrain.SwipeSeconds - 0.05f; t += 0.02f) brain.Tick(Sees(2f), 0.02f);
            Assert.AreEqual(1, strikes);
        }

        [Test]
        public void 叩きつけの後に隙ができる()
        {
            var brain = Chasing(1f);
            brain.Tick(Sees(8f), 0.01f);
            Assert.AreEqual(EnemyState.SlamWindup, brain.State);
            brain.Tick(Sees(8f), brain.SlamWindupSeconds);
            brain.Tick(Sees(8f), EnemyBrain.SlamAirSeconds);
            Assert.AreEqual(EnemyState.Recover, brain.State);
            Assert.IsTrue(brain.CoreOpen);
        }

        [Test]
        public void 体力が半分を切ると激昂する()
        {
            var brain = Chasing(0f);
            float calm = brain.ChargeWindupSeconds;
            brain.Tick(Sees(40f, 0.5f), 0.01f);
            Assert.IsTrue(brain.Enraged);
            Assert.Less(brain.ChargeWindupSeconds, calm);
        }
    }
}
