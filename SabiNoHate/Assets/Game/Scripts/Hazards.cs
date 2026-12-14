using System.Collections.Generic;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>地面に予告の円を出し、時間が来たら爆発する。</summary>
    public sealed class Blast : MonoBehaviour
    {
        float radius, delay, damage, time;
        Element element;
        bool leavesPool;
        Transform fill;

        public static void Create(Vector3 ground, float radius, float delay, float damage, Element element, bool leavesPool = false)
        {
            var color = Elements.Color(element);
            var root = Shapes.Spawn("爆発の予告", Shapes.Disc, Shapes.Paint(new Color(color.r, color.g, color.b, 0.22f), false), ground + Vector3.up * 0.06f, new Vector3(radius, 1f, radius));
            var blast = root.gameObject.AddComponent<Blast>();
            blast.radius = radius; blast.delay = delay; blast.damage = damage; blast.element = element; blast.leavesPool = leavesPool;
            blast.fill = Shapes.Spawn("残り時間", Shapes.Disc, Shapes.Paint(new Color(color.r, color.g, color.b, 0.5f), false), ground + Vector3.up * 0.09f, Vector3.zero);
            blast.fill.SetParent(root, true);
            Shapes.Spawn("縁", Shapes.Ring, Shapes.Paint(new Color(color.r, color.g, color.b, 0.75f), false), ground, new Vector3(radius, 0.25f, radius)).SetParent(root, true);
        }

        void Update()
        {
            time += Time.deltaTime;
            float grown = Mathf.Clamp01(time / delay);
            fill.localScale = new Vector3(grown, 1f, grown);
            if (time < delay) return;

            Vector3 center = transform.position;
            Fx.Burst(center, Vector3.up, FxKind.Dust, 26);
            Fx.Burst(center, Vector3.up, FxKind.Core, 18);
            Sound.Play(Sound.Explosion, center, 0.9f);
            PlayerCharacter.ShakeAll(center, 0.08f);
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = player.transform.position - center;
                if (Mathf.Abs(to.y) < 2.5f && new Vector2(to.x, to.z).magnitude < radius + 0.2f)
                    player.TakeHit(damage, new Vector3(to.x, 0f, to.z).normalized * 6f + Vector3.up * 3f, element);
            }
            if (leavesPool) Pool.Create(center, radius * 0.8f, 6f, damage * 0.35f, element);
            Destroy(gameObject);
        }
    }

    /// <summary>地面を広がる衝撃波。跳ぶか、回避で抜けられる。</summary>
    public sealed class Shockwave : MonoBehaviour
    {
        const float Speed = 13f;
        readonly HashSet<PlayerCharacter> passed = new();
        float radius, maxRadius, damage, wait;
        Element element;

        public static void Create(Vector3 ground, float from, float maxRadius, float damage, Element element, float wait = 0f)
        {
            var color = Elements.Color(element);
            var wave = Shapes.Spawn("衝撃波", Shapes.Ring, Shapes.Paint(new Color(color.r, color.g, color.b, 0.6f), false), ground, new Vector3(0.01f, 0.01f, 0.01f)).gameObject.AddComponent<Shockwave>();
            wave.radius = from; wave.maxRadius = maxRadius; wave.damage = damage; wave.element = element; wave.wait = wait;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if ((wait -= dt) > 0f) return;
            float before = radius;
            radius += Speed * dt;
            transform.localScale = new Vector3(radius, 0.75f * (1f - radius / maxRadius * 0.6f), radius);
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = player.transform.position - transform.position;
                float distance = new Vector2(to.x, to.z).magnitude;
                if (distance < before - 0.5f || distance > radius + 0.3f || to.y > 0.45f || !player.Grounded || !passed.Add(player)) continue;
                player.TakeHit(damage, new Vector3(to.x, 0f, to.z).normalized * 6f + Vector3.up * 4f, element);
            }
            if (radius >= maxRadius) Destroy(gameObject);
        }
    }

    /// <summary>敵が飛ばす弾。山なりに飛ぶものは、落ちた場所に溜まりを残す。</summary>
    public sealed class Projectile : MonoBehaviour
    {
        Vector3 velocity;
        float damage, gravity, left = 6f, size;
        Element element;

        public static void Straight(Vector3 from, Vector3 velocity, float damage, Element element) => Create(from, velocity, 0f, 0.16f, damage, element);

        public static void Lob(Vector3 from, Vector3 to, float seconds, float damage, Element element)
        {
            const float g = 14f;
            Vector3 velocity = (to - from) / seconds + Vector3.up * (g * seconds * 0.5f);
            Create(from, velocity, g, 0.34f, damage, element);
        }

        static void Create(Vector3 from, Vector3 velocity, float gravity, float size, float damage, Element element)
        {
            var shot = Shapes.Spawn("敵の弾", Shapes.Ball, Shapes.Paint(Elements.Color(element) * 2.2f, true), from, Vector3.one * size).gameObject.AddComponent<Projectile>();
            shot.velocity = velocity; shot.gravity = gravity; shot.size = size; shot.damage = damage; shot.element = element;
            if (gravity <= 0f) shot.transform.localScale = new Vector3(size, size, size * 4f);
            shot.transform.forward = velocity;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            velocity += Vector3.down * (gravity * dt);
            Vector3 from = transform.position, step = velocity * dt;
            foreach (var player in PlayerCharacter.All)
            {
                if (!player.Alive || !player.Near(from, from + step, size + 0.12f)) continue;
                player.TakeHit(damage, velocity.normalized * 4f, element);
                End(from, gravity > 0f);
                return;
            }
            if (Physics.Raycast(from, step, out var hit, step.magnitude + 0.02f, Layers.EnvironmentMask)) { End(hit.point, gravity > 0f); return; }
            transform.position = from + step;
            if ((left -= dt) <= 0f || transform.position.y < -2f) Destroy(gameObject);
        }

        void End(Vector3 at, bool pool)
        {
            Fx.Burst(at, Vector3.up, FxKind.Spark, 8);
            if (pool && at.y < 0.6f) Pool.Create(new Vector3(at.x, 0f, at.z), 1.9f, 6f, damage * 0.4f, element);
            Destroy(gameObject);
        }
    }

    /// <summary>踏んでいる間、少しずつ体力が減る溜まり。</summary>
    public sealed class Pool : MonoBehaviour
    {
        float radius, left, damagePerSecond, tick;
        Element element;

        public static void Create(Vector3 ground, float radius, float seconds, float damagePerSecond, Element element)
        {
            var color = Elements.Color(element);
            var pool = Shapes.Spawn("溜まり", Shapes.Disc, Shapes.Paint(new Color(color.r * 0.8f, color.g * 0.8f, color.b * 0.8f, 0.42f), false), ground + Vector3.up * 0.04f, new Vector3(radius, 1f, radius)).gameObject.AddComponent<Pool>();
            pool.radius = radius; pool.left = seconds; pool.damagePerSecond = damagePerSecond; pool.element = element;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            left -= dt;
            float size = radius * Mathf.Clamp01(left * 2f);
            transform.localScale = new Vector3(size, 1f, size);
            if (left <= 0f) { Destroy(gameObject); return; }
            if ((tick -= dt) > 0f) return;
            tick = 0.5f;
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = player.transform.position - transform.position;
                if (player.Grounded && new Vector2(to.x, to.z).magnitude < radius) player.Drain(damagePerSecond * 0.5f * Difficulty.Current.AttackScale);
            }
        }
    }
}
