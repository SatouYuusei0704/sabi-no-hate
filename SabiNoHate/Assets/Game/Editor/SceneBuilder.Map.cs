using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SabiNoHate.EditorTools
{
    /// <summary>どちらのマップでも使う部品(闘技場・箱・補給所・コンテナなど)。</summary>
    public static partial class SceneBuilder
    {
        sealed class Places
        {
            public Transform Root;
            /// <summary>最初に立つ場所と向き。</summary>
            public Vector3 Start;
            public float StartTurn;
            /// <summary>地図に表示する範囲。鐘はいつも座標の原点にある。</summary>
            public Vector2 Center;
            public float Half;
            public readonly List<Object> Sites = new(), SiteChests = new(), Chests = new(), Camps = new(), SupplyPoints = new();
        }

        static readonly List<(Vector2 at, float radius)> taken = new();
        static Material sand, road, concrete, rust, teal, dark, ochre, blue, rock;

        static void MapMaterials()
        {
            sand = Mat("砂", 0.56f, 0.48f, 0.37f); road = Mat("道", 0.4f, 0.36f, 0.31f); concrete = Mat("コンクリート", 0.5f, 0.49f, 0.47f);
            rust = Mat("錆", 0.45f, 0.21f, 0.11f, 0.35f, 0.25f); teal = Mat("色あせた青緑", 0.2f, 0.34f, 0.33f, 0.3f, 0.3f); dark = Mat("暗い鉄", 0.15f, 0.14f, 0.14f, 0.6f, 0.4f);
            ochre = Mat("黄土色", 0.6f, 0.4f, 0.15f, 0.3f, 0.3f); blue = Mat("色あせた青", 0.23f, 0.32f, 0.42f, 0.3f, 0.3f); rock = Mat("岩", 0.46f, 0.35f, 0.26f);
        }

        static void Take(Vector3 at, float radius) => taken.Add((new Vector2(at.x, at.z), radius));

        static bool Free(Vector2 at, float radius)
        {
            foreach (var (other, size) in taken) if ((at - other).magnitude < radius + size) return false;
            return true;
        }

        static void Plain(GameObject block)
        {
            Object.DestroyImmediate(block.GetComponent<Collider>());
            block.layer = 0;
        }

        /// <summary>鐘のある闘技場。主の大爆発から隠れるための柱を、円く並べる。</summary>
        static void BuildCenter(Transform map, float pillarHeight, bool lowWalls)
        {
            Take(Vector3.zero, 27f);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 40f + 12f, distance = i % 2 == 0 ? 12.5f : 19f;
                Pillar(map, Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance, angle, pillarHeight);
            }
            for (int i = 0; i < 5 && lowWalls; i++)
                Block(map, "低い壁", Quaternion.Euler(0f, i * 72f + 40f, 0f) * new Vector3(0f, 0.6f, 23f), new Vector3(5f, 1.2f, 0.7f), i * 72f + 40f, concrete, 0.9f);

            var bell = new GameObject("主を呼ぶ鐘").transform;
            bell.SetParent(map, false);
            foreach (float x in new[] { -1.1f, 1.1f }) Block(bell, "鐘の柱", new Vector3(x, 1.7f, 0f), new Vector3(0.28f, 3.4f, 0.28f), 0f, dark, 0.85f);
            Plain(Block(bell, "鐘の梁", new Vector3(0f, 3.4f, 0f), new Vector3(2.9f, 0.28f, 0.36f), 0f, dark, 1f));
            Part(bell, "鐘", new Vector3(0f, 2.65f, 0f), new Vector3(1f, 1.1f, 1f), ochre, 0.55f);
            Part(bell, "鐘の光", new Vector3(0f, 2.05f, 0f), new Vector3(0.25f, 0.25f, 0.25f), Glow("鐘の光", new Color(0.6f, 0.4f, 1f), 1.6f), 1f);
            bell.gameObject.AddComponent<Bell>();
        }

        static void Pillar(Transform map, Vector3 at, float turn, float height = 4.4f)
        {
            Block(map, "柱", at + Vector3.up * (height * 0.5f), new Vector3(1.9f, height, 1.9f), turn, concrete, height > 5f ? 1f : 0.82f);
            Block(map, "柱の土台", at + Vector3.up * 0.2f, new Vector3(2.4f, 0.4f, 2.4f), turn, dark, 0.92f);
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
            NoWalking(root);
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

        /// <summary>低い物は、そのままだと敵が上を歩くので、歩けない場所にする。</summary>
        static void NoWalking(Transform root)
        {
            var blocked = root.gameObject.AddComponent<NavMeshModifier>();
            blocked.overrideArea = true;
            blocked.area = 1; // Not Walkable
        }

        static void BuildCamp(Places places, Vector3 at, float turn)
        {
            Take(at, 5f);
            Take(at + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 4f, 3f); // 再開する場所をふさがない
            var root = new GameObject("補給所").transform;
            root.SetParent(places.Root, false);
            root.localPosition = at; root.localRotation = Quaternion.Euler(0f, turn, 0f);
            NoWalking(root);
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

        static void BakeNavigation(Transform map, string name)
        {
            var surface = map.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = Layers.EnvironmentMask;
            // 大きな面のままだと高さが粗くなり、敵が地面から浮いて歩く所ができる
            surface.buildHeightMesh = true;
            surface.BuildNavMesh();
            string path = $"{Generated}/{name}NavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
        }

    }
}
