using System;
using System.Collections.Generic;

namespace SabiNoHate
{
    /// <summary>1回の遠征で集めたもの。武器2つ・強化・レベル・錆片・回復薬。</summary>
    public sealed class Loadout
    {
        public const int MaxLevel = 12;
        public const float ScavengeSeconds = 5f;
        float dry;
        const int BaseMedkits = 3;

        readonly WeaponItem[] weapons = new WeaponItem[2];
        readonly List<Power> powers = new();
        readonly Queue<Power[]> offers = new();
        bool reviveUsed;

        public StatBlock Stats { get; } = new();
        public IReadOnlyList<WeaponItem> Weapons => weapons;
        public IReadOnlyList<Power> Powers => powers;
        public int Active { get; private set; }
        public WeaponItem Weapon => weapons[Active];
        public int Level { get; private set; } = 1;
        public int Scrap { get; private set; }
        public int Medkits { get; private set; } = BaseMedkits;
        public int MaxMedkits => BaseMedkits + (int)Stats[Stat.Medkits];
        public float MaxHealth => 100f + 12f * (Level - 1) + Stats[Stat.MaxHealth];
        public float LevelDamage => 1f + 0.08f * (Level - 1);
        public int LevelCost => 150 + 100 * (Level - 1);
        public bool CanLevelUp => Level < MaxLevel && Scrap >= LevelCost;
        /// <summary>選ぶのを待っている強化。なければ null。</summary>
        public Power[] Offer => offers.Count > 0 ? offers.Peek() : null;

        public event Action Changed;

        public Loadout(WeaponItem first)
        {
            weapons[0] = first;
            Recalculate();
        }

        /// <summary>空きがあれば入れて持ち替え、なければ今の武器と入れ替える。外した武器を返す。</summary>
        public WeaponItem Equip(WeaponItem item)
        {
            int slot = weapons[1 - Active] == null ? 1 - Active : Active;
            var old = weapons[slot];
            weapons[slot] = item;
            Active = slot;
            Recalculate();
            return old;
        }

        public bool Select(int slot)
        {
            if (slot < 0 || slot >= weapons.Length || slot == Active || weapons[slot] == null) return false;
            Weapon.Ammo.CancelReload();
            Active = slot;
            return true;
        }

        public void AddOffer(Power[] offer) => offers.Enqueue(offer);

        public bool Choose(int index)
        {
            if (Offer == null || index < 0 || index >= Offer.Length) return false;
            powers.Add(offers.Dequeue()[index]);
            Recalculate();
            return true;
        }

        public int AddScrap(int amount)
        {
            amount = (int)Math.Round(amount * (1f + Stats[Stat.Scrap]));
            Scrap += amount;
            return amount;
        }

        public bool LevelUp()
        {
            if (!CanLevelUp) return false;
            Scrap -= LevelCost;
            Level++;
            Recalculate();
            return true;
        }

        /// <summary>倒れたとき。レベルが1つ下がり、錆片の半分を落とす。</summary>
        public int Fall()
        {
            int lost = Scrap / 2;
            Scrap -= lost;
            Level = Math.Max(1, Level - 1);
            Recalculate();
            return lost;
        }

        public bool UseRevive()
        {
            if (reviveUsed || Stats[Stat.Revive] <= 0f) return false;
            return reviveUsed = true;
        }

        public bool UseMedkit()
        {
            if (Medkits <= 0) return false;
            Medkits--;
            return true;
        }

        public void RefillMedkits() => Medkits = Math.Max(Medkits, MaxMedkits);
        public bool AddMedkit()
        {
            if (Medkits >= MaxMedkits) return false;
            Medkits++;
            return true;
        }

        public void AddAmmo(float magazines)
        {
            foreach (var w in weapons) w?.Ammo.AddReserve((int)Math.Ceiling(w.Definition.magazine * magazines));
        }

        /// <summary>弾がまったくないまま時間がたつと、1弾倉だけ戻る。弾切れで勝ち目がなくなるのを防ぐ。戻ったら true。</summary>
        public bool Scavenge(float seconds)
        {
            foreach (var w in weapons) if (w != null && w.Ammo.Magazine + w.Ammo.Reserve > 0) { dry = 0f; return false; }
            dry += seconds;
            if (dry < ScavengeSeconds) return false;
            dry = 0f;
            Weapon.Ammo.AddReserve(Weapon.Ammo.MagazineSize);
            return true;
        }

        /// <summary>特殊効果は、手に持っていない方の武器の分も効く。</summary>
        void Recalculate()
        {
            int medkits = MaxMedkits;
            Stats.Clear();
            foreach (var w in weapons) if (w != null) foreach (var m in w.Affixes) Stats.Add(m);
            foreach (var p in powers) foreach (var m in p.Modifiers) Stats.Add(m);
            foreach (var w in weapons)
                w?.Ammo.Tune((int)Math.Round(w.Definition.magazine * (1f + Stats[Stat.Magazine])), 1f + Stats[Stat.FireRate], 1f + Stats[Stat.ReloadSpeed]);
            Medkits += Math.Max(0, MaxMedkits - medkits);
            Changed?.Invoke();
        }
    }
}
