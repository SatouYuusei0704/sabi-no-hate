using Unity.AI.Navigation;
using UnityEngine;

namespace SabiNoHate.EditorTools
{
    /// <summary>
    /// 地下坑道。4m のマス目で部屋と通路の範囲を決めると、床・壁・天井・明かりを自動で作る。
    /// 大きな輪になる道に、近道と行き止まりの宝部屋を足した形。
    /// </summary>
    public static partial class SceneBuilder
    {
        const int Wide = 31, Deep = 28;
        const float Cell = 4f, WallThick = 0.8f;
        /// <summary>主の広間の中心(マス目の座標)。ここが世界の原点になる。</summary>
        static readonly Vector2 Heart = new(22f, 18f);

        /// <summary>部屋か通路。重ならないように並べる。</summary>
        readonly struct Area
        {
            public readonly string Name;
            public readonly RectInt Cells;
            public readonly float Height;
            public readonly Material Band;
            public Area(string name, int x, int z, int wide, int deep, float height, Material band) =>
                (Name, Cells, Height, Band) = (name, new RectInt(x, z, wide, deep), height, band);
        }

        static Vector3 At(float x, float z) => new((x - Heart.x) * Cell, 0f, (z - Heart.y) * Cell);

        static Places BuildDungeon()
        {
            taken.Clear();
            var places = new Places { Root = new GameObject("マップ 地下坑道").transform, Center = new Vector2(-27f, -17f), Half = 64f, Start = At(3.2f, 2f) + Vector3.up * 0.05f, StartTurn = 30f };
            var map = places.Root;
            var areas = new[]
            {
                new Area("入口", 2, 1, 5, 4, 5f, teal),
                new Area("西の通路", 4, 5, 2, 6, 4.4f, teal),
                new Area("西の行き止まり", 0, 6, 3, 3, 4.4f, ochre),
                new Area("狭い口", 3, 7, 1, 1, 3.4f, ochre),
                new Area("貯水槽", 1, 11, 8, 7, 8f, teal),
                new Area("南の通路", 7, 2, 6, 2, 4.4f, rust),
                new Area("資材置き場", 13, 1, 4, 5, 5.4f, ochre),
                new Area("南東の通路", 17, 3, 3, 2, 4.4f, rust),
                new Area("機関室", 20, 1, 9, 7, 8f, rust),
                new Area("東の通路", 24, 8, 2, 4, 5f, rust),
                new Area("東のくぼみ", 26, 9, 3, 2, 4f, ochre),
                new Area("中の通路", 9, 13, 3, 2, 4.4f, blue),
                new Area("詰所", 12, 9, 3, 6, 5f, blue),
                new Area("点検路", 14, 6, 1, 3, 3.4f, blue),
                new Area("広間への狭い口", 15, 13, 1, 1, 3.6f, blue),
                new Area("北西の通路", 4, 18, 2, 3, 4.4f, ochre),
                new Area("保管庫", 3, 21, 10, 6, 8f, ochre),
                new Area("北の通路", 13, 22, 3, 2, 5f, ochre),
                new Area("隠し通路", 13, 25, 2, 1, 3.4f, ochre),
                new Area("宝部屋", 15, 25, 4, 2, 4.4f, ochre),
                new Area("主の広間", 16, 12, 12, 12, 12f, rust),
                new Area("広間の脇", 28, 16, 2, 4, 5f, teal),
            };
            BuildAreas(map, areas);
            BuildCenter(map, 12f, false);

            // 貯水槽: 太い柱が並ぶ
            foreach (var p in new[] { new Vector2(2.6f, 12.7f), new Vector2(6.8f, 12.9f), new Vector2(3f, 16.2f), new Vector2(7f, 15.9f) }) Pillar(map, At(p.x, p.y), 0f, 8f);
            Lump(map, "水槽の縁", 4.9f, 12.2f, new Vector3(6f, 1.1f, 0.8f), 8f, teal);
            Lump(map, "水槽の縁", 5.2f, 16.9f, new Vector3(5f, 1.1f, 0.8f), -5f, teal);
            DungeonSite(places, 4.8f, 14.5f, 1.7f, 14.5f, 90f);

            // 機関室: 大きなボイラーの間で戦う
            foreach (var p in new[] { new Vector2(21.4f, 2.2f), new Vector2(27.6f, 2.1f), new Vector2(21.5f, 6.8f), new Vector2(27.6f, 6.9f) })
            {
                Lump(map, "ボイラー", p.x, p.y, new Vector3(4.4f, 5.4f, 3.6f), p.x * 5f, rust);
                Lump(map, "煙突", p.x, p.y, new Vector3(1.2f, 8f, 1.2f), 0f, dark);
            }
            Lump(map, "配管", 24.6f, 2.1f, new Vector3(5f, 1.1f, 0.9f), 4f, dark);
            Lump(map, "配管", 24.2f, 6.3f, new Vector3(0.9f, 1.1f, 4f), 0f, dark);
            DungeonSite(places, 24.5f, 4.3f, 28.4f, 4.5f, -90f);

            // 保管庫: 棚が視線をさえぎる
            foreach (var p in new[] { new Vector3(5.2f, 22.6f, 0f), new Vector3(10.6f, 22.6f, 0f), new Vector3(5.6f, 25.4f, 0f), new Vector3(10.8f, 25.2f, 90f) })
                Lump(map, "棚", p.x, p.y, new Vector3(6f, 3.4f, 1.3f), p.z, ochre);
            Lump(map, "木箱", 8f, 22f, new Vector3(1.8f, 1.2f, 1.8f), 20f, dark);
            Lump(map, "木箱", 8.1f, 26f, new Vector3(2.4f, 1.2f, 1.6f), -12f, dark);
            DungeonSite(places, 8f, 24f, 3.7f, 24f, 90f);

            BuildCamp(places, At(5.9f, 4.2f), 200f);
            BuildCamp(places, At(16.2f, 5.2f), 200f);
            BuildCamp(places, At(12.6f, 14.3f), 170f);
            BuildCamp(places, At(29.2f, 18f), -90f);

            // 箱: 行き止まりと部屋の隅
            foreach (var (x, z, turn) in new[]
            {
                (0.5f, 8.4f, 130f), (0.6f, 6.6f, 60f), (13.5f, 1.5f, 40f), (16.5f, 1.6f, -40f), (28.4f, 9.5f, -90f), (28.3f, 10.5f, -120f),
                (12.5f, 9.5f, 40f), (14.6f, 10.6f, -90f), (18.5f, 25.5f, -110f), (18.4f, 26.5f, -90f), (15.5f, 26.6f, 170f),
                (8.5f, 11.5f, -135f), (20.5f, 4.6f, 90f), (12.5f, 26.5f, -135f), (3.5f, 26.5f, 130f), (29.5f, 16.5f, -60f), (6.5f, 1.5f, -40f),
            }) places.Chests.Add(BuildChest(map, At(x, z), turn, false));

            var supplies = new GameObject("補給物資の落下点").transform;
            supplies.SetParent(map, false);
            foreach (var (x, z) in new[] { (4.6f, 2.6f), (14.8f, 3.2f), (13.2f, 11.6f), (25f, 10f), (9f, 23.4f), (24f, 4.9f), (4.4f, 13.4f) }) Drop(places, supplies, At(x, z));

            // 通路の障害物
            Lump(map, "木箱", 4.4f, 8.6f, new Vector3(1.5f, 1.3f, 1.5f), 15f, ochre);
            Lump(map, "木箱", 10.4f, 2.4f, new Vector3(1.6f, 1.2f, 1.4f), -20f, rust);
            Lump(map, "崩れた壁", 14.6f, 3.9f, new Vector3(4f, 1.2f, 0.7f), 35f, concrete);
            Lump(map, "ロッカー", 14.6f, 12.6f, new Vector3(0.9f, 2.2f, 2.6f), 0f, blue);
            Lump(map, "木箱", 25.5f, 9.1f, new Vector3(1.4f, 1.2f, 1.4f), 30f, dark);
            return places;
        }

        static void Lump(Transform map, string name, float x, float z, Vector3 size, float turn, Material material) =>
            Block(map, name, At(x, z) + Vector3.up * (size.y * 0.5f), size, turn, material, 0.95f);

        static void DungeonSite(Places places, float x, float z, float chestX, float chestZ, float chestTurn)
        {
            var site = new GameObject("拠点").transform;
            site.SetParent(places.Root, false);
            site.position = At(x, z);
            places.Sites.Add(site);
            places.SiteChests.Add(BuildChest(places.Root, At(chestX, chestZ), chestTurn, true));
        }

        // ---- 床・壁・天井・明かり ----

        static void BuildAreas(Transform map, Area[] areas)
        {
            var owner = new int[Wide + 2, Deep + 2]; // 外側に1マスの余白。0 は岩の中
            for (int i = 0; i < areas.Length; i++)
                foreach (var cell in areas[i].Cells.allPositionsWithin)
                {
                    if (owner[cell.x + 1, cell.y + 1] != 0) throw new System.InvalidOperationException($"「{areas[i].Name}」が「{areas[owner[cell.x + 1, cell.y + 1] - 1].Name}」と重なっている");
                    owner[cell.x + 1, cell.y + 1] = i + 1;
                }
            float Top(Vector2Int c) => c.x < 0 || c.y < 0 || c.x >= Wide || c.y >= Deep || owner[c.x + 1, c.y + 1] == 0 ? 0f : areas[owner[c.x + 1, c.y + 1] - 1].Height;

            var floor = Mat("坑道の床", 0.3f, 0.28f, 0.26f);
            var wall = Mat("坑道の壁", 0.42f, 0.4f, 0.38f);
            var ceiling = new GameObject("天井").transform;
            ceiling.SetParent(map, false);
            ceiling.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // 天井の上を歩けないようにする

            foreach (var area in areas)
            {
                var r = area.Cells;
                Vector3 middle = At(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
                var size = new Vector3(r.width * Cell, 1f, r.height * Cell);
                Block(map, "床 " + area.Name, middle + Vector3.down * 0.5f, size, 0f, floor, 1f);
                Block(ceiling, "天井 " + area.Name, middle + Vector3.up * (area.Height + 0.5f), size, 0f, wall, 1f);

                // 4つの辺を順に見て、隣が低いか岩の中なら、その分の壁を立てる
                foreach (var side in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
                {
                    var along = new Vector2Int(Mathf.Abs(side.y), Mathf.Abs(side.x));
                    int length = along.x > 0 ? r.width : r.height;
                    var first = new Vector2Int(side.x > 0 ? r.xMax - 1 : r.x, side.y > 0 ? r.yMax - 1 : r.y);
                    for (int from = 0; from < length;)
                    {
                        float other = Top(first + along * from + side);
                        int to = from + 1;
                        while (to < length && Top(first + along * to + side) == other) to++;
                        if (other < area.Height - 0.01f) WallRun(map, wall, area, first + along * from, first + along * (to - 1), along, side, other, Top);
                        from = to;
                    }
                }
                LightUp(map, area);
            }
        }

        static void WallRun(Transform map, Material wall, Area area, Vector2Int a, Vector2Int b, Vector2Int along, Vector2Int side, float bottom, System.Func<Vector2Int, float> top)
        {
            // 角にすき間ができないよう、岩の中へは壁の厚み分だけ延ばす
            float before = top(a - along + side) == 0f ? WallThick : 0f, after = top(b + along + side) == 0f ? WallThick : 0f;
            float length = ((b - a).x + (b - a).y + 1) * Cell;
            Vector3 way = new(along.x, 0f, along.y), outward = new(side.x, 0f, side.y);
            Vector3 middle = At((a.x + b.x + 1) * 0.5f, (a.y + b.y + 1) * 0.5f) + outward * (Cell * 0.5f);
            Vector3 center = middle + outward * (WallThick * 0.5f) + way * ((after - before) * 0.5f);
            Vector3 Size(float run, float tall, float thick) => along.x > 0 ? new Vector3(run, tall, thick) : new Vector3(thick, tall, run);
            Block(map, "壁 " + area.Name, center + Vector3.up * ((area.Height + bottom) * 0.5f), Size(length + before + after, area.Height - bottom, WallThick), 0f, wall, 1f);
            if (bottom > 0f) return;

            // 足元の鉄板と、場所の見分けがつくように塗った帯、柱
            Plain(Block(map, "幅木", middle + Vector3.up * 0.2f, Size(length, 0.4f, 0.16f), 0f, dark, 1f));
            Plain(Block(map, "帯", middle + Vector3.up * 1.75f, Size(length, 0.28f, 0.06f), 0f, area.Band, 1f));
            int ribs = Mathf.Max(1, Mathf.RoundToInt(length / 8f));
            for (int i = 0; i <= ribs; i++)
                Plain(Block(map, "柱型", middle + way * Mathf.Lerp(-length * 0.5f + 0.25f, length * 0.5f - 0.25f, i / (float)ribs) + Vector3.up * (area.Height * 0.5f), Size(0.5f, area.Height, 0.36f), 0f, dark, 1f));
        }

        static void LightUp(Transform map, Area area)
        {
            var r = area.Cells;
            bool room = r.width >= 4 && r.height >= 4;
            int across = Mathf.Max(1, Mathf.RoundToInt(r.width / 4f)), down = Mathf.Max(1, Mathf.RoundToInt(r.height / 4f));
            var warm = new Color(1f, 0.72f, 0.42f);
            var glow = Glow("坑道の明かり", warm, 2.4f);
            for (int i = 0; i < across; i++)
                for (int j = 0; j < down; j++)
                {
                    Vector3 at = At(r.x + r.width * (i + 0.5f) / across, r.y + r.height * (j + 0.5f) / down);
                    float y = area.Height - 0.25f;
                    Plain(Block(map, "照明", at + Vector3.up * y, new Vector3(1.5f, 0.16f, 0.4f), 0f, glow, 1f));
                    Plain(Block(map, "照明の傘", at + Vector3.up * (y + 0.14f), new Vector3(1.8f, 0.14f, 0.7f), 0f, dark, 1f));
                    var lamp = new GameObject("光").AddComponent<Light>();
                    lamp.transform.SetParent(map, false);
                    lamp.transform.localPosition = at + Vector3.up * (y - 0.5f);
                    lamp.type = LightType.Point;
                    lamp.color = warm;
                    lamp.range = area.Height + (room ? 11f : 7f);
                    lamp.intensity = room ? area.Height * 5f : 11f;
                }
            // 天井の配管
            bool wide = r.width >= r.height;
            float span = (wide ? r.width : r.height) * Cell;
            for (int i = 0; i < 2; i++)
            {
                float off = ((wide ? r.height : r.width) * 0.5f - 0.22f - i * 0.12f) * Cell;
                Vector3 middle = At(r.x + r.width * 0.5f, r.y + r.height * 0.5f) + (wide ? Vector3.forward : Vector3.right) * off + Vector3.up * (area.Height - 0.5f - i * 0.3f);
                Plain(Block(map, "配管", middle, wide ? new Vector3(span, 0.26f, 0.26f) : new Vector3(0.26f, 0.26f, span), 0f, i == 0 ? rust : dark, 1f));
            }
        }
    }
}
