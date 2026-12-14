using System;

namespace SabiNoHate
{
    /// <summary>開始画面と一時停止中に変えられる項目。↑↓ で選び、←→ で変える。マップは始める前だけ変えられる。</summary>
    public static class Options
    {
        static Difficulty D => Difficulty.Current;

        public static readonly (string name, Func<string> value, Action<int> change)[] Rows =
        {
            ("マップ", () => Maps.Name, Maps.Change),
            ("難易度", () => D.Name, way => Difficulty.Choose(D.Step(way))),
            ("敵の体力", () => D.Health + "%", way => Difficulty.Choose(new Difficulty(D.Health + way * 10, D.Attack, D.Pace, D.Loot))),
            ("敵の攻撃力", () => D.Attack + "%", way => Difficulty.Choose(new Difficulty(D.Health, D.Attack + way * 10, D.Pace, D.Loot))),
            ("敵の激しさ", () => D.Pace + "%", way => Difficulty.Choose(new Difficulty(D.Health, D.Attack, D.Pace + way * 10, D.Loot))),
            ("戦利品の良さ", () => D.Loot + "%", way => Difficulty.Choose(new Difficulty(D.Health, D.Attack, D.Pace, D.Loot + way * 10))),
            ("マウス感度", () => LocalInput.Sensitivity.ToString("0.00"), way => LocalInput.Sensitivity += way * 0.05f),
        };

        static int selected = 1;

        /// <summary>まだ始めていないか。始めた後は、先頭の「マップ」を飛ばす。</summary>
        public static bool BeforeStart { get; set; }
        public static int First => BeforeStart ? 0 : 1;
        public static int Selected => Math.Max(First, selected);

        public static void Select(int way)
        {
            int count = Rows.Length - First;
            selected = First + (Selected - First + way + count) % count;
        }
        public static void Change(int way) => Rows[Selected].change(way);
    }
}
