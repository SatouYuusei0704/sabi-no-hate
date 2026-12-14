using UnityEngine;

namespace SabiNoHate.Tests
{
    /// <summary>
    /// 自動で戦う操作。敵の行動を見て避け、炉心を狙って撃つ。
    /// skill は「1つの攻撃に正しく反応できる確率」で、難しさの目安を測るのに使う。
    /// </summary>
    public sealed class Bot
    {
        readonly PlayerCharacter player;
        readonly Enemy enemy;
        readonly ArenaTests.ScriptedInput input;
        readonly float skill;
        /// <summary>離れすぎないようにする場所(闘技場や部屋の真ん中)と、その広さ。</summary>
        readonly Vector3 home;
        readonly float room;
        float side = 1f, stuck, sideWait, aimError, aimWait;
        bool react = true, dodged;
        readonly System.Collections.Generic.List<Transform> circles = new();
        Vector3 last;

        public Bot(PlayerCharacter player, Enemy enemy, ArenaTests.ScriptedInput input, float skill, Vector3 home = default, float room = 21f)
        {
            this.home = home; this.room = room;
            this.player = player; this.enemy = enemy; this.input = input; this.skill = skill;
            enemy.Brain.Changed += state =>
            {
                if (state != EnemyState.Windup) return;
                react = Random.value < skill;
                dodged = false;
            };
        }

        public void Think(float dt)
        {
            ref var c = ref input.Command;
            c.Sprint = c.Aim = c.Fire = c.Crouch = false;
            c.Move = Vector2.zero;
            if (player.Loadout.Offer != null) c.Number = 1;

            var brain = enemy.Brain;
            Vector3 to = enemy.transform.position - player.transform.position;
            to.y = 0f;
            float distance = to.magnitude - enemy.Definition.radius;

            // 狙う場所: 結界の柱 → 炉心 → 体
            Vector3 aim = enemy.transform.position + Vector3.up * enemy.Definition.radius;
            bool clear = false;
            if (enemy.Shielded)
            {
                float best = float.MaxValue;
                foreach (var p in enemy.Pylons)
                {
                    float d = (p.Center - player.Eye).magnitude;
                    if (d < best) { best = d; aim = p.Center; }
                }
                clear = Sees(aim, null);
            }
            else if (Sees(enemy.Body.Core.position, HitZone.Core)) { aim = enemy.Body.Core.position; clear = true; }
            else clear = Sees(aim, null);

            // 人のように、狙いは少しずれる
            if ((aimWait -= dt) <= 0f) { aimWait = 0.25f; aimError = Random.Range(-1f, 1f) * (1.2f - skill) * 2.2f; }
            Vector3 euler = Quaternion.LookRotation(aim - player.Eye).eulerAngles;
            c.Yaw = euler.y + aimError;
            c.Pitch = Mathf.DeltaAngle(0f, euler.x) + aimError * 0.4f;

            if ((sideWait -= dt) <= 0f) { sideWait = Random.Range(2f, 4f); side = -side; }
            stuck = (player.transform.position - last).magnitude < 1.2f * dt ? stuck + dt : 0f;
            last = player.transform.position;
            if (stuck > 0.4f) { side = -side; stuck = 0f; sideWait = 2f; }

            // 距離を保って横に動きながら撃つ。崩れている間は近づく
            bool open = brain.CoreOpen;
            c.Move = new Vector2(side, distance < 7f && !open ? -0.8f : distance > (open ? 5f : 13f) || !clear ? 0.9f : 0f);
            c.Aim = clear && distance > 4f;
            c.Fire = clear && !(enemy.Body.Hidden && skill < 0.9f);
            if (player.Ammo.Magazine == 0 || (!clear && player.Ammo.Magazine < player.Ammo.MagazineSize / 2)) c.Reload = true;
            if (player.Health < player.MaxHealth * 0.45f && player.Loadout.Medkits > 0 && distance > 5f && brain.State != EnemyState.Active) c.Heal = true;
            if (player.Healing) c.Move = new Vector2(side, -1f);

            if (react) Evade(ref c, brain, distance);
            AvoidGround(ref c, dt);
            ReturnToCenter(ref c);
        }

        void Evade(ref PlayerCommand c, EnemyBrain brain, float distance)
        {
            if (brain.State is not (EnemyState.Windup or EnemyState.Active)) return;
            bool active = brain.State == EnemyState.Active;
            float left = active ? 0f : brain.WindupSeconds - brain.StateTime;
            switch (brain.Move.kind)
            {
                case MoveKind.Swipe or MoveKind.BackKick:
                    if (distance < 6f && left < 0.12f) Dodge(ref c, new Vector2(0f, -1f));
                    else if (distance < 6f) c.Move = new Vector2(side * 0.3f, -1f);
                    break;
                case MoveKind.Charge or MoveKind.Pounce:
                    c.Move = new Vector2(side, 0f);
                    if (active && distance < 7f) Dodge(ref c, c.Move);
                    break;
                case MoveKind.Slam:
                    if (active && brain.Move.active - brain.StateTime < 0.15f && distance < 5f) Dodge(ref c, new Vector2(side, -0.5f));
                    else if (active) c.Move = new Vector2(side, -1f);
                    break;
                case MoveKind.Beam:
                    c.Crouch = left < 0.3f;
                    break;
                case MoveKind.Volley:
                    c.Move = new Vector2(side, 0f);
                    break;
                case MoveKind.Nova:
                    Vector3 best = default;
                    float cost = float.MaxValue, eye = 3f;
                    for (int i = 0; i < 24; i++)
                        for (float r = 2f; r < 16f; r += 2f)
                        {
                            Vector3 p = player.transform.position + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * r;
                            if (r > cost || Physics.CheckSphere(p + Vector3.up, 0.5f, Layers.EnvironmentMask)) continue;
                            Vector3 from = enemy.transform.position + Vector3.up * eye;
                            if (!Physics.Linecast(from, p + Vector3.up * 1.7f, Layers.EnvironmentMask) || !Physics.Linecast(from, p + Vector3.up * 0.9f, Layers.EnvironmentMask)) continue;
                            cost = r;
                            best = p;
                        }
                    bool hidden = Physics.Linecast(enemy.transform.position + Vector3.up * eye, player.Eye, Layers.EnvironmentMask);
                    if (cost < 100f && !hidden) { Toward(ref c, best); c.Aim = c.Fire = false; }
                    else if (hidden) c.Move = Vector2.zero;
                    break;
            }
        }

        void AvoidGround(ref PlayerCommand c, float dt)
        {
            foreach (var wave in Object.FindObjectsByType<Shockwave>(FindObjectsSortMode.None))
            {
                float gap = Flat(player.transform.position - wave.transform.position).magnitude - wave.transform.localScale.x;
                if (react && gap is > 0f and < 2.6f) c.Jump = true;
            }
            if (!react) return;
            circles.Clear();
            foreach (var blast in Object.FindObjectsByType<Blast>(FindObjectsSortMode.None)) circles.Add(blast.transform);
            foreach (var pool in Object.FindObjectsByType<Pool>(FindObjectsSortMode.None)) circles.Add(pool.transform);
            Vector3 here = player.transform.position;
            if (Danger(here) == 0f) return;
            // 12方向のうち、危ない円がいちばん少ない方へ逃げる
            Vector3 best = here;
            float least = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                if (Physics.Raycast(here + Vector3.up * 0.6f, way, 4f, Layers.EnvironmentMask)) continue;
                float danger = Danger(here + way * 4f) * 2f + Danger(here + way * 2f);
                if (danger < least) { least = danger; best = here + way * 4f; }
            }
            Toward(ref c, best);
            foreach (var circle in circles)
                if (circle.childCount > 0 && circle.GetChild(0).localScale.x > 0.75f && Flat(here - circle.position).magnitude < circle.localScale.x) c.Dodge = true;
        }

        float Danger(Vector3 at)
        {
            float sum = 0f;
            foreach (var circle in circles) sum += Mathf.Max(0f, circle.localScale.x + 0.6f - Flat(at - circle.position).magnitude);
            return sum;
        }

        void ReturnToCenter(ref PlayerCommand c)
        {
            if (Flat(player.transform.position - home).magnitude > room) Toward(ref c, home);
        }

        void Toward(ref PlayerCommand c, Vector3 point)
        {
            Vector3 local = Quaternion.Euler(0f, -c.Yaw, 0f) * Flat(point - player.transform.position).normalized;
            c.Move = new Vector2(local.x, local.z);
        }

        void Dodge(ref PlayerCommand c, Vector2 move)
        {
            if (dodged || player.Dodges == 0) return;
            dodged = true;
            c.Move = move;
            c.Dodge = true;
        }

        bool Sees(Vector3 point, HitZone? zone)
        {
            Vector3 eye = player.Eye;
            if (!Physics.Raycast(eye, point - eye, out var hit, 80f, Layers.ShotMask)) return false;
            return hit.collider.TryGetComponent(out Hitbox box) && (zone == null || box.zone == zone);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
