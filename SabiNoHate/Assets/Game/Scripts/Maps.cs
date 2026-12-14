using System;
using UnityEngine.SceneManagement;

namespace SabiNoHate
{
    /// <summary>選べるマップの一覧。マップ1つがシーン1つで、どちらも鐘のある場所を座標の原点にしている。</summary>
    public static class Maps
    {
        public static readonly (string scene, string name, string about)[] All =
        {
            ("Arena", "荒野", "平原、コンテナ街、廃墟の集落、谷。見晴らしのよい所と、入り組んだ所がある"),
            ("Dungeon", "地下坑道", "通路と部屋が続く、暗く閉じた迷路。曲がり角の先に気をつけろ"),
        };

        static int Index => Math.Max(0, Array.FindIndex(All, m => m.scene == SceneManager.GetActiveScene().name));
        public static string Name => All[Index].name;
        public static string About => All[Index].about;

        public static void Change(int way) => SceneManager.LoadScene(All[(Index + way + All.Length) % All.Length].scene);
    }
}
