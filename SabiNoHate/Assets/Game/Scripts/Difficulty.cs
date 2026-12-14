using System;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>
    /// 難しさの設定。数値はすべて「ふつう」を 100 とした割合。
    /// 段階を選ぶとまとめて変わり、1つずつ変えると「カスタム」になる。遊んでいる途中の変更もすぐ効く。
    /// </summary>
    public sealed class Difficulty
    {
        public const string CustomName = "カスタム";
        const string SaveKey = "difficulty";

        public static readonly (string name, Difficulty values)[] Presets =
        {
            ("やさしい", new Difficulty(70, 60, 80, 130)),
            ("ふつう", new Difficulty(100, 100, 100, 100)),
            ("むずかしい", new Difficulty(130, 130, 110, 100)),
            ("極限", new Difficulty(160, 170, 120, 100)),
        };

        static Difficulty current;
        public static Difficulty Current
        {
            get => current ??= Parse(PlayerPrefs.GetString(SaveKey, ""));
            set => current = value;
        }

        public int Health { get; }
        public int Attack { get; }
        public int Pace { get; }
        public int Loot { get; }

        public float HealthScale => Health / 100f;
        public float AttackScale => Attack / 100f;
        /// <summary>敵の攻撃の激しさ。大きいほど予備動作と攻撃の間が短い。</summary>
        public float PaceScale => Pace / 100f;
        public float ScrapScale => Loot / 100f;
        /// <summary>武器の希少度に足す運。</summary>
        public float LuckBonus => (Loot - 100) / 100f * 0.6f;

        public Difficulty(int health, int attack, int pace, int loot)
        {
            Health = Limit(health, 30, 300);
            Attack = Limit(attack, 10, 300);
            Pace = Limit(pace, 50, 150);
            Loot = Limit(loot, 50, 300);
        }

        static int Limit(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        int Preset => Array.FindIndex(Presets, p => p.values.ToString() == ToString());
        public string Name => Preset < 0 ? CustomName : Presets[Preset].name;

        /// <summary>次(前)の段階。カスタムからは「ふつう」に戻る。</summary>
        public Difficulty Step(int direction) => Preset < 0 ? Presets[1].values : Presets[Limit(Preset + direction, 0, Presets.Length - 1)].values;

        public static void Choose(Difficulty next)
        {
            current = next;
            PlayerPrefs.SetString(SaveKey, next.ToString());
            PlayerPrefs.Save();
        }

        public override string ToString() => $"{Health},{Attack},{Pace},{Loot}";

        /// <summary>保存した文字を読む。壊れているときは「ふつう」にする。</summary>
        public static Difficulty Parse(string saved)
        {
            var parts = (saved ?? "").Split(',');
            var n = new int[4];
            if (parts.Length != n.Length) return Presets[1].values;
            for (int i = 0; i < n.Length; i++) if (!int.TryParse(parts[i], out n[i])) return Presets[1].values;
            return new Difficulty(n[0], n[1], n[2], n[3]);
        }
    }
}
