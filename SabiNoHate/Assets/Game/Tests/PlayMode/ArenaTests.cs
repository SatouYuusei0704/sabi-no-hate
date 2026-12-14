using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SabiNoHate.Tests
{
    /// <summary>実際のシーンを動かして確かめるテスト。操作は ScriptedInput から送る。</summary>
    public sealed class ArenaTests
    {
        public sealed class ScriptedInput : ICommandSource
        {
            public PlayerCommand Command;
            public PlayerCommand Read()
            {
                var now = Command;
                Command.Jump = Command.Reload = Command.Heal = Command.Dodge = false;
                Command.Number = 0;
                return now;
            }
        }

        GameFlow flow;
        PlayerCharacter player;
        Expedition run;
        ScriptedInput input;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Difficulty.Current = Difficulty.Presets[1].values; // 手元の設定に左右されないようにする
            GameFlow.AutoStart = true;
            Time.captureDeltaTime = 1f / 60f;
            Random.InitState(1);
            yield return LoadMap("Arena");
        }

        IEnumerator LoadMap(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene);
            flow = Object.FindFirstObjectByType<GameFlow>();
            player = flow.Player;
            run = flow.Expedition;
            player.Commands = input = new ScriptedInput();
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            Difficulty.Current = null;
            GameFlow.AutoStart = false;
            Time.captureDeltaTime = 0f;
        }

        static IEnumerator Seconds(float seconds)
        {
            for (float t = 0f; t < seconds; t += 1f / 60f) yield return null;
        }

        /// <summary>SABI_SHOTS に書き出し先を指定したときだけ、確認用の画像を保存する。</summary>
        void Shot(string name, Camera from = null)
        {
            string folder = System.Environment.GetEnvironmentVariable("SABI_SHOTS");
            if (string.IsNullOrEmpty(folder)) return;
            var camera = from != null ? from : player.View;
            var target = new RenderTexture(1280, 720, 24);
            // 体力や弾数の表示も写るように、その間だけカメラの前に置く
            var canvas = from == null ? Object.FindFirstObjectByType<Canvas>() : null;
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 0.05f;
            }
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
        }

        Camera Outside(Vector3 from, Vector3 at)
        {
            var camera = Object.Instantiate(player.View, from, Quaternion.LookRotation(at - from));
            camera.fieldOfView = 50f;
            foreach (Transform child in camera.transform) Object.Destroy(child.gameObject);
            camera.transform.GetChild(0).gameObject.SetActive(false);
            Object.Destroy(camera.GetComponent<AudioListener>());
            return camera;
        }

        void LookAt(Vector3 point)
        {
            Vector3 euler = Quaternion.LookRotation(point - player.Eye).eulerAngles;
            input.Command.Yaw = euler.y;
            input.Command.Pitch = Mathf.DeltaAngle(0f, euler.x);
        }

        /// <summary>守護者を消し、中央の闘技場に指定した敵だけを出す。</summary>
        Enemy Duel(Enemy prefab, Element element)
        {
            foreach (var e in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None)) if (e.Alive) e.Vanish(); else Object.Destroy(e.gameObject);
            player.Respawn(new Vector3(0f, 0.05f, -15f));
            player.Loadout.AddAmmo(Mathf.Max(0f, (player.Weapon.reserve - player.Ammo.Reserve) / (float)player.Weapon.magazine));
            var enemy = Object.Instantiate(prefab, new Vector3(0f, 0f, 9f), Quaternion.Euler(0f, 180f, 0f));
            enemy.Setup(element, 0);
            return enemy;
        }

        [UnityTest]
        public IEnumerator 歩くと前に進み_壁は抜けない()
        {
            player.Respawn(new Vector3(-40f, 0.05f, -76f));
            yield return Seconds(0.2f);
            Vector3 start = player.transform.position;
            input.Command.Move = new Vector2(1f, 0f);
            yield return Seconds(1f);
            Assert.That((player.transform.position - start).x, Is.InRange(4.2f, 5f));
            input.Command.Move = new Vector2(0f, 1f);
            input.Command.Yaw = 180f;
            input.Command.Sprint = true;
            yield return Seconds(4f);
            Assert.That(player.transform.position.z, Is.InRange(-87f, -78f));
            Assert.That(player.transform.position.y, Is.InRange(-0.1f, 0.2f));
        }

        [UnityTest]
        public IEnumerator 視点は入力した分だけ動き_すぐ止まる_回避しても変わらない()
        {
            input.Command.Yaw = 200f;
            input.Command.Pitch = -20f;
            yield return null;
            yield return null;
            Assert.That(Mathf.DeltaAngle(player.View.transform.eulerAngles.y, 200f), Is.EqualTo(0f).Within(0.05f));
            Assert.That(Mathf.DeltaAngle(player.View.transform.eulerAngles.x, -20f), Is.EqualTo(0f).Within(0.05f));
            Vector3 before = player.transform.position;
            input.Command.Dodge = true;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
                Assert.That(Mathf.DeltaAngle(player.View.transform.eulerAngles.y, 200f), Is.EqualTo(0f).Within(0.05f));
            }
            Assert.That((player.transform.position - before).magnitude, Is.InRange(2.5f, 6f));
        }

        [UnityTest]
        public IEnumerator 回避中は攻撃が当たらない()
        {
            input.Command.Dodge = true;
            yield return null;
            yield return null;
            Assert.IsFalse(player.TakeHit(50f, Vector3.forward, Element.Fire));
            Assert.AreEqual(player.MaxHealth, player.Health);
            yield return Seconds(1f);
            Assert.IsTrue(player.TakeHit(50f, Vector3.forward, Element.Frost));
            Assert.IsTrue(player.Chilled);
        }

        [UnityTest]
        public IEnumerator 開始前は敵が動かない()
        {
            GameFlow.AutoStart = false;
            yield return SceneManager.LoadSceneAsync("Arena");
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(GamePhase.Ready, Object.FindFirstObjectByType<GameFlow>().Phase);
            Assert.AreEqual(0f, Expedition.Current.Time);
            Assert.AreEqual(4, Enemy.All.Count);
            foreach (var e in Enemy.All) Assert.AreEqual(EnemyState.Idle, e.Brain.State);
            player = Object.FindFirstObjectByType<PlayerCharacter>();
            Shot("00_title");
        }

        [UnityTest]
        public IEnumerator 箱を開けて拾い_持ち替えられる()
        {
            foreach (var e in new System.Collections.Generic.List<Enemy>(Enemy.All)) e.Vanish();
            Chest chest = null;
            foreach (var c in run.Chests) if (c.gameObject.activeSelf) { chest = c; break; }
            player.Respawn(chest.transform.position + chest.transform.forward * 1.8f);
            yield return null;
            LookAt(chest.Center);
            yield return Seconds(0.2f);
            Assert.AreEqual(chest, player.Focus);
            input.Command.Interact = true;
            yield return Seconds(0.6f);
            input.Command.Interact = false;
            Assert.IsTrue(chest.Opened);
            yield return Seconds(1.2f);
            Assert.Greater(player.Loadout.Scrap, 0);
            var pickup = Object.FindFirstObjectByType<WeaponPickup>();
            LookAt(pickup.Center);
            yield return Seconds(0.2f);
            Assert.AreEqual(pickup, player.Focus);
            Shot("10_pickup");
            var item = pickup.Item;
            input.Command.Interact = true;
            yield return Seconds(0.2f);
            input.Command.Interact = false;
            Assert.AreEqual(item, player.Held);
            input.Command.Number = 1;
            yield return Seconds(0.1f);
            Assert.AreNotEqual(item, player.Held);
        }

        [UnityTest]
        public IEnumerator 守護者を倒すと_箱が開き強化を選べる()
        {
            var guardian = run.Guardians[0];
            guardian.ApplyDamage(new DamageInfo(1e6f, guardian.transform.position, Vector3.forward));
            Assert.AreEqual(1, run.Slain);
            int unlocked = 0;
            foreach (var c in run.SiteChests) if (!c.Locked) unlocked++;
            Assert.AreEqual(1, unlocked);
            Assert.IsNotNull(player.Loadout.Offer);
            yield return Seconds(0.3f);
            Shot("11_offer");
            input.Command.Number = 2;
            yield return Seconds(0.1f);
            Assert.AreEqual(1, player.Loadout.Powers.Count);
        }

        [UnityTest]
        public IEnumerator 探索中に倒れても_補給所から再開できる()
        {
            player.Loadout.AddScrap(100);
            player.TakeHit(9999f, Vector3.forward, Element.None);
            Assert.IsFalse(player.Alive);
            yield return Seconds(4f);
            Assert.IsTrue(player.Alive);
            Assert.AreEqual(50, player.Loadout.Scrap);
            Assert.IsNotNull(ScrapPickup.Lost);
            Assert.AreEqual(GamePhase.Playing, flow.Phase);
        }

        [UnityTest]
        public IEnumerator 主を呼ぶと嵐が閉じ_主に倒されると負ける()
        {
            player.Respawn(new Vector3(0f, 0.05f, -8f));
            run.BeginKing();
            Assert.AreEqual(0, run.Guardians.Count);
            yield return Seconds(14f);
            Assert.AreEqual(StormPlan.FinalRadius, run.Safe.radius, 0.1f);
            for (float t = 0f; t < 60f && player.Alive; t += 1f / 60f) yield return null;
            Assert.IsFalse(player.Alive, "棒立ちなら負けるはず");
            yield return null;
            Assert.AreEqual(GamePhase.Lost, flow.Phase);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator 時間がたつと_補給物資が落ち_嵐が閉じて主が現れる()
        {
            Time.captureDeltaTime = 0.05f;
            player.Respawn(new Vector3(0f, 0.05f, -8f));
            bool supplied = false, shot = false;
            for (int i = 0; i < 8600 && !run.KingStage; i++)
            {
                supplied |= run.Supply != null;
                if (!shot && run.Time > StormPlan.FirstEnd + 5f)
                {
                    shot = true;
                    LookAt(new Vector3(run.Safe.center.x * -3f, 3f, run.Safe.center.y * -3f));
                    yield return null;
                    Shot("12_storm");
                }
                yield return null;
            }
            Assert.IsTrue(supplied);
            Assert.IsTrue(run.KingStage);
            Assert.That(run.Time, Is.InRange(StormPlan.SecondEnd, StormPlan.SecondEnd + 1f));
            Assert.AreEqual(1, Enemy.All.Count, "残った守護者は消え、主だけになる");
            Assert.Less(new Vector2(run.King.transform.position.x, run.King.transform.position.z).magnitude, StormPlan.FinalRadius);
        }

        [UnityTest]
        public IEnumerator 影縫いは追い込まれると分身し_分身は1発で消える()
        {
            var enemy = Duel(Catalog.Current.Guardians[2], Element.Frost);
            enemy.ApplyDamage(new DamageInfo(enemy.Health * 0.55f, enemy.transform.position, Vector3.forward));
            for (int i = 0; i < 300 && Enemy.All.Count < 3; i++) yield return null;
            var decoys = Enemy.All.FindAll(e => e.IsDecoy);
            Assert.AreEqual(2, decoys.Count);
            LookAt(enemy.transform.position + Vector3.up);
            yield return Seconds(0.15f);
            Shot("33_decoys");
            foreach (var decoy in decoys) decoy.ApplyDamage(new DamageInfo(1f, decoy.transform.position, Vector3.forward));
            yield return null;
            Assert.AreEqual(1, Enemy.All.Count);
            Assert.IsTrue(enemy.Alive);
        }

        [UnityTest]
        public IEnumerator 開始画面の矢印キーで難易度を変えられ_次の回にも残る()
        {
            Difficulty.Current = null;
            var saved = Difficulty.Current;
            // 画面が手前にないテスト中でも、キーの入力を受け付けるようにする
            var settings = InputSystem.settings;
            var (background, editor) = (settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keys = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(keys);
            InputSystem.EnableDevice(mouse);
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
            }
            try
            {
                Difficulty.Choose(Difficulty.Presets[1].values);
                GameFlow.AutoStart = false;
                yield return SceneManager.LoadSceneAsync("Arena");
                yield return null;
                while (Options.Selected != 1) Options.Select(1);
                yield return Press(Key.RightArrow);
                Assert.AreEqual("むずかしい", Difficulty.Current.Name);
                yield return Press(Key.DownArrow);
                yield return Press(Key.LeftArrow);
                Assert.AreEqual(120, Difficulty.Current.Health);
                Assert.AreEqual(Difficulty.CustomName, Difficulty.Current.Name);
                Difficulty.Current = null; // 保存したものを読み直す
                Assert.AreEqual("120,130,110,100", Difficulty.Current.ToString());
                player = Object.FindFirstObjectByType<PlayerCharacter>();
                Shot("13_custom");
                while (Options.Selected != 0) Options.Select(1);
                yield return Press(Key.RightArrow);
                yield return null;
                Assert.AreEqual("Dungeon", SceneManager.GetActiveScene().name);
                Assert.AreEqual(GamePhase.Ready, Object.FindFirstObjectByType<GameFlow>().Phase);
                player = Object.FindFirstObjectByType<PlayerCharacter>();
                Shot("14_dungeon_title");
                yield return Press(Key.LeftArrow);
                yield return null;
                Assert.AreEqual("Arena", SceneManager.GetActiveScene().name);
            }
            finally
            {
                while (Options.Selected != 1) Options.Select(1);
                Difficulty.Choose(saved);
                (settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode) = (background, editor);
                InputSystem.RemoveDevice(keys);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator 難易度は途中で変えてもすぐ効く()
        {
            var enemy = Duel(Catalog.Current.Guardians[0], Element.Fire);
            float full = enemy.Health;
            enemy.ApplyDamage(new DamageInfo(full * 0.5f, enemy.transform.position, Vector3.forward));
            float ratio = enemy.HealthRatio;
            Difficulty.Current = new Difficulty(200, 50, 120, 100);
            yield return null;
            yield return null;
            Assert.AreEqual(ratio, enemy.HealthRatio, 0.01f);
            Assert.AreEqual(full * 2f * ratio, enemy.Health, full * 0.02f);
            Assert.AreEqual(1.2f, enemy.Brain.Pace, 0.001f);
            yield return Seconds(2.2f); // 再開直後の無敵が切れるまで
            float before = player.Health;
            Assert.IsTrue(player.TakeHit(20f, Vector3.forward, Element.None));
            Assert.AreEqual(10f, before - player.Health, 0.01f);
        }

        [UnityTest]
        public IEnumerator 装甲は撃ち続けると壊れる()
        {
            var enemy = Duel(Catalog.Current.Guardians[0], Element.Fire);
            yield return null;
            Hitbox plate = null;
            foreach (var box in enemy.GetComponentsInChildren<Hitbox>()) if (box.zone == HitZone.Armor) { plate = box; break; }
            float Hit(Element element = Element.None) => enemy.ApplyDamage(new DamageInfo(100f, plate.transform.position, Vector3.forward, plate.zone, element, part: plate)).Dealt;
            Assert.AreEqual(30f, Hit(), 0.01f);
            Assert.AreEqual(39f, Hit(Element.Frost), 0.01f, "弱点の属性は3割増し");
            for (int i = 0; i < 3; i++) Hit();
            Assert.AreEqual(HitZone.Flesh, plate.zone);
            Assert.AreEqual(100f, Hit(), 0.01f);
        }

        [UnityTest]
        public IEnumerator 景色と敵の見た目を撮る()
        {
            player.Loadout.Equip(new WeaponItem(Catalog.Current.Weapons[3], Rarity.Legendary, Element.Shock));
            yield return Seconds(0.8f);
            Shot("01_start");
            var high = Outside(new Vector3(-15f, 150f, -95f), new Vector3(-15f, 0f, -10f));
            high.farClipPlane = 500f;
            RenderSettings.fog = false;
            Shot("02_map", high);
            RenderSettings.fog = true;
            Object.Destroy(high.gameObject);
            int n = 0;
            foreach (var prefab in new[] { Catalog.Current.Guardians[0], Catalog.Current.Guardians[1], Catalog.Current.Guardians[2], Catalog.Current.King })
            {
                var enemy = Duel(prefab, Elements.Real[n % 3]);
                enemy.enabled = false;
                yield return null;
                float size = enemy.Definition.radius * 3.4f;
                var front = Outside(enemy.transform.position + enemy.transform.forward * size + enemy.transform.right * size * 0.6f + Vector3.up * size * 0.45f, enemy.transform.position + Vector3.up * size * 0.3f);
                Shot("2" + n + "_" + prefab.name, front);
                Object.Destroy(front.gameObject);
                n++;
            }
        }

        // ---- 2つのマップ ----

        [UnityTest]
        public IEnumerator どのマップも_始まりから全部の場所へ歩いて行ける([Values("Arena", "Dungeon")] string map)
        {
            yield return LoadMap(map);
            Assert.IsTrue(NavMesh.SamplePosition(player.transform.position, out var start, 2f, NavMesh.AllAreas));
            var path = new NavMeshPath();
            void Reach(string what, Vector3 at, float near)
            {
                Assert.IsTrue(NavMesh.SamplePosition(at, out var spot, near, NavMesh.AllAreas) && spot.position.y < 0.6f, $"{what} {at} の近くに立てない");
                Assert.IsTrue(NavMesh.CalculatePath(start.position, spot.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete, $"{what} {at} へ行けない");
            }
            Reach("鐘", Vector3.zero, 3f);
            foreach (var e in run.Guardians) Reach("守護者", e.transform.position, 2f);
            foreach (var c in run.Chests) Reach("箱", c.transform.position + c.transform.forward * 1.2f, 1.8f);
            foreach (var c in run.SiteChests) Reach("大きな箱", c.transform.position + c.transform.forward * 1.5f, 1.8f);
            foreach (var c in run.Camps) Reach("補給所", c.transform.position + c.transform.forward * 2f, 1f);
        }

        [UnityTest]
        public IEnumerator どのマップも_敵が地面から浮かない([Values("Arena", "Dungeon")] string map)
        {
            yield return LoadMap(map);
            int seen = 0, floating = 0;
            string where = "";
            for (float x = -110f; x < 80f; x += 1f)
            for (float z = -100f; z < 80f; z += 1f)
            {
                if (!NavMesh.SamplePosition(new Vector3(x, 0f, z), out var hit, 1.2f, NavMesh.AllAreas)) continue;
                if (!Physics.Raycast(hit.position + Vector3.up, Vector3.down, out var floor, 3f, Layers.EnvironmentMask)) continue;
                seen++;
                if (Mathf.Abs(hit.position.y - floor.point.y) < 0.3f) continue;
                floating++;
                if (floating <= 8) where += $" {hit.position}/{floor.point.y:0.0}";
            }
            Assert.Greater(seen, 1000);
            Assert.Less(floating, seen / 200, $"{seen} か所のうち {floating} か所で浮いている:{where}");
        }

        [UnityTest]
        public IEnumerator どのマップも_外へ抜けるすき間がない([Values("Arena", "Dungeon")] string map)
        {
            yield return LoadMap(map);
            var mesh = NavMesh.CalculateTriangulation();
            int seen = 0;
            var path = new NavMeshPath();
            NavMesh.SamplePosition(Vector3.zero, out var bell, 3f, NavMesh.AllAreas);
            for (int i = 0; i < mesh.indices.Length; i += 3)
            {
                Vector3 at = (mesh.vertices[mesh.indices[i]] + mesh.vertices[mesh.indices[i + 1]] + mesh.vertices[mesh.indices[i + 2]]) / 3f + Vector3.up;
                if (at.y > 1.6f || !NavMesh.CalculatePath(bell.position, at + Vector3.down, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                seen++;
                for (int a = 0; a < 72; a++)
                    Assert.IsTrue(Physics.Raycast(at, Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward, out var hit, 230f, Layers.EnvironmentMask), $"{at} から {a * 5}° の方向に抜けられる");
                if (map == "Dungeon") Assert.IsTrue(Physics.Raycast(at, Vector3.up, 13f, Layers.EnvironmentMask), $"{at} に天井がない");
            }
            Assert.Greater(seen, 50);
        }

        [UnityTest]
        public IEnumerator 地下坑道の景色を撮る()
        {
            yield return LoadMap("Dungeon");
            foreach (var e in new System.Collections.Generic.List<Enemy>(Enemy.All)) e.enabled = false;
            yield return Seconds(0.5f);
            Shot("70_start");
            var views = new (string name, Vector3 at, Vector3 look)[]
            {
                ("71_corridor", new(-67f, 0.05f, -50f), new(-67f, 1.5f, -30f)), ("72_reservoir", new(-58f, 0.05f, -24f), new(-72f, 2f, -12f)),
                ("73_engine", new(-6f, 0.05f, -60f), new(14f, 2f, -54f)), ("74_storage", new(-70f, 0.05f, 14f), new(-50f, 2f, 26f)),
                ("75_hall", new(-21f, 0.05f, -20f), new(0f, 3f, 0f)), ("76_post", new(-36f, 0.05f, -32f), new(-38f, 1.5f, -16f)),
                ("77_treasure", new(-30f, 0.05f, 30f), new(-14f, 1f, 32f)),
            };
            foreach (var (name, at, look) in views)
            {
                player.Respawn(at);
                yield return null;
                LookAt(look);
                yield return Seconds(0.2f);
                Shot(name);
            }
        }

        [UnityTest]
        public IEnumerator 荒野の景色を撮る()
        {
            foreach (var e in new System.Collections.Generic.List<Enemy>(Enemy.All)) e.enabled = false;
            var views = new (string name, Vector3 at, Vector3 look)[]
            {
                ("80_plain", new(-40f, 0.05f, -70f), new(-62f, 4f, -16f)), ("81_town", new(8f, 0.05f, -42f), new(38f, 2f, -62f)),
                ("82_village", new(-28f, 0.05f, 2f), new(-50f, 2f, 10f)), ("83_valley", new(-53f, 0.05f, 10f), new(-71f, 4f, 42f)),
                ("84_east", new(40f, 0.05f, -22f), new(48f, 2f, 20f)), ("85_factory", new(-8f, 0.05f, 26f), new(-17f, 3f, 49f)),
            };
            foreach (var (name, at, look) in views)
            {
                player.Respawn(at);
                yield return null;
                LookAt(look);
                yield return Seconds(0.2f);
                Shot(name);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator 地下坑道で守護者と戦う([Values(0.5f, 1f)] float skill)
        {
            yield return LoadMap("Dungeon");
            int wins = 0;
            for (int i = 0; i < 6; i++)
            {
                Random.InitState(i);
                var site = run.SiteChests[i % 3].transform.position;
                foreach (var e in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None)) if (e.Alive) e.Vanish(); else Object.Destroy(e.gameObject);
                // 部屋の真ん中: 貯水槽・機関室・保管庫
                Vector3 home = new[] { new Vector3(-68.8f, 0f, -14f), new Vector3(10f, 0f, -54.8f), new Vector3(-56f, 0f, 24f) }[i % 3];
                player.Respawn(home + (home - site).normalized * 8f + Vector3.up * 0.05f);
                player.Loadout.AddAmmo(Mathf.Max(0f, (player.Weapon.reserve - player.Ammo.Reserve) / (float)player.Weapon.magazine));
                yield return null;
                var enemy = Object.Instantiate(Catalog.Current.Guardians[(i + i / 3) % 3], home, Quaternion.LookRotation(home - site));
                enemy.Setup(Element.Fire, 0);
                yield return Fight(enemy, skill, 150f, "78_" + i + "_" + enemy.Definition.displayName, home, 9f);
                if (!enemy.Alive) wins++;
            }
            Debug.Log($"[ArenaTests] 集計 地下坑道 腕前 {skill:0.0#}: {wins} / 6 勝");
            if (skill >= 1f) Assert.GreaterOrEqual(wins, 2);
        }

        // ---- 自動操作で戦わせて、難しさの目安を測る ----

        string last = "";

        [UnityTest, Timeout(600000)]
        public IEnumerator 難易度ごとに守護者と戦う([Values(0, 2, 3)] int preset, [Values(0.5f, 1f)] float skill)
        {
            Difficulty.Current = Difficulty.Presets[preset].values;
            int wins = 0;
            for (int i = 0; i < 6; i++)
            {
                Random.InitState(i);
                var enemy = Duel(Catalog.Current.Guardians[i % 3], Element.Fire);
                yield return Fight(enemy, skill, 240f, "6" + preset + "_" + enemy.Definition.displayName);
                if (!enemy.Alive) wins++;
            }
            Debug.Log($"[ArenaTests] 集計 {Difficulty.Current.Name} 腕前 {skill:0.0#}: {wins} / 6 勝");
        }

        IEnumerator Fight(Enemy enemy, float skill, float limit, string name, Vector3 home = default, float room = 21f)
        {
            var bot = new Bot(player, enemy, input, skill, home, room);
            int stuns = 0;
            enemy.Brain.Changed += s => { if (s == EnemyState.Stunned) stuns++; };
            var hurt = new System.Collections.Generic.Dictionary<string, float>();
            float health = player.Health;
            player.Hurt += _ => last = enemy.Brain.Move?.kind.ToString() ?? "";
            var shots = new System.Collections.Generic.HashSet<string>();
            float time = 0f;
            for (; time < limit && enemy.Alive && player.Alive; time += 1f / 60f)
            {
                bot.Think(1f / 60f);
                yield return null;
                var brain = enemy.Brain;
                if (player.Health < health)
                {
                    string cause = health - player.Health < 4f ? "継続" : last;
                    hurt[cause] = (hurt.TryGetValue(cause, out float sum) ? sum : 0f) + health - player.Health;
                }
                health = player.Health;
                string moment = brain.State is EnemyState.Active or EnemyState.Stunned ? brain.State == EnemyState.Stunned ? "stun" : brain.Move.kind.ToString() : null;
                if (moment != null && brain.StateTime > 0.1f && enemy.Alive && shots.Add(moment)) Shot($"{name}_{moment}");
            }
            if (time >= limit) Debug.Log($"[ArenaTests] 時間切れの様子: 敵 {enemy.transform.position} {enemy.Brain.State} {enemy.enabled}、自分 {player.transform.position}、時間 {run.Time:0}、嵐 {run.Safe}");
            Debug.Log($"[ArenaTests] {name} 腕前 {skill:0.0#}: {(enemy.Alive ? player.Alive ? "時間切れ" : "負け" : "勝ち")} {time:0} 秒、敵の残り {enemy.HealthRatio * 100f:0}%、自分の残り {player.Health:0}/{player.MaxHealth:0}、回復薬 {player.Loadout.Medkits}、気絶 {stuns} 回、弾 {player.Ammo.Magazine}+{player.Ammo.Reserve}、被害 {string.Join(" ", System.Linq.Enumerable.Select(hurt, h => $"{h.Key}:{h.Value:0}"))}");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator 守護者と戦う([Values(0, 1, 2)] int kind, [Values(0.5f, 0.75f, 1f)] float skill)
        {
            int wins = 0;
            for (int i = 0; i < 4; i++)
            {
                Random.InitState(kind * 10 + i);
                var enemy = Duel(Catalog.Current.Guardians[kind], Element.Fire);
                yield return Fight(enemy, skill, 240f, "3" + kind + "_" + Catalog.Current.Guardians[kind].name);
                if (!enemy.Alive) wins++;
            }
            Assert.AreEqual(1, player.Loadout.Level);
            Debug.Log($"[ArenaTests] 集計 {Catalog.Current.Guardians[kind].name} 腕前 {skill:0.0#}: {wins} / 4 勝");
            // 影縫いは手ごわいままにすると決めたので、勝てることだけを確かめる
            if (skill >= 1f) Assert.GreaterOrEqual(wins, kind == 2 ? 1 : 2, "攻撃を見切る腕前なら、最初の武器でも勝てるはず");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator 主と戦う([Values("Arena", "Dungeon")] string map, [Values(0.5f, 0.75f, 1f)] float skill)
        {
            // 1回だけだと運で勝敗が変わるので、上手な人の腕前では3回戦って見る
            int tries = skill < 1f ? 1 : 3, wins = 0;
            for (int n = 0; n < tries; n++)
            {
                yield return LoadMap(map);
                Random.InitState(5 + n);
                var kit = player.Loadout;
                kit.Equip(new WeaponItem(Catalog.Current.Weapons[0], Rarity.Rare, Element.Frost, new Modifier(Stat.Damage, 0.1f), new Modifier(Stat.MaxHealth, 20f)));
                for (int i = 0; i < 5; i++) { kit.AddScrap(kit.LevelCost); kit.LevelUp(); }
                for (int i = 0; i < 3; i++) { kit.AddOffer(new[] { Power.All[0], Power.All[1], Power.All[4] }); kit.Choose(i); }
                kit.AddAmmo(8f);
                foreach (var e in new System.Collections.Generic.List<Enemy>(Enemy.All)) e.Vanish();
                player.Respawn(new Vector3(0f, 0.05f, -8f));
                run.BeginKing();
                run.King.Setup(Element.Fire, 0);
                yield return Fight(run.King, skill, 420f, map == "Arena" ? "40_king" : "41_king");
                if (run.King.Alive) continue;
                wins++;
                yield return Seconds(2f);
                Assert.AreEqual(GamePhase.Won, flow.Phase);
                Shot("50_won");
            }
            Debug.Log($"[ArenaTests] 集計 主 {map} 腕前 {skill:0.0#}: {wins} / {tries} 勝");
            if (skill >= 1f) Assert.GreaterOrEqual(wins, 1, "守護者を3体倒した装備で、攻撃を見切れば勝てるはず");
        }
    }
}
