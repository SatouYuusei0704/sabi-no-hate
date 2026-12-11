using System;

namespace SabiNoHate
{
    /// <summary>武器の特殊効果や強化で変わる能力。</summary>
    public enum Stat
    {
        Damage, WeakDamage, MaxHealth, Magazine, ReloadSpeed, FireRate, Stagger, LifeOnWeak, MoveSpeed,
        Dodges, Buildup, LowHealthDamage, AfterDodgeDamage, Scrap, Guard, Explosive, Revive, Medkits,
    }

    public readonly struct Modifier
    {
        public readonly Stat Stat;
        public readonly float Amount;
        public Modifier(Stat stat, float amount) { Stat = stat; Amount = amount; }

        string Percent => $"+{Math.Round(Amount * 100f)}%";

        public string Text => Stat switch
        {
            Stat.Damage => $"攻撃力 {Percent}",
            Stat.WeakDamage => $"弱点への攻撃力 {Percent}",
            Stat.MaxHealth => $"最大体力 +{Amount:0}",
            Stat.Magazine => $"弾倉の弾数 {Percent}",
            Stat.ReloadSpeed => $"リロード速度 {Percent}",
            Stat.FireRate => $"連射速度 {Percent}",
            Stat.Stagger => $"体勢を崩す力 {Percent}",
            Stat.LifeOnWeak => $"弱点に当てると体力 +{Amount:0.#}",
            Stat.MoveSpeed => $"移動速度 {Percent}",
            Stat.Dodges => $"回避の回数 +{Amount:0}",
            Stat.Buildup => $"属性のたまりやすさ {Percent}",
            Stat.LowHealthDamage => $"体力が半分以下のとき攻撃力 {Percent}",
            Stat.AfterDodgeDamage => $"回避した後の3秒間、攻撃力 {Percent}",
            Stat.Scrap => $"手に入る錆片 {Percent}",
            Stat.Guard => $"受けるダメージ -{Math.Round(Amount * 100f)}%",
            Stat.Explosive => $"8発命中するごとに爆発(威力 {Amount:0})",
            Stat.Revive => "一度だけ、倒れてもその場で立ち上がる",
            Stat.Medkits => $"回復薬の上限 +{Amount:0}",
            _ => Stat.ToString(),
        };
    }

    /// <summary>能力の合計。武器と強化の効果を足し合わせて使う。</summary>
    public sealed class StatBlock
    {
        readonly float[] values = new float[Enum.GetValues(typeof(Stat)).Length];
        public float this[Stat stat] => values[(int)stat];
        public void Clear() => Array.Clear(values, 0, values.Length);
        public void Add(in Modifier modifier) => values[(int)modifier.Stat] += modifier.Amount;
    }
}
