using System;
using System.Collections.Generic;

namespace SabiNoHate
{
    public enum EnemyState { Idle, Alert, Chase, Windup, Active, Recover, Stunned, Dead }

    /// <summary>敵が今わかっていること。</summary>
    public struct EnemySenses
    {
        public bool HasTarget, CanSee, Heard, Behind, HitWall, MoveDone;
        /// <summary>相手が持ち場から離れすぎた。追うのをやめて戻る。</summary>
        public bool TooFar;
        public float Distance, HealthRatio;
    }

    /// <summary>
    /// 敵の判断だけを受け持つ。どの敵も同じ仕組みで動き、違いは行動の組み合わせ(MoveSpec)で作る。
    /// 予備動作 → 攻撃 →(続けて次の攻撃)→ 隙、の順に進む。
    /// </summary>
    public sealed class EnemyBrain
    {
        public const float AlertSeconds = 0.6f;

        readonly EnemyDefinition definition;
        readonly Func<float> random;
        readonly float[] cooldowns;
        readonly Queue<MoveSpec> forced = new();
        float rest, unseen;
        int combo;
        bool opened;

        public EnemyState State { get; private set; } = EnemyState.Idle;
        public float StateTime { get; private set; }
        public MoveSpec Move { get; private set; }
        public int Phase { get; private set; }
        /// <summary>攻撃の激しさ(1 がふつう)。大きいほど次の攻撃までが短い。</summary>
        public float Pace { get; set; } = 1f;
        public float WindupSeconds { get; private set; }
        public float StunSeconds { get; private set; }
        public bool CoreOpen => State == EnemyState.Stunned || (State == EnemyState.Recover && Move.opensCore);

        public event Action<EnemyState> Changed;
        /// <summary>攻撃が終わった瞬間(跳びかかりの着地など)。途中で崩されたときは呼ばれない。</summary>
        public event Action<MoveSpec> Finished;
        public event Action<int> PhaseChanged;

        public EnemyBrain(EnemyDefinition definition, Func<float> random)
        {
            this.definition = definition;
            this.random = random;
            cooldowns = new float[definition.moves.Length];
        }

        public void Die() => Enter(EnemyState.Dead);

        public void Stun(float seconds)
        {
            if (State == EnemyState.Dead) return;
            StunSeconds = seconds;
            Enter(EnemyState.Stunned);
        }

        public void Tick(in EnemySenses senses, float dt)
        {
            StateTime += dt;
            if (State == EnemyState.Dead) return;
            rest -= dt * Pace;
            for (int i = 0; i < cooldowns.Length; i++) cooldowns[i] -= dt * Pace;
            unseen = senses.CanSee ? 0f : unseen + dt;

            if (!senses.HasTarget || (senses.TooFar && State is EnemyState.Alert or EnemyState.Chase))
            {
                if (State != EnemyState.Idle) Enter(EnemyState.Idle);
                return;
            }

            while (Phase < definition.phaseAt.Length && senses.HealthRatio <= definition.phaseAt[Phase])
            {
                Phase++;
                Force(Phase);
                PhaseChanged?.Invoke(Phase);
            }

            switch (State)
            {
                case EnemyState.Idle:
                    if (!senses.TooFar && (senses.CanSee || senses.Heard)) Enter(EnemyState.Alert);
                    break;
                case EnemyState.Alert:
                    if (StateTime < AlertSeconds) break;
                    if (!opened) { opened = true; Force(0); }
                    Enter(EnemyState.Chase);
                    break;
                case EnemyState.Chase:
                    Choose(senses);
                    break;
                case EnemyState.Windup:
                    if (StateTime >= WindupSeconds) Enter(EnemyState.Active);
                    break;
                case EnemyState.Active:
                    if (senses.HitWall) Stun(definition.stunSeconds);
                    else if (senses.MoveDone || StateTime >= Move.active) Finish(senses);
                    break;
                case EnemyState.Recover:
                    if (StateTime < Move.recover) break;
                    rest = definition.rest * (Phase > 0 ? 0.6f : 1f);
                    Enter(EnemyState.Chase);
                    break;
                case EnemyState.Stunned:
                    if (StateTime < StunSeconds) break;
                    rest = 0.2f;
                    Enter(EnemyState.Chase);
                    break;
            }
        }

        void Force(int phase)
        {
            foreach (var move in definition.moves) if (move.onPhase == phase) forced.Enqueue(move);
        }

        void Choose(in EnemySenses senses)
        {
            if (forced.Count > 0) { combo = 0; Begin(forced.Dequeue(), 1f); return; }
            if (rest > 0f) return;

            float total = 0f;
            for (int i = 0; i < cooldowns.Length; i++) total += Usable(i, senses) ? definition.moves[i].weight : 0f;
            if (total <= 0f) return;
            float pick = random() * total;
            MoveSpec chosen = null;
            for (int i = 0; i < cooldowns.Length; i++)
            {
                if (!Usable(i, senses)) continue;
                chosen = definition.moves[i];
                pick -= chosen.weight;
                if (pick < 0f) break;
            }
            combo = 0;
            // 段階が進むと予備動作が短くなる。避けられなくならないように、短くするのは2割までにする
            Begin(chosen, Phase > 0 ? 0.8f : 1f);
        }

        bool Usable(int i, in EnemySenses senses)
        {
            var move = definition.moves[i];
            return move.weight > 0f && cooldowns[i] <= 0f && Phase >= move.phase
                && senses.Distance >= move.minRange && senses.Distance <= move.maxRange
                && (!move.behind || senses.Behind) && (senses.CanSee || (move.blind && unseen < 8f));
        }

        void Begin(MoveSpec move, float tempo)
        {
            Move = move;
            cooldowns[Array.IndexOf(definition.moves, move)] = move.cooldown * (Phase > 0 ? 0.75f : 1f);
            // 避けられなくならないように、予備動作を縮めるのは 1.2 倍の速さまで。隠れる時間が要る大技は縮めない
            bool special = move.onPhase >= 0;
            WindupSeconds = move.windup * (special ? 1f : tempo) / Math.Min(Pace, special ? 1f : 1.2f);
            Enter(EnemyState.Windup);
        }

        void Finish(in EnemySenses senses)
        {
            var done = Move;
            Finished?.Invoke(done);
            if (State != EnemyState.Active) return; // 終わった瞬間に倒れたとき
            if (done.followChance > 0f && combo < definition.maxCombo - 1 + Phase && random() < done.followChance)
            {
                foreach (var next in definition.moves)
                {
                    if (next.kind != done.followUp || Phase < next.phase || senses.Distance > next.maxRange * 1.4f) continue;
                    combo++;
                    Begin(next, 0.7f);
                    return;
                }
            }
            Enter(EnemyState.Recover);
        }

        void Enter(EnemyState next)
        {
            State = next;
            StateTime = 0f;
            Changed?.Invoke(next);
        }
    }
}
