using System;
using System.Collections.Generic;
using UnityEngine;

namespace SabiNoHate
{
    public enum Rarity { Common, Fine, Rare, Legendary }

    public static class Rarities
    {
        public static string Name(Rarity r) => r switch { Rarity.Fine => "上質", Rarity.Rare => "希少", Rarity.Legendary => "伝説", _ => "並" };
        public static float DamageScale(Rarity r) => r switch { Rarity.Fine => 1.2f, Rarity.Rare => 1.45f, Rarity.Legendary => 1.8f, _ => 1f };
        public static Color Color(Rarity r) => r switch
        {
            Rarity.Fine => new Color(0.35f, 0.62f, 1f),
            Rarity.Rare => new Color(0.76f, 0.4f, 1f),
            Rarity.Legendary => new Color(1f, 0.66f, 0.12f),
            _ => new Color(0.8f, 0.78f, 0.72f),
        };
    }

    /// <summary>手に入れた武器1つ分。同じ種類でも、希少度・属性・特殊効果が違う。</summary>
    public sealed class WeaponItem
    {
        public readonly WeaponDefinition Definition;
        public readonly Rarity Rarity;
        public readonly Element Element;
        public readonly Modifier[] Affixes;
        public readonly WeaponState Ammo;

        public WeaponItem(WeaponDefinition definition, Rarity rarity, Element element, params Modifier[] affixes)
        {
            Definition = definition; Rarity = rarity; Element = element; Affixes = affixes;
            Ammo = new WeaponState(definition.magazine, definition.reserve, definition.roundsPerMinute, definition.reloadSeconds);
        }

        public float Damage => Definition.damage * Rarities.DamageScale(Rarity);
        public float DamagePerSecond => Damage * Definition.pellets * Definition.roundsPerMinute / 60f;
        public string Name => (Element == Element.None ? "" : Elements.Name(Element) + "の") + Definition.displayName;
    }

    /// <summary>何が出るかの抽選。乱数は外から渡すので、テストで結果を固定できる。</summary>
    public static class LootRoller
    {
        static readonly Modifier[] affixPool =
        {
            new(Stat.Damage, 0.1f), new(Stat.WeakDamage, 0.18f), new(Stat.MaxHealth, 20f), new(Stat.Magazine, 0.25f), new(Stat.ReloadSpeed, 0.25f),
            new(Stat.FireRate, 0.1f), new(Stat.Stagger, 0.25f), new(Stat.LifeOnWeak, 0.6f), new(Stat.MoveSpeed, 0.06f), new(Stat.Buildup, 0.3f),
            new(Stat.LowHealthDamage, 0.22f), new(Stat.AfterDodgeDamage, 0.2f), new(Stat.Scrap, 0.2f), new(Stat.Guard, 0.07f), new(Stat.Explosive, 40f),
        };

        /// <param name="luck">0 が最初。守護者を倒すほど上がり、良い物が出やすくなる。</param>
        public static Rarity RollRarity(float luck, Rarity minimum, Func<float> random)
        {
            float legendary = 0.02f + 0.1f * luck, rare = 0.12f + 0.22f * luck, fine = 0.36f + 0.1f * luck, roll = random();
            var rarity = roll < legendary ? Rarity.Legendary : roll < legendary + rare ? Rarity.Rare : roll < legendary + rare + fine ? Rarity.Fine : Rarity.Common;
            return rarity < minimum ? minimum : rarity;
        }

        public static WeaponItem RollWeapon(IReadOnlyList<WeaponDefinition> definitions, float luck, Rarity minimum, Func<float> random)
        {
            var rarity = RollRarity(luck, minimum, random);
            var definition = definitions[Index(definitions.Count, random)];
            float elementChance = 0.4f + 0.2f * (int)rarity;
            var element = random() < elementChance ? Elements.Real[Index(Elements.Real.Length, random)] : Element.None;

            // 希少度が高いほど、効果の数も量も増える
            var pool = new List<Modifier>(affixPool);
            var affixes = new Modifier[(int)rarity];
            for (int i = 0; i < affixes.Length; i++)
            {
                int pick = Index(pool.Count, random);
                affixes[i] = new Modifier(pool[pick].Stat, pool[pick].Amount * (1f + 0.15f * ((int)rarity - 1)));
                pool.RemoveAt(pick);
            }
            return new WeaponItem(definition, rarity, element, affixes);
        }

        public static int Index(int count, Func<float> random) => Math.Min(count - 1, (int)(random() * count));
    }

    /// <summary>守護者を倒したときに、3つの中から1つ選ぶ強化。</summary>
    public sealed class Power
    {
        public readonly string Name;
        public readonly Modifier[] Modifiers;
        Power(string name, params Modifier[] modifiers) { Name = name; Modifiers = modifiers; }

        public string Text => string.Join("\n", Array.ConvertAll(Modifiers, m => m.Text));

        public static readonly Power[] All =
        {
            new("炉心穿ち", new Modifier(Stat.WeakDamage, 0.3f)),
            new("鉄の心臓", new Modifier(Stat.MaxHealth, 45f)),
            new("過充填", new Modifier(Stat.Magazine, 0.5f), new Modifier(Stat.FireRate, 0.08f)),
            new("早業", new Modifier(Stat.ReloadSpeed, 0.45f)),
            new("崩し手", new Modifier(Stat.Stagger, 0.45f)),
            new("錆すすり", new Modifier(Stat.LifeOnWeak, 1.2f)),
            new("風走り", new Modifier(Stat.MoveSpeed, 0.1f), new Modifier(Stat.Dodges, 1f)),
            new("属性の理", new Modifier(Stat.Buildup, 0.6f)),
            new("背水", new Modifier(Stat.LowHealthDamage, 0.45f)),
            new("返し撃ち", new Modifier(Stat.AfterDodgeDamage, 0.4f)),
            new("爆ぜ弾", new Modifier(Stat.Explosive, 90f)),
            new("錆びぬ肌", new Modifier(Stat.Guard, 0.16f)),
            new("不屈", new Modifier(Stat.Revive, 1f)),
            new("拾い屋", new Modifier(Stat.Scrap, 0.4f), new Modifier(Stat.Medkits, 1f)),
        };

        public static Power[] Offer(IReadOnlyCollection<Power> owned, Func<float> random)
        {
            var pool = new List<Power>(All);
            pool.RemoveAll(p => p.Modifiers[0].Stat == Stat.Revive && HasRevive(owned));
            var offer = new Power[3];
            for (int i = 0; i < 3; i++)
            {
                int pick = LootRoller.Index(pool.Count, random);
                offer[i] = pool[pick];
                pool.RemoveAt(pick);
            }
            return offer;
        }

        static bool HasRevive(IReadOnlyCollection<Power> owned)
        {
            foreach (var p in owned) if (p.Modifiers[0].Stat == Stat.Revive) return true;
            return false;
        }
    }
}
