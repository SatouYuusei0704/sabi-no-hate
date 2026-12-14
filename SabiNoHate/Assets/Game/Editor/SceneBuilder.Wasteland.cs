using Unity.AI.Navigation;
using UnityEngine;

namespace SabiNoHate.EditorTools
{
    /// <summary>
    /// 荒野。わざと左右も上下もそろえない。南西は見晴らしのよい平原、南東は入り組んだコンテナ街、
    /// 北西は狭い入口しかない谷、その手前に廃墟の集落がある。
    /// </summary>
    public static partial class SceneBuilder
    {
        /// <summary>外周の角。右回り。cliff は、その角から次の角までを崖にするか(しないところはコンクリートの壁)。</summary>
        static readonly (Vector2 at, bool cliff)[] Outline =
        {
            (new(-66f, -86f), true), (new(-90f, -58f), true), (new(-94f, -10f), true), (new(-78f, 12f), true), (new(-95f, 30f), true), (new(-92f, 66f), true),
            (new(-46f, 74f), false), (new(4f, 74f), false), (new(15f, 47f), false), (new(52f, 38f), true), (new(62f, 10f), true), (new(48f, -26f), false),
            (new(64f, -42f), false), (new(62f, -80f), false), (new(8f, -84f), true), (new(-6f, -70f), true), (new(-20f, -84f), true),
        };

        static Places BuildWasteland()
        {
            taken.Clear();
            var places = new Places { Root = new GameObject("マップ 荒野").transform, Center = new Vector2(-15f, -6f), Half = 84f, Start = new Vector3(-42f, 0.05f, -72f), StartTurn = 18f };
            var map = places.Root;
            Block(map, "地面", new Vector3(-15f, -0.5f, -6f), new Vector3(210f, 1f, 200f), 0f, sand, 1f);
            BuildOutline(map);
            BuildCenter(map, 4.4f, true);

            // 4つの拠点。鐘からの距離も、周りの地形もそれぞれ違う
            Site(places, new Vector3(-62f, 0f, -16f), Tower);
            Site(places, new Vector3(-71f, 0f, 42f), Foundry);
            Site(places, new Vector3(-17f, 0f, 49f), Factory);
            Site(places, new Vector3(38f, 0f, -58f), Depot);

            Take(places.Start, 5f);
            BuildCamp(places, new Vector3(-39f, 0f, -65f), 180f);
            BuildCamp(places, new Vector3(-33f, 0f, 2f), 90f);
            BuildCamp(places, new Vector3(45f, 0f, 8f), -90f);
            BuildCamp(places, new Vector3(16f, 0f, 35f), 180f);
            BuildCamp(places, new Vector3(6f, 0f, -37f), 0f);

            // 地形を区切る岩の尾根
            Ridge(map, new Vector2(-6f, -72f), new Vector2(-3f, -50f), 1);   // 平原とコンテナ街の間
            Ridge(map, new Vector2(-78f, 13f), new Vector2(-62f, 13f), 2);   // 谷の入口の西側
            Ridge(map, new Vector2(-47f, 14f), new Vector2(-40f, 17f), 3);   // 谷の入口の東側
            Ridge(map, new Vector2(-46f, 74f), new Vector2(-44f, 52f), 4);   // 谷と工場の間

            Take(new Vector3(-53f, 0f, 12f), 5f); // 谷の入口は空けておく
            Fill(places);
            return places;
        }

        static void BuildOutline(Transform map)
        {
            var random = new System.Random(4);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            for (int i = 0; i < Outline.Length; i++)
            {
                var (from, cliff) = Outline[i];
                var to = Outline[(i + 1) % Outline.Length].at;
                Vector2 along = (to - from).normalized, outward = new(-along.y, along.x);
                float length = (to - from).magnitude, turn = Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg;
                int count = Mathf.CeilToInt(length / (cliff ? 7f : 6.3f));
                for (int n = 0; n < count; n++)
                {
                    var p = from + along * (length * (n + 0.5f) / count);
                    if (cliff)
                    {
                        float height = Next(8f, 17f);
                        p += outward * Next(3f, 4.5f);
                        Rock(map, new Vector3(p.x, 0f, p.y), new Vector3(Next(10f, 13f), height, Next(8f, 11f)), turn + Next(-14f, 14f), Next(0.6f, 0.8f));
                        if (n % 2 == 0) Rock(map, new Vector3(p.x + outward.x * 8f, 0f, p.y + outward.y * 8f), new Vector3(15f, height + Next(5f, 12f), 12f), turn + Next(-20f, 20f), 0.7f);
                    }
                    else
                    {
                        float height = 4.4f + n * 37 % 5 * 0.4f, width = length / count;
                        Block(map, "外壁", new Vector3(p.x, height * 0.5f, p.y), new Vector3(width, height, 1.2f), turn, concrete, 0.96f);
                        var post = p + along * (width * 0.5f);
                        if (n % 2 == 0) Block(map, "支柱", new Vector3(post.x, 3.2f, post.y), new Vector3(0.7f, 6.4f, 1.6f), turn, dark, 0.8f);
                    }
                }
                // 外側には敵が入れないようにする。外へ張り出した角は、辺の分だけではすき間が残るので足す
                Forbid(map, (from + to) * 0.5f + outward * 10.8f, new Vector2(length, 20f), turn);
                Vector2 next = (Outline[(i + 2) % Outline.Length].at - to).normalized;
                if (along.x * next.y - along.y * next.x < 0f)
                {
                    Vector2 corner = (outward + new Vector2(-next.y, next.x)).normalized;
                    Forbid(map, to + corner * 11f, new Vector2(16f, 18f), Mathf.Atan2(corner.x, corner.y) * Mathf.Rad2Deg);
                }
            }
            // 外の景色。当たり判定は付けない
            for (int i = 0; i < 34; i++)
            {
                float angle = i / 34f * Mathf.PI * 2f, distance = Next(132f, 150f), height = Next(14f, 44f);
                var at = new Vector3(Mathf.Sin(angle) * distance - 15f, height * 0.5f - 1f, Mathf.Cos(angle) * distance - 6f);
                Plain(Block(map, "遠くの廃墟", at, new Vector3(Next(8f, 18f), height, Next(8f, 16f)), Next(0f, 90f), i % 3 == 0 ? rust : concrete, 0.75f));
            }
        }

        static void Forbid(Transform map, Vector2 middle, Vector2 size, float turn)
        {
            var closed = new GameObject("外側").transform;
            closed.SetParent(map, false);
            closed.SetPositionAndRotation(new Vector3(middle.x, 0f, middle.y), Quaternion.Euler(0f, turn, 0f));
            var volume = closed.gameObject.AddComponent<NavMeshModifierVolume>();
            volume.center = Vector3.zero;
            volume.size = new Vector3(size.x, 4f, size.y);
            volume.area = 1; // Not Walkable
        }

        static void Rock(Transform map, Vector3 ground, Vector3 size, float turn, float taper)
        {
            var part = Part(map, "岩", ground + Vector3.up * (size.y * 0.5f - 0.2f), size, rock, Mathf.Round(taper * 10f) * 0.1f, new Vector3(0f, turn, 0f));
            part.gameObject.layer = Layers.Environment;
            part.gameObject.AddComponent<MeshCollider>().convex = true; // すぼまった形に沿って当たるようにする
            Take(ground, Mathf.Max(size.x, size.z) * 0.5f);
        }

        static void Ridge(Transform map, Vector2 from, Vector2 to, int seed)
        {
            var random = new System.Random(seed);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            int count = Mathf.Max(2, Mathf.CeilToInt((to - from).magnitude / 5f));
            for (int i = 0; i < count; i++)
            {
                var p = Vector2.Lerp(from, to, i / (count - 1f)) + new Vector2(Next(-1f, 1f), Next(-1f, 1f));
                Rock(map, new Vector3(p.x, 0f, p.y), new Vector3(Next(7f, 8.5f), Next(5.5f, 10f), Next(6.5f, 8f)), Next(0f, 90f), Next(0.6f, 0.8f));
            }
        }

        /// <summary>外周より margin 以上内側か。</summary>
        static bool Inside(Vector2 p, float margin)
        {
            bool inside = false;
            for (int i = 0; i < Outline.Length; i++)
            {
                Vector2 a = Outline[i].at, b = Outline[(i + 1) % Outline.Length].at;
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                if ((a + (b - a) * t - p).magnitude < margin) return false;
            }
            return inside;
        }

        // ---- 地区ごとの中身 ----

        static void Fill(Places places)
        {
            var map = places.Root;
            var random = new System.Random(11);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            // 地区の中の空いた場所を探して、count 個まで置く
            void Spread(Rect zone, int count, float radius, System.Action<Vector3, int> put)
            {
                for (int i = 0, tries = 0; i < count && tries < 4000; tries++)
                {
                    var p = new Vector2(Next(zone.xMin, zone.xMax), Next(zone.yMin, zone.yMax));
                    if (!Free(p, radius) || !Inside(p, radius + 1.5f)) continue;
                    var at = new Vector3(p.x, 0f, p.y);
                    Take(at, radius);
                    put(at, i++);
                }
            }
            void Wall(Vector3 at, int i) => Block(map, "低い壁", at + Vector3.up * 0.6f, new Vector3(4.6f, 1.2f, 0.7f), Next(0f, 180f), concrete, 0.9f);
            void Boulder(Vector3 at, int i) => Rock(map, at, new Vector3(Next(2.6f, 4.4f), Next(1.8f, 4f), Next(2.4f, 3.8f)), Next(0f, 180f), 0.6f);
            void Covered(Vector3 at, int i)
            {
                // 開ける側がふさがらない向きにする
                taken.RemoveAt(taken.Count - 1);
                float turn = Next(0f, 360f);
                for (int n = 0; n < 24; n++, turn += 15f)
                {
                    Vector3 front = at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 3f;
                    if (Free(new Vector2(front.x, front.z), 1.5f) && Inside(new Vector2(front.x, front.z), 2.5f)) break;
                }
                Take(at, 4f);
                places.Chests.Add(BuildChest(map, at, turn, false));
                Block(map, "崩れた壁", at + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 1.4f, -1.6f), new Vector3(4.6f, 2.8f, 0.8f), turn, concrete, 0.86f);
            }

            Rect plain = new(-90f, -84f, 84f, 78f), town = new(4f, -82f, 58f, 52f), village = new(-58f, -8f, 34f, 46f), valley = new(-92f, 16f, 46f, 56f), north = new(-40f, 26f, 54f, 46f), east = new(26f, -28f, 36f, 64f);

            // 補給物資の落下点は、どの地区にも置く
            var supplies = new GameObject("補給物資の落下点").transform;
            supplies.SetParent(map, false);
            foreach (var zone in new[] { plain, plain, town, village, valley, north, east, east })
                Spread(zone, 1, 3f, (at, _) => Drop(places, supplies, at));

            // 平原: 身を隠す場所がほとんどない。横倒しの輸送車だけが目印
            var wreck = new Vector3(-72f, 0f, -48f);
            Take(wreck, 10f);
            var along = Quaternion.Euler(0f, 34f, 0f);
            Block(map, "横倒しの輸送車", wreck + Vector3.up * 1.9f, new Vector3(13f, 3.8f, 3.6f), 34f, rust, 0.88f);
            Block(map, "輸送車の頭", wreck + along * new Vector3(8.6f, 1.5f, 0.6f), new Vector3(3.4f, 3f, 3.2f), 46f, blue, 0.8f);
            places.Chests.Add(BuildChest(map, wreck + along * new Vector3(-1f, 0f, 3.6f), 34f, false));
            Spread(plain, 1, 4f, Covered);
            Spread(plain, 5, 4f, Boulder);
            Spread(plain, 3, 4f, Wall);

            // 廃墟の集落: 小さな家が寄り集まる。家の中に箱がある
            Spread(village, 5, 5.2f, (at, i) => House(places, at, Mathf.Round(Next(0f, 3f)) * 90f + Next(-9f, 9f), i));
            Spread(village, 4, 2.6f, Wall);

            // コンテナ街: 向きのそろったコンテナが、細い路地を作る
            var paints = new[] { blue, teal, ochre, rust };
            Spread(town, 5, 3.4f, Covered);
            Spread(town, 24, 3.5f, (at, i) =>
            {
                float turn = (i % 3 == 0 ? 90f : 0f) + Next(-5f, 5f);
                Container(map, at, turn, paints[i % 4], dark);
                if (i % 2 == 0) Container(map, at + Vector3.up * 2.72f, turn + Next(-4f, 4f), paints[(i / 2 + 1) % 4], dark);
            });

            // 谷: 岩が多い
            Spread(valley, 2, 3.4f, Covered);
            Spread(valley, 7, 3.2f, Boulder);

            // 工場の周りと、東の細長い崖下
            Spread(north, 2, 3.4f, Covered);
            Spread(north, 5, 3f, (at, _) => Pillar(map, at, Next(0f, 90f)));
            Spread(east, 2, 3.6f, Covered);
            Spread(east, 4, 3f, Boulder);
            Spread(east, 3, 3f, (at, _) => Pillar(map, at, Next(0f, 90f)));
        }

        static void Drop(Places places, Transform parent, Vector3 at)
        {
            var point = new GameObject("落下点").transform;
            point.SetParent(parent, false);
            point.SetPositionAndRotation(at, Quaternion.LookRotation(-at));
            places.SupplyPoints.Add(point);
        }

        /// <summary>屋根の落ちた家。出入口は2つ。</summary>
        static void House(Places places, Vector3 at, float turn, int index)
        {
            var house = new GameObject("廃屋").transform;
            house.SetParent(places.Root, false);
            house.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            float height = 3.2f + index % 3 * 0.5f;
            void Side(string name, float x, float z, float wide, float deep, float tall) =>
                Block(house, name, new Vector3(x, tall * 0.5f, z), new Vector3(wide, tall, deep), 0f, index % 2 == 0 ? concrete : rust, 0.97f);
            Side("奥の壁", 0f, 3.4f, 8f, 0.5f, height);
            Side("横の壁", -3.8f, 0f, 0.5f, 6.8f, height);
            Side("崩れた横の壁", 3.8f, 1.9f, 0.5f, 3f, height * 0.7f);
            Side("正面の壁", -2.6f, -3.4f, 2.8f, 0.5f, height * 0.85f);
            Side("正面の低い壁", 2.8f, -3.4f, 2.2f, 0.5f, 1.1f);
            Plain(Block(house, "梁", new Vector3(0f, height - 0.2f, 0.6f), new Vector3(8f, 0.3f, 0.35f), 0f, dark, 1f));
            places.Chests.Add(BuildChest(house, new Vector3(-2.2f, 0f, 2.4f), 180f, false));
        }

        // ---- 拠点 ----

        /// <param name="dress">拠点の中身。奥(+z)が地図の外側になる</param>
        static void Site(Places places, Vector3 at, System.Action<Transform> dress)
        {
            var site = new GameObject("拠点 " + dress.Method.Name).transform;
            site.SetParent(places.Root, false);
            site.SetPositionAndRotation(at, Quaternion.LookRotation(at));
            Take(at, 19f);
            // 鐘から拠点へ続く道
            int tiles = Mathf.FloorToInt((at.magnitude - 46f) / 4.4f);
            for (int i = 0; i < tiles; i++)
                Plain(Block(places.Root, "道", at.normalized * (27f + i * 4.4f) + Vector3.up * 0.005f, new Vector3(4.6f - i % 2 * 0.5f, 0.02f, 3.9f), site.eulerAngles.y + i * 5f % 7f, road, 1f));
            dress(site);
            places.Sites.Add(site);
            places.SiteChests.Add(BuildChest(site, new Vector3(0f, 0f, 13.5f), 180f, true));
        }

        static void In(Transform site, string name, float x, float z, Vector3 size, float turn, Material material, float taper, float lift = 0f)
        {
            var block = Block(site, name, new Vector3(x, size.y * 0.5f + lift, z), size, turn, material, taper);
            if (lift > 2.6f) Plain(block);
        }

        static void InContainer(Transform site, float x, float z, float turn, Material paint) =>
            Container(site, new Vector3(x, 0f, z), turn, paint, dark);

        static void Foundry(Transform site)
        {
            In(site, "炉", -6.5f, 15f, new Vector3(6f, 9f, 5f), 0f, rust, 0.7f);
            In(site, "煙突", -6.5f, 15f, new Vector3(2f, 9f, 2f), 0f, dark, 0.8f, 8f);
            In(site, "炉", 7f, 15.5f, new Vector3(5f, 6.5f, 4.6f), 0f, concrete, 0.8f);
            foreach (var p in new[] { new Vector2(-9f, 3f), new Vector2(8.5f, 2f), new Vector2(-4.5f, -8f), new Vector2(6f, -9f) }) In(site, "炉の柱", p.x, p.y, new Vector3(2f, 4.6f, 2f), p.x * 7f, rust, 0.85f);
            In(site, "鉄くず", 13f, -3f, new Vector3(3f, 1.3f, 2.2f), 30f, dark, 0.5f);
            In(site, "鉄くず", -13f, -4f, new Vector3(2.6f, 1.2f, 2.6f), 12f, rust, 0.5f);
        }

        static void Depot(Transform site)
        {
            InContainer(site, -9f, 5f, 20f, blue);
            InContainer(site, 9f, 6f, -35f, teal);
            InContainer(site, -7f, -8f, 80f, ochre);
            InContainer(site, 8.5f, -8f, 8f, rust);
            InContainer(site, -9f, 14.5f, 0f, teal);
            InContainer(site, 9f, 15f, 4f, blue);
            In(site, "荷台", 0f, 4.5f, new Vector3(3.4f, 1.15f, 2f), 15f, dark, 0.95f);
        }

        static void Factory(Transform site)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                In(site, "工場の壁", 14f * side, 8f, new Vector3(0.8f, 6f, 11f), 0f, concrete, 0.95f);
                In(site, "工場の壁", 14f * side, -7f, new Vector3(0.8f, 3.6f, 8f), 4f * side, concrete, 0.9f);
                In(site, "工場の柱", 7f * side, 6f, new Vector3(1.4f, 6f, 1.4f), 0f, dark, 0.9f);
                In(site, "工場の柱", 7f * side, -5f, new Vector3(1.4f, 6f, 1.4f), 0f, dark, 0.9f);
                In(site, "奥の壁", 8.5f * side, 17f, new Vector3(10f, 6f, 0.8f), 0f, concrete, 0.95f);
            }
            In(site, "梁", 0f, 6f, new Vector3(28f, 0.5f, 0.7f), 0f, rust, 1f, 5.6f);
            In(site, "梁", 0f, -5f, new Vector3(28f, 0.5f, 0.7f), 2f, rust, 1f, 5.6f);
            In(site, "作業台", 0f, 0.5f, new Vector3(4f, 1.1f, 1.2f), 0f, ochre, 0.95f);
        }

        static void Tower(Transform site)
        {
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                {
                    var leg = Part(site, "鉄塔の脚", new Vector3(4.6f * x, 6f, 4.6f * z + 2f), new Vector3(0.9f, 12.4f, 0.9f), rust, 0.6f, new Vector3(-12f * z, 0f, 12f * x));
                    leg.gameObject.layer = Layers.Environment;
                    leg.gameObject.AddComponent<BoxCollider>();
                }
            foreach (float y in new[] { 5f, 9f, 12f }) In(site, "鉄塔の枠", 0f, 2f, new Vector3(9.4f - y * 0.52f, 0.35f, 9.4f - y * 0.52f), 0f, dark, 1f, y);
            foreach (var p in new[] { new Vector3(-11f, -6f, 40f), new Vector3(11f, -7f, -40f), new Vector3(-12f, 9f, 90f), new Vector3(12f, 9f, 80f) }) In(site, "コンクリートの壁", p.x, p.y, new Vector3(5f, 2.8f, 0.9f), p.z, concrete, 0.92f);
            In(site, "低い壁", 0f, -10f, new Vector3(5f, 1.2f, 0.7f), 0f, concrete, 0.9f);
        }
    }
}
