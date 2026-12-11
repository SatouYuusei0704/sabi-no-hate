using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SabiNoHate.EditorTools
{
    /// <summary>マップと、その上に置く物(箱・補給所・鐘)。</summary>
    public static partial class SceneBuilder
    {
        sealed class Places
        {
            public Transform Root;
            public readonly List<Object> Sites = new(), SiteChests = new(), Chests = new(), Camps = new(), SupplyPoints = new();
        }

        const float Edge = 78f;
        static readonly List<(Vector2 at, float radius)> taken = new();
        static Material sand, road, concrete, rust, teal, dark, ochre, blue;

        static Places BuildMap()
        {
            taken.Clear();
            var places = new Places { Root = new GameObject("マップ").transform };
            var map = places.Root;
            sand = Mat("砂", 0.56f, 0.48f, 0.37f); road = Mat("道", 0.4f, 0.36f, 0.31f); concrete = Mat("コンクリート", 0.5f, 0.49f, 0.47f);
            rust = Mat("錆", 0.45f, 0.21f, 0.11f, 0.35f, 0.25f); teal = Mat("色あせた青緑", 0.2f, 0.34f, 0.33f, 0.3f, 0.3f); dark = Mat("暗い鉄", 0.15f, 0.14f, 0.14f, 0.6f, 0.4f);
            ochre = Mat("黄土色", 0.6f, 0.4f, 0.15f, 0.3f, 0.3f); blue = Mat("色あせた青", 0.23f, 0.32f, 0.42f, 0.3f, 0.3f);

            Block(map, "地面", new Vector3(0f, -0.5f, 0f), new Vector3(Edge * 2f + 30f, 1f, Edge * 2f + 30f), 0f, sand, 1f);
            BuildWalls(map);
            BuildCenter(map);

            // 4つの拠点。それぞれに守護者と大きな箱がある
            Site(places, new Vector3(-42f, 0f, -27f), Foundry);
            Site(places, new Vector3(43f, 0f, -24f), Depot);
            Site(places, new Vector3(38f, 0f, 40f), Factory);
            Site(places, new Vector3(-40f, 0f, 38f), Tower);

            BuildCamp(places, new Vector3(0f, 0f, -61f), 180f);
            BuildCamp(places, new Vector3(-61f, 0f, 6f), 90f);
            BuildCamp(places, new Vector3(61f, 0f, 9f), -90f);
            BuildCamp(places, new Vector3(0f, 0f, 60f), 0f);
            BuildCamp(places, new Vector3(0f, 0f, -24f), 180f);
            Take(new Vector3(0f, 0f, -66f), 6f);

            Scatter(places);
            foreach (Transform child in map.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, child.GetComponentInParent<Interactable>() ? 0 : StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return places;
        }

        static void Take(Vector3 at, float radius) => taken.Add((new Vector2(at.x, at.z), radius));

        static bool Free(Vector2 at, float radius)
        {
            foreach (var (other, size) in taken) if ((at - other).magnitude < radius + size) return false;
            return true;
        }

        static void BuildWalls(Transform map)
        {
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                for (int i = -12; i <= 12; i++)
                {
                    float height = 4.4f + (Mathf.Abs(i * 37 + side * 17) % 5) * 0.4f;
                    Block(map, "外壁", turn * new Vector3(i * 6.4f, height * 0.5f, Edge), new Vector3(6.3f, height, 1.2f), side * 90f, concrete, 0.94f);
                    if (i % 2 == 0) Block(map, "支柱", turn * new Vector3(i * 6.4f + 3.2f, 3.2f, Edge - 0.2f), new Vector3(0.7f, 6.4f, 1.6f), side * 90f, dark, 0.8f);
                }
            }
            // 外の景色。当たり判定は付けない
            var random = new System.Random(4);
            for (int i = 0; i < 34; i++)
            {
                float angle = i / 34f * Mathf.PI * 2f, distance = 118f + (float)random.NextDouble() * 16f, height = 14f + (float)random.NextDouble() * 30f;
                var at = new Vector3(Mathf.Sin(angle) * distance, height * 0.5f - 1f, Mathf.Cos(angle) * distance);
                Plain(Block(map, "遠くの廃墟", at, new Vector3(8f + (float)random.NextDouble() * 10f, height, 8f + (float)random.NextDouble() * 8f), (float)random.NextDouble() * 90f, i % 3 == 0 ? rust : concrete, 0.75f));
            }
        }

        static void Plain(GameObject block)
        {
            Object.DestroyImmediate(block.GetComponent<Collider>());
            block.layer = 0;
        }

        /// <summary>中央の闘技場。主の大爆発から隠れるための柱を、円く並べる。</summary>
        static void BuildCenter(Transform map)
        {
            Take(Vector3.zero, 27f);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 40f + 12f, distance = i % 2 == 0 ? 12.5f : 19f;
                Pillar(map, Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance, angle);
            }
            for (int i = 0; i < 5; i++)
                Block(map, "低い壁", Quaternion.Euler(0f, i * 72f + 40f, 0f) * new Vector3(0f, 0.6f, 23f), new Vector3(5f, 1.2f, 0.7f), i * 72f + 40f, concrete, 0.9f);

            var bell = new GameObject("主を呼ぶ鐘").transform;
            bell.SetParent(map, false);
            foreach (float x in new[] { -1.1f, 1.1f }) Block(bell, "鐘の柱", new Vector3(x, 1.7f, 0f), new Vector3(0.28f, 3.4f, 0.28f), 0f, dark, 0.85f);
            Plain(Block(bell, "鐘の梁", new Vector3(0f, 3.4f, 0f), new Vector3(2.9f, 0.28f, 0.36f), 0f, dark, 1f));
            Part(bell, "鐘", new Vector3(0f, 2.65f, 0f), new Vector3(1f, 1.1f, 1f), ochre, 0.55f);
            Part(bell, "鐘の光", new Vector3(0f, 2.05f, 0f), new Vector3(0.25f, 0.25f, 0.25f), Glow("鐘の光", new Color(0.6f, 0.4f, 1f), 1.6f), 1f);
            bell.gameObject.AddComponent<Bell>();
        }

        static void Pillar(Transform map, Vector3 at, float turn)
        {
            Block(map, "柱", at + Vector3.up * 2.2f, new Vector3(1.9f, 4.4f, 1.9f), turn, concrete, 0.82f);
            Block(map, "柱の土台", at + Vector3.up * 0.2f, new Vector3(2.4f, 0.4f, 2.4f), turn, dark, 0.92f);
        }

        // ---- 拠点 ----

        /// <param name="dress">拠点の中身。奥(+z)が地図の外側になる</param>
        static void Site(Places places, Vector3 at, System.Action<Transform> dress)
        {
            var site = new GameObject("拠点 " + dress.Method.Name).transform;
            site.SetParent(places.Root, false);
            site.SetPositionAndRotation(at, Quaternion.LookRotation(at));
            Take(at, 19f);
            // 中央から拠点へ続く道
            for (int i = 0; i < 6; i++)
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

        // ---- 拠点の間 ----

        static void Scatter(Places places)
        {
            var random = new System.Random(11);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            bool Find(float radius, out Vector3 at)
            {
                for (int i = 0; i < 200; i++)
                {
                    var p = new Vector2(Next(-72f, 72f), Next(-72f, 72f));
                    if (!Free(p, radius)) continue;
                    taken.Add((p, radius));
                    at = new Vector3(p.x, 0f, p.y);
                    return true;
                }
                at = default;
                return false;
            }

            var supplies = new GameObject("補給物資の落下点").transform;
            supplies.SetParent(places.Root, false);
            for (int i = 0; i < 9 && Find(3f, out var at); i++)
            {
                var point = new GameObject("落下点").transform;
                point.SetParent(supplies, false);
                point.SetPositionAndRotation(at, Quaternion.LookRotation(-at));
                places.SupplyPoints.Add(point);
            }
            // 箱は物陰に置き、探す楽しみを作る
            for (int i = 0; i < 18 && Find(4f, out var at); i++)
            {
                float turn = Next(0f, 360f);
                places.Chests.Add(BuildChest(places.Root, at, turn, false));
                var back = Quaternion.Euler(0f, turn, 0f);
                if (i % 2 == 0) Block(places.Root, "崩れた壁", at + back * new Vector3(0f, 1.4f, -1.6f), new Vector3(4.6f, 2.8f, 0.8f), turn, concrete, 0.86f);
                else Block(places.Root, "崩れた小屋", at + back * new Vector3(-1.9f, 1.3f, -0.4f), new Vector3(0.8f, 2.6f, 4f), turn, rust, 0.92f);
            }
            var paints = new[] { blue, teal, ochre, rust };
            for (int i = 0; i < 44 && Find(i % 3 == 0 ? 5.2f : 3.6f, out var at); i++)
            {
                float turn = Next(0f, 180f);
                if (i % 3 == 0) Container(places.Root, at, turn, paints[i / 3 % 4], dark);
                else if (i % 3 == 1) Pillar(places.Root, at, turn);
                else Block(places.Root, "低い壁", at + Vector3.up * 0.6f, new Vector3(4.6f, 1.2f, 0.7f), turn, concrete, 0.9f);
            }
        }

        // ---- 箱・補給所 ----

        static Chest BuildChest(Transform parent, Vector3 at, float turn, bool large)
        {
            var root = new GameObject(large ? "大きな箱" : "箱").transform;
            if (parent != null) root.SetParent(parent, false);
            root.localPosition = at;
            root.localRotation = Quaternion.Euler(0f, turn, 0f);
            root.gameObject.layer = Layers.Environment;
            float s = large ? 1.5f : 1f;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.35f, 0f) * s;
            collider.size = new Vector3(1.2f, 0.7f, 0.7f) * s;
            var visual = new GameObject("見た目").transform;
            visual.SetParent(root, false);
            visual.localScale = Vector3.one * s;
            Material body = large ? Mat("大きな箱", 0.34f, 0.14f, 0.09f, 0.5f, 0.35f) : Mat("弾薬箱", 0.2f, 0.27f, 0.14f, 0.2f, 0.3f), band = large ? ochre : dark;
            Part(visual, "箱", new Vector3(0f, 0.28f, 0f), new Vector3(1.2f, 0.56f, 0.7f), body, 1f);
            foreach (float x in new[] { -0.45f, 0.45f }) Part(visual, "帯", new Vector3(x, 0.28f, 0f), new Vector3(0.1f, 0.58f, 0.74f), band, 1f);
            var lid = new GameObject("ふた").transform;
            lid.SetParent(visual, false);
            lid.localPosition = new Vector3(0f, 0.57f, -0.35f);
            Part(lid, "板", new Vector3(0f, 0.06f, 0.35f), new Vector3(1.24f, 0.14f, 0.74f), band, 0.92f);
            var lamp = Part(visual, "目印", new Vector3(0f, 0.38f, 0.37f), new Vector3(0.5f, 0.1f, 0.04f), large ? Glow("大きな箱の光", new Color(1f, 0.55f, 0.1f), 1.6f) : Glow("弾薬の光", new Color(0.15f, 1f, 0.3f), 1.2f), 1f);
            var chest = root.gameObject.AddComponent<Chest>();
            Set(chest, ("lid", lid), ("lamp", lamp.GetComponent<Renderer>()));
            SetValue(chest, "large", p => p.boolValue = large);
            return chest;
        }

        static void BuildCamp(Places places, Vector3 at, float turn)
        {
            Take(at, 5f);
            var root = new GameObject("補給所").transform;
            root.SetParent(places.Root, false);
            root.localPosition = at; root.localRotation = Quaternion.Euler(0f, turn, 0f);
            Block(root, "台", new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.8f, 0.9f), 0f, dark, 0.9f);
            Part(root, "発電機", new Vector3(0f, 1.05f, 0f), new Vector3(0.8f, 0.5f, 0.6f), teal, 0.85f);
            Part(root, "明かり", new Vector3(0f, 1.42f, 0f), new Vector3(0.3f, 0.26f, 0.3f), Glow("補給所の光", new Color(0.2f, 1f, 0.45f), 2f), 0.8f);
            Part(root, "旗ざお", new Vector3(-1.2f, 2.4f, -0.3f), new Vector3(0.09f, 4.8f, 0.09f), dark, 1f);
            Part(root, "旗", new Vector3(-0.62f, 4.2f, -0.3f), new Vector3(1.1f, 0.8f, 0.04f), Glow("補給所の旗", new Color(0.12f, 0.6f, 0.28f), 0.8f), 1f);
            var lamp = new GameObject("光").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, 2.1f, 0.5f);
            lamp.type = LightType.Point;
            lamp.color = new Color(0.4f, 1f, 0.6f);
            lamp.range = 8f;
            var camp = root.gameObject.AddComponent<Camp>();
            Set(camp, ("lamp", lamp));
            places.Camps.Add(camp);
        }

        static void Container(Transform map, Vector3 at, float turn, Material paint, Material frame)
        {
            var root = new GameObject("コンテナ").transform;
            root.SetParent(map, false);
            root.localPosition = at; root.localRotation = Quaternion.Euler(0f, turn, 0f);
            root.gameObject.layer = Layers.Environment;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.35f, 0f);
            collider.size = new Vector3(6.4f, 2.7f, 2.6f);
            Part(root, "本体", new Vector3(0f, 1.35f, 0f), new Vector3(6.2f, 2.5f, 2.4f), paint, 1f);
            for (int i = -5; i <= 5; i++)
                foreach (float z in new[] { -1.22f, 1.22f })
                    Part(root, "波板", new Vector3(i * 0.54f, 1.35f, z), new Vector3(0.24f, 2.2f, 0.1f), paint, 1f);
            foreach (float x in new[] { -3.1f, 3.1f })
                foreach (float z in new[] { -1.2f, 1.2f })
                    Part(root, "角", new Vector3(x, 1.35f, z), new Vector3(0.22f, 2.7f, 0.22f), frame, 1f);
            foreach (float y in new[] { 0.1f, 2.62f })
                foreach (float z in new[] { -1.2f, 1.2f })
                    Part(root, "枠", new Vector3(0f, y, z), new Vector3(6.2f, 0.18f, 0.2f), frame, 1f);
        }

        static void BakeNavigation(Transform map)
        {
            var surface = map.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = Layers.EnvironmentMask;
            surface.BuildNavMesh();
            string path = Generated + "/ArenaNavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
        }

    }
}
