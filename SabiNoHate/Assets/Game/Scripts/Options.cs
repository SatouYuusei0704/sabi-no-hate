using System;

namespace SabiNoHate
{
    /// <summary>開始画面と一時停止中に変えられる項目。↑↓ で選び、←→ で変える。</summary>
    public static class Options
    {
        static Difficulty D => Difficulty.Current;

        public static readonly (string name, Func<string> value, Action<int> change)[] Rows =
        {
            ("難易度", () => D.Name, way => Difficulty.Choose(D.Step(way))),
            ("敵の体力", () => D.Health + "%", way => Difficulty.Choose(new Difficulty(D.Health + way * 10, D.Attack, D.Pace, D.Loot))),
            ("敵の攻撃力", () => D.Attack + "%", way => Difficulty.Choose(new Difficulty(D.Health, D.Attack + way * 10, D.Pace, D.Loot))),
            ("敵の激しさ", () => D.Pace + "%", way => Difficulty.Choose(new Difficulty(D.Health, D.Attack, D.Pace + way * 10, D.Loot))),
            ("戦利品の良さ", () => D.Loot + "%", way => Difficulty.Choose(new Difficulty(D.Health, D.Attack, D.Pace, D.Loot + way * 10))),
            ("マウス感度", () => LocalInput.Sensitivity.ToString("0.00"), way => LocalInput.Sensitivity += way * 0.05f),
        };

        public static int Selected { get; private set; }

        public static void Select(int way) => Selected = (Selected + way + Rows.Length) % Rows.Length;
        public static void Change(int way) => Rows[Selected].change(way);
    }
}
