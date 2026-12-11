using System;
using UnityEngine;
using UnityEngine.AI;

namespace SabiNoHate
{
    /// <summary>敵「錆喰い」。EnemyBrain の判断に従って体を動かし、攻撃を当てる。</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class RustEater : MonoBehaviour, IDamageable
    {
        const float BodyRadius = 1.3f;

        [SerializeField] EnemyDefinition definition;
        [SerializeField] RustEaterBody body;
        [SerializeField] Transform eye;

        NavMeshAgent agent;
        PlayerCharacter target;
        Vector3 chargeDirection, slamVelocity;
        bool heard, hitWall, hitTarget;

        public EnemyBrain Brain { get; private set; }
        public EnemyDefinition Definition => definition;
        public float Health { get; private set; }
        public float HealthRatio => Health / definition.health;
        public bool Alive => Health > 0f;
        public event Action Died;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.speed = definition.chaseSpeed;
            Health = definition.health;
            Brain = new EnemyBrain(() => UnityEngine.Random.value);
            Brain.Changed += OnStateChanged;
            Brain.Struck += OnStruck;
        }

        void OnEnable() => Noise.Made += OnNoise;
        void OnDisable() => Noise.Made -= OnNoise;

        void OnNoise(Vector3 position, float radius)
        {
            if ((position - transform.position).sqrMagnitude < radius * radius) heard = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Time.timeScale <= 0f) return; // 開始前と一時停止中は動かない
            if (Alive)
            {
                target = NearestPlayer();
                var senses = new EnemySenses
                {
                    HasTarget = target != null,
                    CanSee = target != null && CanSee(target),
                    Heard = heard,
                    HitWall = hitWall,
                    HitTarget = hitTarget,
                    Distance = target != null ? FlatDistance(target.transform.position) : float.MaxValue,
                    HealthRatio = HealthRatio,
                };
                heard = hitWall = hitTarget = false;
                Brain.Tick(senses, dt);
                if (target != null) Move(dt);
            }
            else Brain.Tick(default, dt);
            body.Animate(Brain, agent.enabled ? agent.velocity.magnitude : 0f, dt);
        }

        /// <summary>生きているプレイヤーのうち、いちばん近い相手を狙う(協力プレイでも同じ)。</summary>
        PlayerCharacter NearestPlayer()
        {
            PlayerCharacter best = null;
            float bestDistance = float.MaxValue;
            foreach (var player in PlayerCharacter.All)
            {
                if (!player.Alive) continue;
                float distance = FlatDistance(player.transform.position);
                if (distance < bestDistance) { bestDistance = distance; best = player; }
            }
            return best;
        }

        bool CanSee(PlayerCharacter player)
        {
            Vector3 to = player.Chest - eye.position;
            if (to.magnitude > definition.sightRange) return false;
            if (Brain.State == EnemyState.Idle && Vector3.Angle(transform.forward, Flat(to)) > definition.sightAngle * 0.5f) return false;
            return !Physics.Linecast(eye.position, player.Chest, Layers.EnvironmentMask)
                || !Physics.Linecast(eye.position, player.Eye, Layers.EnvironmentMask);
        }

        void Move(float dt)
        {
            Vector3 toTarget = Flat(target.transform.position - transform.position);
            agent.isStopped = Brain.State != EnemyState.Chase;
            switch (Brain.State)
            {
                case EnemyState.Alert:
                    Turn(toTarget, 300f, dt);
                    break;
                case EnemyState.Chase:
                    agent.speed = definition.chaseSpeed * (Brain.Enraged ? 1.25f : 1f);
                    agent.SetDestination(target.transform.position);
                    if (toTarget.magnitude < 3.2f) { agent.isStopped = true; Turn(toTarget, 220f, dt); }
                    Separate(dt);
                    break;
                case EnemyState.Swipe:
                    if (Brain.StateTime < EnemyBrain.SwipeHitAt) Turn(toTarget, 160f, dt);
                    Separate(dt);
                    break;
                case EnemyState.ChargeWindup:
                    // 予備動作の終わり際には向きを固定する。ここで横に動けば避けられる
                    if (Brain.StateTime < Brain.ChargeWindupSeconds * 0.7f) Turn(toTarget, 260f, dt);
                    break;
                case EnemyState.Charge:
                    Charge(dt);
                    break;
                case EnemyState.SlamWindup:
                    Turn(toTarget, 260f, dt);
                    break;
                case EnemyState.Slam:
                    agent.Move(slamVelocity * dt);
                    break;
            }
        }

        void Charge(float dt)
        {
            Vector3 before = transform.position;
            float step = definition.chargeSpeed * dt;
            bool blocked = Physics.SphereCast(before + Vector3.up * 1.0f - chargeDirection * 0.5f, 0.7f, chargeDirection, out _, step + 1.7f, Layers.EnvironmentMask);
            if (!blocked) agent.Move(chargeDirection * step);
            // 何かに引っかかって進めないときも、ぶつかったとみなす
            bool stuck = Brain.StateTime > 0.1f && Flat(transform.position - before).magnitude < step * 0.3f;
            if (blocked || stuck)
            {
                hitWall = true;
                Fx.Burst(before + chargeDirection * 1.8f + Vector3.up, -chargeDirection, FxKind.Dust, 40);
                Sound.Play(Sound.Crash, before, 1f);
                PlayerCharacter.ShakeAll(before, 0.12f);
                return;
            }

            Vector3 toTarget = Flat(target.transform.position - transform.position);
            if (toTarget.magnitude < BodyRadius + 0.7f && Vector3.Angle(chargeDirection, toTarget) < 100f)
            {
                hitTarget = true;
                Hurt(target, definition.chargeDamage, chargeDirection * 11f + Vector3.up * 4f);
            }
        }

        void OnStateChanged(EnemyState state)
        {
            switch (state)
            {
                case EnemyState.Alert: Sound.Play(Sound.Roar, transform.position, 1f); break;
                case EnemyState.ChargeWindup: Sound.Play(Sound.ChargeUp, transform.position, 1f); break;
                case EnemyState.Charge: chargeDirection = transform.forward; break;
                case EnemyState.SlamWindup: Sound.Play(Sound.Growl, transform.position, 1f); break;
                case EnemyState.Slam:
                    Vector3 to = target != null ? Flat(target.transform.position - transform.position) : Vector3.zero;
                    slamVelocity = Vector3.ClampMagnitude(to, 11f) / EnemyBrain.SlamAirSeconds;
                    break;
                case EnemyState.Stunned: Sound.Play(Sound.Vent, transform.position, 1f); break;
                case EnemyState.Dead:
                    agent.enabled = false;
                    Sound.Play(Sound.Crash, transform.position, 1f);
                    break;
            }
        }

        void OnStruck(EnemyState attack)
        {
            if (attack == EnemyState.Swipe)
            {
                Sound.Play(Sound.Swing, transform.position, 1f);
                foreach (var player in PlayerCharacter.All)
                {
                    Vector3 to = Flat(player.transform.position - transform.position);
                    if (player.Alive && to.magnitude < 3.8f && Vector3.Angle(transform.forward, to) < 70f)
                        Hurt(player, definition.swipeDamage, to.normalized * 6f);
                }
                return;
            }

            Fx.Burst(transform.position + Vector3.up * 0.2f, Vector3.up, FxKind.Dust, 90);
            Sound.Play(Sound.Slam, transform.position, 1f);
            PlayerCharacter.ShakeAll(transform.position, 0.16f);
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                // 地面を伝わる衝撃なので、跳んでいれば当たらない
                if (!player.Alive || !player.Grounded || to.magnitude > definition.slamRadius) continue;
                float falloff = Mathf.Lerp(1f, 0.5f, to.magnitude / definition.slamRadius);
                Hurt(player, definition.slamDamage * falloff, to.normalized * 7f + Vector3.up * 4f);
            }
        }

        void Hurt(PlayerCharacter player, float damage, Vector3 push)
        {
            player.ApplyDamage(new DamageInfo(damage, player.Chest, push.normalized));
            player.Push(push);
        }

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (!Alive) return default;
            float multiplier = info.Zone != HitZone.Core ? definition.armorMultiplier
                : Brain.CoreOpen ? definition.openCoreMultiplier : definition.closedCoreMultiplier;
            float dealt = Mathf.Min(Health, info.Amount * multiplier);
            Health -= dealt;
            heard = true;
            bool killed = Health <= 0f;
            if (killed)
            {
                Health = 0f;
                Brain.Die();
                Died?.Invoke();
            }
            return new DamageResult(dealt, info.Zone == HitZone.Core, killed);
        }

        /// <summary>プレイヤーと体が重ならないように、やわらかく押し出す。</summary>
        void Separate(float dt)
        {
            foreach (var player in PlayerCharacter.All)
            {
                Vector3 to = Flat(player.transform.position - transform.position);
                float overlap = BodyRadius + 0.5f - to.magnitude;
                if (overlap > 0f) player.Nudge((to.sqrMagnitude > 0.01f ? to.normalized : transform.forward) * Mathf.Min(overlap, 8f * dt));
            }
        }

        void Turn(Vector3 direction, float degreesPerSecond, float dt)
        {
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * dt);
        }

        float FlatDistance(Vector3 position) => Flat(position - transform.position).magnitude;
        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
