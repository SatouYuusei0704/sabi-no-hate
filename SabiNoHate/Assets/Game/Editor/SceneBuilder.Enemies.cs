using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SabiNoHate.EditorTools
{
    /// <summary>敵の体の組み立てと、行動の最初の数値。</summary>
    public static partial class SceneBuilder
    {
        static Material armor, plate, bone, flesh, coreGlow, eyeGlow;

        static void EnemyMaterials()
        {
            armor = Mat("錆の装甲", 0.42f, 0.17f, 0.08f, 0.45f, 0.35f);
            plate = Mat("敵の鉄板", 0.21f, 0.18f, 0.17f, 0.7f, 0.45f);
            bone = Mat("角", 0.55f, 0.46f, 0.34f);
            flesh = Glow("むき出しの肉", new Color(0.75f, 0.08f, 0.04f), 0.2f);
            coreGlow = Glow("炉心", new Color(1f, 0.55f, 0.12f), 2f);
            eyeGlow = Glow("敵の目", new Color(1f, 0.12f, 0.05f), 2f);
        }

        /// <summary>組み立て中の敵の体。</summary>
        sealed class Frame
        {
            public Transform Root, Visual, Torso, Head, Core, ShellLeft, ShellRight;
            public Light CoreLight;
            public readonly List<Object> Legs = new(), Eyes = new();
        }

        static Frame NewFrame(string name, float torsoHeight, Vector3 headAt)
        {
            EnemyMaterials();
            var f = new Frame { Root = new GameObject(name) { layer = Layers.Enemy }.transform };
            var rigid = f.Root.gameObject.AddComponent<Rigidbody>();
            rigid.isKinematic = true;
            rigid.useGravity = false;
            f.Visual = Child(f.Root, "体", Vector3.zero);
            f.Torso = Child(f.Visual, "胴", new Vector3(0f, torsoHeight, 0f));
            f.Head = Child(f.Torso, "頭", headAt);
            return f;
        }

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }

        static void AddCore(Frame f, Vector3 at, float size, float hitRadius = 0.62f)
        {
            f.Core = Part(f.Torso, "炉心", at, Vector3.one * size, coreGlow, 0.55f);
            f.Core.gameObject.AddComponent<SphereCollider>().radius = hitRadius;
            f.Core.gameObject.AddComponent<Hitbox>().zone = HitZone.Core;
            f.CoreLight = f.Core.gameObject.AddComponent<Light>();
            f.CoreLight.type = LightType.Point;
            f.CoreLight.range = 7f;
        }

        static void AddEyes(Frame f, float apart, float y, float z, Vector3 size)
        {
            foreach (float side in new[] { -1f, 1f })
                f.Eyes.Add(Part(f.Head, "目", new Vector3(apart * side, y, z), size, eyeGlow, 1f, new Vector3(0f, 0f, 14f * side)).GetComponent<Renderer>());
        }

        static void Armor(Transform part)
        {
            part.gameObject.AddComponent<BoxCollider>();
            var box = part.gameObject.AddComponent<Hitbox>();
            box.zone = HitZone.Armor;
            Set(box, ("brokenMaterial", flesh));
        }

        static Enemy Finish(Frame f, EnemyDefinition definition, Vector3 eyeAt, Vector3 shellTurn, Vector3 corePop, float scale = 1f)
        {
            f.Visual.localScale = Vector3.one * scale;
            var agent = f.Root.gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 1.1f;
            agent.height = 2.2f;
            agent.acceleration = 34f;
            agent.angularSpeed = 260f;
            agent.stoppingDistance = definition.style == EnemyStyle.Rush ? 1.5f : 0.5f;
            agent.autoBraking = false;
            var eye = Child(f.Root, "見る位置", eyeAt * scale);
            foreach (var child in f.Visual.GetComponentsInChildren<Transform>()) child.gameObject.layer = Layers.Enemy;

            var looks = f.Visual.gameObject.AddComponent<EnemyBody>();
            Set(looks, ("torso", f.Torso), ("head", f.Head), ("core", f.Core), ("shellLeft", f.ShellLeft), ("shellRight", f.ShellRight), ("coreRenderer", f.Core.GetComponent<Renderer>()), ("coreLight", f.CoreLight));
            SetArray(looks, "legs", f.Legs.ToArray());
            SetArray(looks, "eyes", f.Eyes.ToArray());
            SetValue(looks, "shellTurn", p => p.vector3Value = shellTurn);
            SetValue(looks, "corePop", p => p.vector3Value = corePop);
            var enemy = f.Root.gameObject.AddComponent<Enemy>();
            Set(enemy, ("definition", definition), ("body", looks), ("eye", eye));
            return SavePrefab(enemy, f.Root.name);
        }

        static MoveSpec M(MoveKind kind, float windup, float active, float recover, float min, float max, float cooldown, float weight, float damage, float radius = 4f, int count = 1) =>
            new() { kind = kind, windup = windup, active = active, recover = recover, minRange = min, maxRange = max, cooldown = cooldown, weight = weight, damage = damage, radius = radius, count = count };

        static MoveSpec Then(this MoveSpec move, MoveKind next, float chance) { move.followUp = next; move.followChance = chance; return move; }
        static MoveSpec Opens(this MoveSpec move) { move.opensCore = true; return move; }
        static MoveSpec Behind(this MoveSpec move) { move.behind = true; return move; }
        static MoveSpec Blind(this MoveSpec move) { move.blind = true; return move; }
        static MoveSpec From(this MoveSpec move, int phase) { move.phase = phase; return move; }
        static MoveSpec On(this MoveSpec move, int phase) { move.onPhase = phase; return move; }

        // ---- 錆喰い: 突っ込んでくる四つ足。突進を壁にぶつけさせる ----

        static Frame Beast(string name)
        {
            var f = NewFrame(name, 1.5f, new Vector3(0f, -0.05f, 1.45f));
            Armor(Part(f.Torso, "胸", new Vector3(0f, 0.12f, 0.75f), new Vector3(2f, 1.35f, 1.3f), armor, 0.72f));
            Armor(Part(f.Torso, "腹", new Vector3(0f, -0.1f, -0.45f), new Vector3(1.45f, 0.95f, 1.6f), plate, 0.85f));
            foreach (float side in new[] { -1f, 1f })
                Part(f.Torso, "肩の板", new Vector3(0.85f * side, 0.45f, 0.75f), new Vector3(0.7f, 0.35f, 1.1f), plate, 0.6f, new Vector3(0f, 0f, -22f * side));
            for (int i = 0; i < 3; i++)
                Part(f.Torso, "背びれ", new Vector3(0f, 0.95f - i * 0.02f, 1.15f - i * 0.38f), new Vector3(0.16f, 0.5f - i * 0.08f, 0.3f), bone, 0.2f, new Vector3(-24f, 0f, 0f));
            AddCore(f, new Vector3(0f, 0.5f, -0.62f), 0.78f);

            Transform Shell(string label, float side)
            {
                var hinge = Child(f.Torso, label, new Vector3(0.66f * side, 0.35f, -0.62f));
                Armor(Part(hinge, "殻", new Vector3(-0.3f * side, 0.28f, 0f), new Vector3(0.62f, 0.16f, 1.15f), armor, 0.8f, new Vector3(0f, 0f, -38f * side)));
                return hinge;
            }
            f.ShellLeft = Shell("左の殻", -1f);
            f.ShellRight = Shell("右の殻", 1f);

            Armor(Part(f.Head, "頭蓋", new Vector3(0f, 0f, 0.35f), new Vector3(1.05f, 0.75f, 0.9f), plate, 0.68f));
            Armor(Part(f.Head, "額の板", new Vector3(0f, 0.12f, 0.85f), new Vector3(1.3f, 0.6f, 0.22f), armor, 0.8f, new Vector3(-14f, 0f, 0f)));
            Part(f.Head, "あご", new Vector3(0f, -0.42f, 0.5f), new Vector3(0.75f, 0.2f, 0.75f), armor, 0.85f);
            foreach (float side in new[] { -1f, 1f }) Part(f.Head, "角", new Vector3(0.66f * side, 0.28f, 0.8f), new Vector3(0.24f, 0.95f, 0.24f), bone, 0.12f, new Vector3(62f, 14f * side, 0f));
            AddEyes(f, 0.3f, -0.12f, 0.95f, new Vector3(0.22f, 0.09f, 0.08f));

            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f, thick = i < 2 ? 0.52f : 0.42f;
                var leg = Child(f.Visual, (side < 0f ? "左" : "右") + (i < 2 ? "前脚" : "後脚"), new Vector3((i < 2 ? 1.05f : 0.8f) * side, 1.45f, i < 2 ? 0.85f : -0.95f));
                Armor(Part(leg, "もも", new Vector3(0.06f * side, -0.35f, 0f), new Vector3(thick, 0.85f, thick * 1.15f), armor, 1.15f));
                Armor(Part(leg, "すね", new Vector3(0.1f * side, -0.98f, 0.04f), new Vector3(thick * 0.8f, 0.75f, thick * 0.85f), plate, 0.8f));
                Part(leg, "足", new Vector3(0.1f * side, -1.35f, 0.14f), new Vector3(thick * 1.15f, 0.2f, thick * 1.6f), bone, 0.8f);
                f.Legs.Add(leg);
            }
            return f;
        }

        static Enemy BuildRustEater() => Finish(Beast("錆喰い"), DataAsset<EnemyDefinition>("錆喰い", d =>
        {
            d.displayName = "錆喰い"; d.health = 5200f;
            d.moves = new[]
            {
                M(MoveKind.Swipe, 0.42f, 0.18f, 0.45f, 0f, 4.2f, 0.4f, 3f, 23f, 4.2f).Then(MoveKind.Swipe, 0.55f),
                M(MoveKind.BackKick, 0.34f, 0.16f, 0.5f, 0f, 4.6f, 2f, 8f, 28f, 4.6f).Behind(),
                M(MoveKind.Charge, 0.85f, 2f, 0.6f, 7f, 30f, 5f, 3f, 40f).Then(MoveKind.Charge, 0.35f),
                M(MoveKind.Slam, 0.6f, 0.7f, 1.3f, 4f, 14f, 7f, 2f, 24f, 13f).Opens(),
                M(MoveKind.Spit, 0.5f, 0.5f, 0.4f, 8f, 26f, 6f, 2f, 16f, 2f, 4).Blind(),
            };
        }), new Vector3(0f, 1.9f, 0.6f), new Vector3(0f, 0f, 75f), new Vector3(0f, 0.4f, 0f));

        // ---- 煙突守り: 離れて撃つ三本脚。結界の柱を壊し、光線をくぐる ----

        static Enemy BuildChimney()
        {
            var f = NewFrame("煙突守り", 2.5f, new Vector3(0f, 1.25f, 0f));
            Armor(Part(f.Torso, "胴体", new Vector3(0f, 0.2f, -0.1f), new Vector3(1.9f, 1.9f, 1.7f), plate, 0.75f));
            Armor(Part(f.Torso, "腰", new Vector3(0f, -0.9f, 0f), new Vector3(1.5f, 0.5f, 1.4f), armor, 0.8f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(f.Torso, "煙突", new Vector3(0.55f * side, 1.7f, -0.75f), new Vector3(0.5f, 1.9f, 0.5f), armor, 0.8f, new Vector3(-12f, 0f, 0f));
                Armor(Part(f.Torso, "肩の盾", new Vector3(1.2f * side, 0.45f, 0.1f), new Vector3(0.3f, 1.5f, 1.5f), armor, 0.85f, new Vector3(0f, 0f, -8f * side)));
            }
            AddCore(f, new Vector3(0f, 0.1f, 0.72f), 0.8f);
            Transform Door(string label, float side)
            {
                var hinge = Child(f.Torso, label, new Vector3(0.62f * side, 0.1f, 1.05f));
                Armor(Part(hinge, "扉", new Vector3(-0.2f * side, 0f, 0.12f), new Vector3(0.4f, 1f, 0.14f), armor, 0.95f));
                return hinge;
            }
            f.ShellLeft = Door("左の扉", -1f);
            f.ShellRight = Door("右の扉", 1f);
            Armor(Part(f.Head, "砲塔", new Vector3(0f, 0.15f, 0f), new Vector3(1.15f, 0.7f, 1.15f), armor, 0.7f));
            foreach (float side in new[] { -1f, 1f }) Part(f.Head, "砲身", new Vector3(0.26f * side, 0.12f, 0.95f), new Vector3(0.2f, 0.2f, 1.1f), plate, 1f);
            AddEyes(f, 0.12f, 0.4f, 0.48f, new Vector3(0.16f, 0.14f, 0.1f));
            for (int i = 0; i < 3; i++)
            {
                var turn = Quaternion.Euler(0f, 60f + i * 120f, 0f);
                var leg = Child(f.Visual, "脚", turn * new Vector3(0f, 1.9f, 0.7f));
                Armor(Part(leg, "もも", turn * new Vector3(0f, 0.05f, 0.5f), new Vector3(0.5f, 0.5f, 1.3f), plate, 0.9f, turn.eulerAngles));
                Armor(Part(leg, "すね", turn * new Vector3(0f, -0.9f, 1.1f), new Vector3(0.42f, 1.9f, 0.42f), armor, 1.2f, turn.eulerAngles));
                Part(leg, "足", turn * new Vector3(0f, -1.8f, 1.15f), new Vector3(0.75f, 0.2f, 0.75f), bone, 0.7f, turn.eulerAngles);
                f.Legs.Add(leg);
            }
            return Finish(f, DataAsset<EnemyDefinition>("煙突守り", d =>
            {
                d.displayName = "煙突守り"; d.health = 5600f; d.radius = 1.6f; d.style = EnemyStyle.Keep; d.speed = 3.4f; d.keepDistance = 15f;
                d.poise = 110f; d.counter = 2f; d.phaseAt = new[] { 0.5f }; d.scrap = 380;
                d.moves = new[]
                {
                    M(MoveKind.Shield, 0.8f, 0.3f, 0.3f, 0f, 60f, 999f, 0f, 0f, 10f, 3).On(0),
                    M(MoveKind.Shield, 0.8f, 0.3f, 0.3f, 0f, 60f, 999f, 0f, 0f, 11f, 4).On(1),
                    M(MoveKind.Volley, 0.55f, 0.9f, 0.5f, 6f, 34f, 3f, 3f, 9f, 2f, 7).Then(MoveKind.Mortar, 0.35f),
                    M(MoveKind.Mortar, 0.7f, 1f, 0.5f, 5f, 36f, 6f, 2f, 21f, 2.7f, 6).Blind(),
                    M(MoveKind.Beam, 0.95f, 1.5f, 1.1f, 0f, 34f, 9f, 2f, 32f).Opens(),
                    M(MoveKind.Slam, 0.55f, 0.25f, 0.6f, 0f, 7f, 3f, 4f, 22f, 10f),
                };
            }), new Vector3(0f, 3.9f, 0.4f), new Vector3(0f, -110f, 0f), new Vector3(0f, 0f, 0.3f));
        }

        // ---- 影縫い: 姿を消して回り込む。跳びかかる直前に光る炉心を撃つ ----

        static Enemy BuildStalker()
        {
            var f = NewFrame("影縫い", 1.35f, new Vector3(0f, 0.3f, 1.15f));
            Armor(Part(f.Torso, "胸", new Vector3(0f, 0.15f, 0.45f), new Vector3(0.95f, 0.75f, 1.1f), plate, 0.7f));
            Armor(Part(f.Torso, "腰", new Vector3(0f, 0.05f, -0.6f), new Vector3(0.65f, 0.5f, 1.2f), plate, 0.8f, new Vector3(6f, 0f, 0f)));
            Part(f.Torso, "尾", new Vector3(0f, 0.25f, -1.7f), new Vector3(0.22f, 0.2f, 1.5f), bone, 0.4f, new Vector3(16f, 0f, 0f));
            for (int i = 0; i < 4; i++) Part(f.Torso, "背の刃", new Vector3(0f, 0.65f, 0.6f - i * 0.42f), new Vector3(0.07f, 0.6f - i * 0.08f, 0.26f), bone, 0.1f, new Vector3(-34f, 0f, 0f));
            AddCore(f, new Vector3(0f, -0.1f, 1.02f), 0.46f, 0.8f);
            Transform Rib(string label, float side)
            {
                var hinge = Child(f.Torso, label, new Vector3(0.4f * side, -0.1f, 0.85f));
                Armor(Part(hinge, "あばら", new Vector3(-0.02f * side, 0f, 0.15f), new Vector3(0.14f, 0.55f, 0.5f), armor, 0.8f, new Vector3(0f, -16f * side, 0f)));
                return hinge;
            }
            f.ShellLeft = Rib("左のあばら", -1f);
            f.ShellRight = Rib("右のあばら", 1f);
            Armor(Part(f.Head, "頭蓋", new Vector3(0f, 0.22f, 0.25f), new Vector3(0.5f, 0.34f, 0.85f), plate, 0.6f));
            foreach (float side in new[] { -1f, 1f }) Part(f.Head, "角", new Vector3(0.24f * side, 0.48f, 0f), new Vector3(0.1f, 0.75f, 0.12f), bone, 0.1f, new Vector3(-48f, 18f * side, 0f));
            AddEyes(f, 0.17f, 0.24f, 0.62f, new Vector3(0.15f, 0.06f, 0.07f));
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                var leg = Child(f.Visual, (side < 0f ? "左" : "右") + (i < 2 ? "前脚" : "後脚"), new Vector3(0.45f * side, 1.4f, i < 2 ? 0.7f : -0.9f));
                Armor(Part(leg, "もも", new Vector3(0.22f * side, -0.2f, i < 2 ? 0.1f : -0.1f), new Vector3(0.24f, 0.85f, 0.3f), armor, 0.8f, new Vector3(0f, 0f, 26f * side)));
                Part(leg, "すね", new Vector3(0.42f * side, -0.9f, 0.05f), new Vector3(0.15f, 1f, 0.18f), plate, 1.2f);
                Part(leg, "刃", new Vector3(0.42f * side, -1.2f, 0.34f), new Vector3(0.06f, 0.2f, 0.6f), bone, 0.5f, new Vector3(16f, 0f, 0f));
                f.Legs.Add(leg);
            }
            return Finish(f, DataAsset<EnemyDefinition>("影縫い", d =>
            {
                d.displayName = "影縫い"; d.health = 4800f; d.radius = 1f; d.style = EnemyStyle.Circle; d.speed = 8.5f; d.chargeSpeed = 24f; d.keepDistance = 9f;
                d.poise = 95f; d.counter = 4f; d.plateHealth = 300f; d.rest = 0.5f; d.maxCombo = 3; d.phaseAt = new[] { 0.5f }; d.scrap = 360;
                d.moves = new[]
                {
                    M(MoveKind.Blink, 0.22f, 0.05f, 0.15f, 4f, 30f, 4.5f, 3f, 0f).Then(MoveKind.Pounce, 0.75f),
                    M(MoveKind.Pounce, 0.5f, 0.38f, 0.5f, 4f, 11f, 1.6f, 3f, 24f, 2.2f).Then(MoveKind.Swipe, 0.6f),
                    M(MoveKind.Swipe, 0.32f, 0.14f, 0.35f, 0f, 3.8f, 0.5f, 3f, 20f, 3.8f).Then(MoveKind.Swipe, 0.5f),
                    M(MoveKind.Volley, 0.4f, 0.35f, 0.4f, 6f, 22f, 6f, 2f, 9f, 2f, 5),
                    M(MoveKind.Decoys, 0.6f, 0.1f, 0.2f, 0f, 30f, 22f, 1f, 0f, 4f, 2).From(1).On(1),
                };
            }), new Vector3(0f, 1.8f, 0.8f), new Vector3(0f, -60f, 0f), new Vector3(0f, 0f, 0.25f));
        }

        // ---- 錆の王: 最後の主。段階ごとに技が増える ----

        static Enemy BuildKing()
        {
            var f = Beast("錆の王");
            for (int i = 0; i < 5; i++)
                Part(f.Head, "冠", new Vector3(-0.5f + i * 0.25f, 0.62f + (i % 2 == 0 ? 0f : 0.14f), 0.35f), new Vector3(0.15f, 0.8f, 0.15f), bone, 0.1f, new Vector3(-16f, 0f, 24f - i * 12f));
            foreach (float side in new[] { -1f, 1f })
            {
                Part(f.Torso, "煙突", new Vector3(0.72f * side, 1.05f, 0.2f), new Vector3(0.36f, 1.3f, 0.36f), plate, 0.85f, new Vector3(-22f, 0f, -14f * side));
                Armor(Part(f.Torso, "腰の盾", new Vector3(0.95f * side, 0f, -0.5f), new Vector3(0.22f, 0.95f, 1.3f), armor, 0.8f, new Vector3(0f, 0f, 10f * side)));
            }
            return Finish(f, DataAsset<EnemyDefinition>("錆の王", d =>
            {
                d.displayName = "錆の王"; d.health = 29000f; d.radius = 2.1f; d.speed = 5.8f; d.chargeSpeed = 21f; d.plateHealth = 900f; d.poise = 170f; d.stunSeconds = 5f;
                d.sightRange = 90f; d.sightAngle = 360f; d.leash = 999f; d.rest = 0.4f; d.phaseAt = new[] { 0.68f, 0.36f }; d.scrap = 0;
                d.moves = new[]
                {
                    M(MoveKind.Swipe, 0.5f, 0.2f, 0.5f, 0f, 4.4f, 0.4f, 3f, 32f, 5.4f).Then(MoveKind.Swipe, 0.6f),
                    M(MoveKind.BackKick, 0.4f, 0.18f, 0.5f, 0f, 4.8f, 2.5f, 8f, 32f, 5.8f).Behind(),
                    M(MoveKind.Charge, 0.9f, 2.2f, 0.6f, 7f, 36f, 6f, 3f, 44f).Then(MoveKind.Charge, 0.4f),
                    M(MoveKind.Slam, 0.7f, 0.8f, 1.3f, 5f, 18f, 7f, 2f, 30f, 17f).Opens(),
                    M(MoveKind.Spit, 0.5f, 0.6f, 0.4f, 7f, 30f, 6f, 2f, 18f, 2f, 6).Blind(),
                    M(MoveKind.Shield, 0.9f, 0.3f, 0.3f, 0f, 90f, 999f, 0f, 0f, 12f, 4).On(1),
                    M(MoveKind.Mortar, 0.7f, 1.2f, 0.5f, 5f, 40f, 7f, 2f, 28f, 3f, 9).Blind().From(1),
                    M(MoveKind.Beam, 1f, 1.6f, 0.9f, 0f, 36f, 11f, 2f, 36f).Opens().From(1),
                    M(MoveKind.Nova, 3.2f, 0.3f, 1.8f, 0f, 60f, 28f, 2f, 90f, 45f).Opens().From(2).On(2),
                };
            }), new Vector3(0f, 1.9f, 0.6f), new Vector3(0f, 0f, 75f), new Vector3(0f, 0.4f, 0f), 1.6f);
        }

        static Pylon BuildPylon()
        {
            EnemyMaterials();
            var root = new GameObject("結界柱") { layer = Layers.Enemy }.transform;
            Part(root, "台座", new Vector3(0f, 0.3f, 0f), new Vector3(1.1f, 0.6f, 1.1f), plate, 0.6f);
            var crystal = Part(root, "結晶", new Vector3(0f, 1.5f, 0f), new Vector3(0.6f, 1.7f, 0.6f), coreGlow, 0.35f);
            var body = root.gameObject.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 1.2f, 0f);
            body.height = 2.5f;
            body.radius = 0.55f;
            root.gameObject.AddComponent<Hitbox>().zone = HitZone.Core;
            var pylon = root.gameObject.AddComponent<Pylon>();
            Set(pylon, ("crystal", crystal.GetComponent<Renderer>()));
            return SavePrefab(pylon, "結界柱");
        }
    }
}
