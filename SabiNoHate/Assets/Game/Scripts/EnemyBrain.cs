using System;

namespace SabiNoHate
{
    public enum EnemyState { Idle, Alert, Chase, Swipe, ChargeWindup, Charge, SlamWindup, Slam, Recover, Stunned, Dead }

    /// <summary>敵が今わかっていること。</summary>
    public struct EnemySenses
    {
        public bool HasTarget, CanSee, Heard, HitWall, HitTarget;
        public float Distance, HealthRatio;
    }

    /// <summary>
    /// 「錆喰い」の判断だけを受け持つ。
    /// 突進を壁にぶつけさせると大きな隙(Stunned)、叩きつけの後は小さな隙(Recover)ができ、
    /// どちらの間も背中の炉心が開く。
    /// </summary>
    public sealed class EnemyBrain
    {
        public const float AlertSeconds = 0.7f, SwipeSeconds = 0.95f, SwipeHitAt = 0.42f, ChargeMaxSeconds = 2.2f,
            SlamAirSeconds = 0.75f, StunSeconds = 3.4f, RecoverSeconds = 1.7f;

        readonly Func<float> random;
        float attackCooldown, chargeCooldown, slamCooldown;
        bool struck;

        public EnemyState State { get; private set; } = EnemyState.Idle;
        public float StateTime { get; private set; }
        /// <summary>体力が半分を切ると怒り、予備動作と攻撃の間隔が短くなる。</summary>
        public bool Enraged { get; private set; }
        public bool CoreOpen => State is EnemyState.Stunned or EnemyState.Recover;
        public float ChargeWindupSeconds => Enraged ? 0.7f : 0.95f;
        public float SlamWindupSeconds => Enraged ? 0.5f : 0.65f;

        public event Action<EnemyState> Changed;
        /// <summary>なぎ払い・叩きつけの攻撃判定が出る瞬間。</summary>
        public event Action<EnemyState> Struck;

        public EnemyBrain(Func<float> random) => this.random = random;

        public void Die() => Enter(EnemyState.Dead);

        public void Tick(in EnemySenses senses, float dt)
        {
            if (State == EnemyState.Dead) return;
            StateTime += dt;
            attackCooldown -= dt;
            chargeCooldown -= dt;
            slamCooldown -= dt;
            if (senses.HealthRatio <= 0.5f) Enraged = true;

            if (!senses.HasTarget)
            {
                if (State != EnemyState.Idle) Enter(EnemyState.Idle);
                return;
            }

            switch (State)
            {
                case EnemyState.Idle:
                    if (senses.CanSee || senses.Heard) Enter(EnemyState.Alert);
                    break;
                case EnemyState.Alert:
                    if (StateTime >= AlertSeconds) Enter(EnemyState.Chase);
                    break;
                case EnemyState.Chase:
                    ChooseAttack(senses);
                    break;
                case EnemyState.Swipe:
                    if (!struck && StateTime >= SwipeHitAt) Strike();
                    if (StateTime >= SwipeSeconds) EndAttack(Enraged ? 0.35f : 0.7f);
                    break;
                case EnemyState.ChargeWindup:
                    if (StateTime >= ChargeWindupSeconds) Enter(EnemyState.Charge);
                    break;
                case EnemyState.Charge:
                    if (senses.HitWall) Enter(EnemyState.Stunned);
                    else if (senses.HitTarget || StateTime >= ChargeMaxSeconds) EndAttack(1f);
                    break;
                case EnemyState.SlamWindup:
                    if (StateTime >= SlamWindupSeconds) Enter(EnemyState.Slam);
                    break;
                case EnemyState.Slam:
                    if (StateTime < SlamAirSeconds) break;
                    Strike();
                    Enter(EnemyState.Recover);
                    break;
                case EnemyState.Recover:
                    if (StateTime >= RecoverSeconds) EndAttack(0.3f);
                    break;
                case EnemyState.Stunned:
                    if (StateTime >= StunSeconds) EndAttack(0.4f);
                    break;
            }
        }

        void ChooseAttack(in EnemySenses senses)
        {
            if (attackCooldown > 0f || !senses.CanSee) return;
            if (senses.Distance < 3.4f) { Enter(EnemyState.Swipe); return; }

            bool canCharge = chargeCooldown <= 0f && senses.Distance is > 6f and < 28f;
            bool canSlam = slamCooldown <= 0f && senses.Distance is > 4f and < 12f;
            if (canCharge && (!canSlam || random() < 0.6f))
            {
                chargeCooldown = Enraged ? 4f : 6f;
                Enter(EnemyState.ChargeWindup);
            }
            else if (canSlam)
            {
                slamCooldown = Enraged ? 5f : 7.5f;
                Enter(EnemyState.SlamWindup);
            }
        }

        void Strike()
        {
            struck = true;
            Struck?.Invoke(State);
        }

        void EndAttack(float cooldown)
        {
            attackCooldown = cooldown;
            Enter(EnemyState.Chase);
        }

        void Enter(EnemyState next)
        {
            State = next;
            StateTime = 0f;
            struck = false;
            Changed?.Invoke(next);
        }
    }
}
