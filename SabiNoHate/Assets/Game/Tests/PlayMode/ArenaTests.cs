using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SabiNoHate.Tests
{
    /// <summary>実際のシーンを動かして確かめるテスト。操作は ScriptedInput から送る。</summary>
    public sealed class ArenaTests
    {
        sealed class ScriptedInput : ICommandSource
        {
            public PlayerCommand Command;
            public PlayerCommand Read()
            {
                var now = Command;
                Command.Jump = Command.Reload = Command.Heal = false;
                return now;
            }
        }

        GameFlow flow;
        PlayerCharacter player;
        RustEater enemy;
        ScriptedInput input;

        [UnitySetUp]
        public IEnumerator Load()
        {
            GameFlow.AutoStart = true;
            Time.captureDeltaTime = 1f / 60f;
            Random.InitState(1);
            yield return SceneManager.LoadSceneAsync("Arena");
            flow = Object.FindFirstObjectByType<GameFlow>();
            player = flow.Player;
            enemy = flow.Enemy;
            player.Commands = input = new ScriptedInput();
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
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

        [UnityTest]
        public IEnumerator 歩くと前に進み_壁は抜けない()
        {
            enemy.gameObject.SetActive(false);
            Vector3 start = player.transform.position;
            input.Command.Move = new Vector2(0f, 1f);
            yield return Seconds(1f);
            Assert.That((player.transform.position - start).z, Is.InRange(4f, 4.8f));
            input.Command.Yaw = 180f;
            input.Command.Sprint = true;
            yield return Seconds(4f);
            Assert.Greater(player.transform.position.z, -21.5f);
            Assert.That(player.transform.position.y, Is.InRange(-0.1f, 0.2f));
        }

        [UnityTest]
        public IEnumerator 視点は入力した分だけ動き_すぐ止まる()
        {
            enemy.gameObject.SetActive(false);
            input.Command.Yaw = 200f;
            input.Command.Pitch = -20f;
            yield return null;
            yield return null;
            Assert.That(Mathf.DeltaAngle(player.View.transform.eulerAngles.y, 200f), Is.EqualTo(0f).Within(0.05f));
            Assert.That(Mathf.DeltaAngle(player.View.transform.eulerAngles.x, -20f), Is.EqualTo(0f).Within(0.05f));
            yield return Seconds(0.5f);
            Assert.That(Mathf.DeltaAngle(player.View.transform.eulerAngles.y, 200f), Is.EqualTo(0f).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator 敵はすぐ気づいて襲い_放っておくと負ける()
        {
            yield return Seconds(0.3f);
            Shot("01_start");
            Assert.AreNotEqual(EnemyState.Idle, enemy.Brain.State, "正面にいれば、すぐ気づくはず");
            for (float t = 0f; t < 60f && player.Alive; t += 1f / 60f) yield return null;
            Assert.IsFalse(player.Alive);
            yield return null;
            Assert.AreEqual(GamePhase.Lost, flow.Phase);
        }

        [UnityTest]
        public IEnumerator 開始前は敵が動かない()
        {
            GameFlow.AutoStart = false;
            yield return SceneManager.LoadSceneAsync("Arena");
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(GamePhase.Ready, Object.FindFirstObjectByType<GameFlow>().Phase);
            Assert.AreEqual(EnemyState.Idle, Object.FindFirstObjectByType<RustEater>().Brain.State);
        }

        [UnityTest]
        public IEnumerator 装甲は硬く_開いた炉心はよく効く()
        {
            float Damage(HitZone zone) => enemy.ApplyDamage(new DamageInfo(10f, Vector3.zero, Vector3.forward, zone)).Dealt;
            Assert.AreEqual(3f, Damage(HitZone.Armor), 0.01f);
            Assert.AreEqual(10f, Damage(HitZone.Core), 0.01f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 突進は避けられ_壁に当たると気絶し_背中を撃てば倒せる()
        {
            // 敵の動きを見て横に避け、気絶したら背中に回って撃つ操作
            int stuns = 0, weakHits = 0;
            bool shotCharge = false, shotStun = false, shotSlam = false, shotAim = false;
            enemy.Brain.Changed += state => { if (state == EnemyState.Stunned) stuns++; };
            player.HitEnemy += result => { if (result.Weak) weakHits++; };
            float side = 1f;
            for (float t = 0f; t < 180f && enemy.Alive && player.Alive; t += 1f / 60f)
            {
                var brain = enemy.Brain;
                Vector3 to = enemy.transform.position - player.transform.position;
                to.y = 0f;
                Transform core = enemy.GetComponentInChildren<RustEaterBody>().transform.Find("胴/炉心");
                LookAt(brain.CoreOpen ? core.position : enemy.transform.position + Vector3.up * 1.6f);
                input.Command.Sprint = input.Command.Aim = input.Command.Fire = false;
                if (player.Health < 50f && player.Medkits > 0 && brain.CoreOpen) input.Command.Heal = true;

                if (brain.State is EnemyState.ChargeWindup or EnemyState.Charge)
                {
                    if (brain.State == EnemyState.ChargeWindup && brain.StateTime < 0.1f) side = -side;
                    input.Command.Move = new Vector2(side, 0f);
                }
                else if (brain.State is EnemyState.SlamWindup or EnemyState.Slam)
                {
                    input.Command.Move = new Vector2(0.4f * side, -1f);
                    if (brain.State == EnemyState.Slam && brain.StateTime > 0.5f) input.Command.Jump = true;
                }
                else if (brain.CoreOpen)
                {
                    // 背中側まで回り込む
                    bool behind = Vector3.Dot(enemy.transform.forward, to.normalized) > 0.1f;
                    input.Command.Move = new Vector2(behind ? 0f : side, to.magnitude > 5f ? 1f : 0f);
                    input.Command.Aim = true;
                    // 炉心が見えているときだけ撃つ
                    Vector3 eye = player.Eye;
                    input.Command.Fire = Physics.Raycast(eye, core.position - eye, out var seen, 60f, Layers.ShotMask)
                        && seen.collider.TryGetComponent(out Hitbox box) && box.zone == HitZone.Core;
                    if (input.Command.Fire && !shotAim && player.AimAmount >= 1f) { shotAim = true; Shot("04b_aim_core"); }
                }
                else
                {
                    input.Command.Move = new Vector2(side * 0.6f, to.magnitude < 9f ? -1f : 0f);
                    if (player.Ammo.Magazine < 25) input.Command.Reload = true;
                }

                if (!shotCharge && brain.State == EnemyState.ChargeWindup && brain.StateTime > 0.5f) { shotCharge = true; Shot("02_charge_windup"); }
                if (!shotSlam && brain.State == EnemyState.Slam && brain.StateTime > 0.35f) { shotSlam = true; Shot("03_slam"); }
                if (!shotStun && brain.State == EnemyState.Stunned && brain.StateTime > 0.8f)
                {
                    shotStun = true;
                    Shot("04_stunned_player_view");
                    var outside = Outside(enemy.transform.position - enemy.transform.forward * 5f + enemy.transform.right * 3f + Vector3.up * 3.2f, enemy.transform.position + Vector3.up * 1.3f);
                    Shot("05_stunned_back", outside);
                    Object.Destroy(outside.gameObject);
                }
                yield return null;
            }
            Debug.Log($"[ArenaTests] 気絶 {stuns} 回、弱点命中 {weakHits} 発、敵の残り {enemy.Health:0}、自分の残り {player.Health:0}、弾 {player.Ammo.Magazine}+{player.Ammo.Reserve}、{flow.FightSeconds:0} 秒");
            Assert.Greater(stuns, 0, "突進が一度も壁に当たらなかった");
            Assert.Greater(weakHits, 0, "弱点に一度も当たらなかった");
            Assert.IsFalse(enemy.Alive, "避けて弱点を撃つ戦い方で倒せなかった");
            yield return null;
            Assert.AreEqual(GamePhase.Won, flow.Phase);
            yield return Seconds(1f);
            Shot("06_won");
        }
    }
}
