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

        // ---- 敵の判断 ----

        static EnemySenses Sees(float distance, float health = 1f) => new() { HasTarget = true, CanSee = true, Distance = distance, HealthRatio = health };

        static MoveSpec Move(MoveKind kind, float min, float max) => new() { kind = kind, windup = 0.5f, active = 0.3f, recover = 0.4f, minRange = min, maxRange = max, cooldown = 5f };

        static EnemyBrain Brain(float random, params MoveSpec[] moves)
        {
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            definition.moves = moves;
            return new EnemyBrain(definition, () => random);
        }

        static EnemyBrain Chasing(params MoveSpec[] moves)
        {
            var brain = Brain(0f, moves);
            brain.Tick(Sees(40f), 0.01f);
            Assert.AreEqual(EnemyState.Alert, brain.State);
            brain.Tick(Sees(40f), EnemyBrain.AlertSeconds);
            Assert.AreEqual(EnemyState.Chase, brain.State);
            return brain;
        }

        static void Until(EnemyBrain brain, EnemyState state, EnemySenses senses)
        {
            for (int i = 0; i < 500 && brain.State != state; i++) brain.Tick(senses, 0.02f);
            Assert.AreEqual(state, brain.State);
        }

        [Test]
        public void 銃声を聞くと見えていなくても気づく()
        {
            var brain = Brain(0f);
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
            var brain = Chasing(Move(MoveKind.Charge, 6f, 30f));
            Until(brain, EnemyState.Active, Sees(10f));
            Assert.IsFalse(brain.CoreOpen);
            var wall = Sees(5f);
            wall.HitWall = true;
            brain.Tick(wall, 0.01f);
            Assert.AreEqual(EnemyState.Stunned, brain.State);
            Assert.IsTrue(brain.CoreOpen);
            brain.Tick(Sees(5f), brain.StunSeconds);
            Assert.IsFalse(brain.CoreOpen);
        }

        [Test]
        public void 背後の攻撃は_背後に回られたときだけ使う()
        {
            var kick = Move(MoveKind.BackKick, 0f, 5f);
            kick.behind = true;
            var brain = Chasing(kick);
            for (int i = 0; i < 50; i++) brain.Tick(Sees(3f), 0.02f);
            Assert.AreEqual(EnemyState.Chase, brain.State);
            var behind = Sees(3f);
            behind.Behind = true;
            brain.Tick(behind, 0.02f);
            Assert.AreEqual(EnemyState.Windup, brain.State);
        }

        [Test]
        public void 連続攻撃は上限の回数で止まる()
        {
            var swipe = Move(MoveKind.Swipe, 0f, 5f);
            swipe.followUp = MoveKind.Swipe;
            swipe.followChance = 1f;
            var brain = Chasing(swipe);
            int hits = 0;
            brain.Finished += _ => hits++;
            Until(brain, EnemyState.Recover, Sees(2f));
            Assert.AreEqual(2, hits);
        }

        [Test]
        public void 体力が減ると段階が進み_決まった技を必ず使う()
        {
            var nova = Move(MoveKind.Nova, 0f, 60f);
            nova.weight = 0f;
            nova.onPhase = 1;
            var brain = Chasing(nova);
            for (int i = 0; i < 50; i++) brain.Tick(Sees(10f), 0.02f);
            Assert.AreEqual(EnemyState.Chase, brain.State, "体力が多い間は使わない");
            brain.Tick(Sees(10f, 0.5f), 0.02f);
            Assert.AreEqual(1, brain.Phase);
            Assert.AreEqual(MoveKind.Nova, brain.Move.kind);
        }

        // ---- 戦利品と成長 ----

        static System.Func<float> Dice(int seed) { var r = new System.Random(seed); return () => (float)r.NextDouble(); }

        static WeaponDefinition Gun() => ScriptableObject.CreateInstance<WeaponDefinition>();

        [Test]
        public void 守護者を倒すほど良い武器が出やすい()
        {
            float Average(float luck)
            {
                var dice = Dice(5);
                float sum = 0f;
                for (int i = 0; i < 4000; i++) sum += (int)LootRoller.RollRarity(luck, Rarity.Common, dice);
                return sum / 4000f;
            }
            Assert.Greater(Average(1.2f), Average(0f) + 0.3f);
        }

        [Test]
        public void 希少度の数だけ_重ならない特殊効果が付く()
        {
            var dice = Dice(9);
            var guns = new[] { Gun() };
            for (int i = 0; i < 300; i++)
            {
                var item = LootRoller.RollWeapon(guns, 0.5f, Rarity.Fine, dice);
                Assert.GreaterOrEqual(item.Rarity, Rarity.Fine);
                Assert.AreEqual((int)item.Rarity, item.Affixes.Length);
                CollectionAssert.AllItemsAreUnique(System.Array.ConvertAll(item.Affixes, a => a.Stat));
            }
        }

        [Test]
        public void 控えの武器の特殊効果も効き_手放すと消える()
        {
            var kit = new Loadout(new WeaponItem(Gun(), Rarity.Fine, Element.None, new Modifier(Stat.MaxHealth, 20f)));
            Assert.AreEqual(120f, kit.MaxHealth);
            Assert.IsNull(kit.Equip(new WeaponItem(Gun(), Rarity.Fine, Element.Fire, new Modifier(Stat.Magazine, 0.5f))), "空きがあれば何も落とさない");
            Assert.AreEqual(120f, kit.MaxHealth);
            Assert.AreEqual(45, kit.Weapon.Ammo.MagazineSize);
            kit.Select(0);
            Assert.IsNotNull(kit.Equip(new WeaponItem(Gun(), Rarity.Common, Element.None)));
            Assert.AreEqual(100f, kit.MaxHealth);
        }

        [Test]
        public void 錆片でレベルが上がり_倒れると半分落とす()
        {
            var kit = new Loadout(new WeaponItem(Gun(), Rarity.Common, Element.None));
            Assert.IsFalse(kit.LevelUp());
            kit.AddScrap(kit.LevelCost + 100);
            Assert.IsTrue(kit.LevelUp());
            Assert.AreEqual(2, kit.Level);
            Assert.AreEqual(50, kit.Fall());
            Assert.AreEqual(1, kit.Level);
            Assert.AreEqual(50, kit.Scrap);
        }

        [Test]
        public void 弾が全部なくなると_時間をおいて1弾倉だけ戻る()
        {
            var kit = new Loadout(new WeaponItem(Gun(), Rarity.Common, Element.None));
            Assert.IsFalse(kit.Scavenge(100f), "弾がある間は戻らない");
            var ammo = kit.Weapon.Ammo;
            for (int i = 0; i < 100000 && ammo.Magazine + ammo.Reserve > 0; i++) { if (!ammo.TryFire()) ammo.TryReload(); ammo.Tick(0.1f); }
            Assert.AreEqual(0, ammo.Magazine + ammo.Reserve);
            Assert.IsFalse(kit.Scavenge(Loadout.ScavengeSeconds - 1f));
            Assert.IsTrue(kit.Scavenge(1.1f));
            Assert.AreEqual(ammo.MagazineSize, ammo.Reserve);
            Assert.IsFalse(kit.Scavenge(100f));
        }

        [Test]
        public void 強化の候補は3つとも違い_選ぶと効く()
        {
            var kit = new Loadout(new WeaponItem(Gun(), Rarity.Common, Element.None));
            kit.AddOffer(Power.Offer(kit.Powers, Dice(3)));
            var offer = kit.Offer;
            CollectionAssert.AllItemsAreUnique(offer);
            Assert.IsTrue(kit.Choose(1));
            Assert.IsNull(kit.Offer);
            var gained = offer[1].Modifiers[0];
            Assert.AreEqual(gained.Amount, kit.Stats[gained.Stat], 0.001f);
        }

        [Test]
        public void 嵐は中央へ縮み_鐘を鳴らすとすぐに閉じる()
        {
            var plan = new StormPlan(new Vector2(20f, 0f));
            Assert.AreEqual(StormPlan.StartRadius, plan.At(0f).radius);
            Assert.AreEqual(StormPlan.MiddleRadius, plan.At(StormPlan.FirstEnd + 1f).radius, 0.01f);
            Assert.AreEqual(StormPlan.FinalRadius, plan.At(StormPlan.SecondEnd + 1f).radius, 0.01f);
            plan.Hurry(60f);
            Assert.AreEqual(StormPlan.StartRadius, plan.At(60f).radius, 0.01f);
            Assert.AreEqual(StormPlan.FinalRadius, plan.At(75f).radius, 0.01f);
        }

        // ---- 難易度 ----

        [Test]
        public void 難易度は段階で選べ_1つ変えるとカスタムになる()
        {
            var normal = Difficulty.Parse("");
            Assert.AreEqual("ふつう", normal.Name);
            Assert.AreEqual("むずかしい", normal.Step(1).Name);
            Assert.AreEqual("やさしい", normal.Step(-1).Step(-1).Name);
            var custom = new Difficulty(110, 100, 100, 100);
            Assert.AreEqual(Difficulty.CustomName, custom.Name);
            Assert.AreEqual("ふつう", custom.Step(1).Name);
            Assert.AreEqual(custom.ToString(), Difficulty.Parse(custom.ToString()).ToString());
            Assert.AreEqual("ふつう", Difficulty.Parse("1,x,3,4").Name, "壊れた保存は、ふつうとして読む");
            Assert.AreEqual(30, new Difficulty(-50, 0, 0, 0).Health);
        }

        [Test]
        public void 激しさを変えても_隠れる時間が要る大技は縮まない()
        {
            float Windup(int onPhase, float pace)
            {
                var move = Move(MoveKind.Nova, 0f, 60f);
                move.onPhase = onPhase;
                var brain = Brain(0f, move);
                brain.Pace = pace;
                Until(brain, EnemyState.Windup, Sees(10f));
                return brain.WindupSeconds;
            }
            Assert.AreEqual(0.5f, Windup(0, 1.5f), 0.001f);
            Assert.AreEqual(1f, Windup(0, 0.5f), 0.001f);
            Assert.AreEqual(0.5f / 1.2f, Windup(-1, 1.5f), 0.001f);
        }
    }
}
