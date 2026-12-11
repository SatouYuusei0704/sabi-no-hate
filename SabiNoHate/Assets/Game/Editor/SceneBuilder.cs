using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SabiNoHate.EditorTools
{
    /// <summary>
    /// 最小版のシーン(マップ・プレイヤー・敵・光)を作る道具。
    /// メニュー「錆の果て > 最小版シーンを作り直す」で実行する。シーンに手で加えた変更は消えるので注意。
    /// 武器と敵の数値(Data フォルダ)は、すでにあれば上書きしない。
    /// </summary>
    public static class SceneBuilder
    {
        const string Root = "Assets/Game", Generated = Root + "/Generated", Data = Root + "/Data";
        public const string ScenePath = Root + "/Scenes/Arena.unity";

        static readonly Color Haze = new(0.8f, 0.69f, 0.55f);
        static readonly Dictionary<string, Material> materials = new();
        static readonly Dictionary<string, Mesh> meshes = new();

        [MenuItem("錆の果て/最小版シーンを作り直す")]
        static void BuildFromMenu()
        {
            if (EditorUtility.DisplayDialog("シーンを作り直す", "Arena シーンを最初から作り直します。シーンに手で加えた変更は消えます。", "作り直す", "やめる"))
                Build();
        }

        public static void Build()
        {
            materials.Clear();
            meshes.Clear();
            foreach (var folder in new[] { Generated, Data, Root + "/Scenes" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            SetUpProject();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetUpLight();
            var map = BuildMap();
            var player = BuildPlayer(new Vector3(0f, 0.05f, -17f));
            var enemy = BuildEnemy(new Vector3(0f, 0f, 13f));
            BuildSystems(player, enemy);
            BakeNavigation(map);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] 完了: " + ScenePath);
        }

        // ---- プロジェクト設定 ----

        static void SetUpProject()
        {
            PlayerSettings.companyName = "SabiNoHate";
            PlayerSettings.productName = "錆の果て";
            PlayerSettings.runInBackground = true;

            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(Layers.Environment).stringValue = "Environment";
            layers.GetArrayElementAtIndex(Layers.Player).stringValue = "Player";
            layers.GetArrayElementAtIndex(Layers.Enemy).stringValue = "Enemy";
            tags.ApplyModifiedPropertiesWithoutUndo();
            Physics.IgnoreLayerCollision(Layers.Player, Layers.Enemy, true);

            // 敵の体が大きいので、壁から離れて歩くように道の太さを決める
            var navigation = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var agent = navigation.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 1.1f;
            agent.FindPropertyRelative("agentHeight").floatValue = 2.2f;
            navigation.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static void SetUpLight()
        {
            var sun = new GameObject("夕日").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.84f, 0.66f);
            sun.intensity = 2.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(28f, -52f, 0f);

            var haze = Haze;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.74f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.58f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.35f, 0.29f);
            RenderSettings.reflectionIntensity = 0.3f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = haze;
            RenderSettings.fogDensity = 0.013f;
            RenderSettings.sun = sun;

            var profile = Recreate<VolumeProfile>(Generated + "/ArenaVolume.asset");
            var tone = AddEffect<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = AddEffect<Bloom>(profile);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.9f);
            var color = AddEffect<ColorAdjustments>(profile);
            color.postExposure.Override(0.1f);
            color.contrast.Override(10f);
            color.saturation.Override(-6f);
            var vignette = AddEffect<Vignette>(profile);
            vignette.intensity.Override(0.24f);

            var volume = new GameObject("画面の色調").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static T AddEffect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var effect = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }

        // ---- マップ ----

        static Transform BuildMap()
        {
            var map = new GameObject("マップ").transform;
            Material sand = Mat("砂", 0.56f, 0.48f, 0.37f), concrete = Mat("コンクリート", 0.5f, 0.49f, 0.47f), rust = Mat("錆", 0.45f, 0.21f, 0.11f, 0.35f, 0.25f);
            Material teal = Mat("色あせた青緑", 0.2f, 0.34f, 0.33f, 0.3f, 0.3f), dark = Mat("暗い鉄", 0.15f, 0.14f, 0.14f, 0.6f, 0.4f), ochre = Mat("黄土色", 0.6f, 0.4f, 0.15f, 0.3f, 0.3f), blue = Mat("色あせた青", 0.23f, 0.32f, 0.42f, 0.3f, 0.3f);

            Block(map, "地面", new Vector3(0f, -0.5f, 0f), new Vector3(90f, 1f, 90f), 0f, sand, 1f);

            // 外周の壁。突進をぶつけさせる場所にもなる
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                for (int i = -3; i <= 3; i++)
                {
                    float height = 4f + ((i * 37 + side * 17) % 5) * 0.22f;
                    Block(map, "外壁", turn * new Vector3(i * 6.4f, height * 0.5f, 22f), new Vector3(6.2f, height, 1.2f), side * 90f, concrete, 0.94f);
                    Block(map, "支柱", turn * new Vector3(i * 6.4f + 3.2f, 2.6f, 21.8f), new Vector3(0.6f, 5.2f, 1.6f), side * 90f, dark, 0.8f);
                }
            }

            Container(map, new Vector3(-9f, 0f, -3f), 12f, blue, dark);
            Container(map, new Vector3(10f, 0f, 3.5f), 78f, teal, dark);
            Container(map, new Vector3(-12.5f, 0f, 12f), -62f, ochre, dark);

            // 中央の柱と低い遮蔽物
            foreach (var p in new[] { new Vector3(-3.2f, 0f, 5f), new Vector3(3.6f, 0f, -6f), new Vector3(13f, 0f, -11f), new Vector3(-15f, 0f, -14f), new Vector3(5f, 0f, 15.5f) })
            {
                Block(map, "柱", p + Vector3.up * 2.2f, new Vector3(1.8f, 4.4f, 1.8f), p.x * 9f, concrete, 0.82f);
                Block(map, "柱の土台", p + Vector3.up * 0.2f, new Vector3(2.4f, 0.4f, 2.4f), p.x * 9f, dark, 0.92f);
            }
            Block(map, "低い壁", new Vector3(-4f, 0.6f, -11f), new Vector3(4.2f, 1.2f, 0.7f), 14f, concrete, 0.9f);
            Block(map, "低い壁", new Vector3(8f, 0.6f, -15.5f), new Vector3(3.6f, 1.2f, 0.7f), -24f, concrete, 0.9f);
            Block(map, "低い壁", new Vector3(16f, 0.6f, 13f), new Vector3(4.4f, 1.2f, 0.7f), 50f, concrete, 0.9f);

            // 外の景色。当たり判定は付けない
            var random = new System.Random(4);
            for (int i = 0; i < 22; i++)
            {
                float angle = i / 22f * Mathf.PI * 2f, distance = 34f + (float)random.NextDouble() * 9f, height = 5f + (float)random.NextDouble() * 13f;
                var at = new Vector3(Mathf.Sin(angle) * distance, height * 0.5f - 0.5f, Mathf.Cos(angle) * distance);
                var tower = Block(map, "遠くの廃墟", at, new Vector3(4f + (float)random.NextDouble() * 5f, height, 4f + (float)random.NextDouble() * 4f), (float)random.NextDouble() * 90f, i % 3 == 0 ? rust : concrete, 0.75f);
                Object.DestroyImmediate(tower.GetComponent<Collider>());
                tower.layer = 0;
            }

            Crate(map, new Vector3(-17f, 0f, 4f), 90f);
            Crate(map, new Vector3(17.5f, 0f, -4f), -90f);
            foreach (Transform child in map.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(child.gameObject, child.GetComponentInParent<AmmoCrate>() ? 0 : StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return map;
        }

        static void Container(Transform map, Vector3 at, float turn, Material paint, Material frame)
        {
            var root = new GameObject("コンテナ").transform;
            root.SetParent(map, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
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

        static void Crate(Transform map, Vector3 at, float turn)
        {
            var root = new GameObject("弾薬箱").transform;
            root.SetParent(map, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            root.gameObject.layer = Layers.Environment;
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.35f, 0f);
            collider.size = new Vector3(1.2f, 0.7f, 0.7f);
            Material green = Mat("弾薬箱", 0.2f, 0.27f, 0.14f, 0.2f, 0.3f), dark = Mat("暗い鉄", 0.15f, 0.14f, 0.14f);
            Part(root, "箱", new Vector3(0f, 0.28f, 0f), new Vector3(1.2f, 0.56f, 0.7f), green, 1f);
            var lid = new GameObject("ふた").transform;
            lid.SetParent(root, false);
            lid.localPosition = new Vector3(0f, 0.57f, -0.35f);
            Part(lid, "板", new Vector3(0f, 0.06f, 0.35f), new Vector3(1.24f, 0.12f, 0.74f), dark, 0.95f);
            var lamp = Part(root, "目印", new Vector3(0f, 0.38f, 0.37f), new Vector3(0.5f, 0.1f, 0.04f), Glow("弾薬の光", new Color(0.15f, 1f, 0.3f), 1.2f), 1f);
            Set(root.gameObject.AddComponent<AmmoCrate>(), ("lid", lid), ("lamp", lamp.GetComponent<Renderer>()));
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

        // ---- プレイヤー ----

        static PlayerCharacter BuildPlayer(Vector3 at)
        {
            var root = new GameObject("プレイヤー") { layer = Layers.Player };
            root.transform.position = at;
            var body = root.AddComponent<CharacterController>();
            body.radius = 0.35f;
            body.height = 1.8f;
            body.center = new Vector3(0f, 0.9f, 0f);
            body.stepOffset = 0.35f;
            body.skinWidth = 0.03f;
            body.minMoveDistance = 0f;

            var view = new GameObject("視点") { tag = "MainCamera" }.AddComponent<Camera>();
            view.transform.SetParent(root.transform, false);
            view.transform.localPosition = new Vector3(0f, 1.66f, 0f);
            view.nearClipPlane = 0.04f;
            view.farClipPlane = 160f;
            view.fieldOfView = 72f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Haze;
            view.gameObject.AddComponent<AudioListener>();
            var extra = view.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true;
            extra.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var gun = new GameObject("銃").transform;
            gun.SetParent(view.transform, false);
            gun.localPosition = new Vector3(0.19f, -0.2f, 0.5f);
            gun.localScale = Vector3.one * 0.8f;
            Material steel = Mat("銃の鉄", 0.3f, 0.29f, 0.28f, 0.5f, 0.35f), wrap = Mat("銃の布", 0.35f, 0.25f, 0.16f), rust = Mat("錆", 0.45f, 0.21f, 0.11f), glove = Mat("手袋", 0.2f, 0.17f, 0.14f);
            Part(gun, "機関部", new Vector3(0f, 0f, 0f), new Vector3(0.06f, 0.1f, 0.34f), steel, 0.9f);
            Part(gun, "銃身", new Vector3(0f, 0.015f, 0.34f), new Vector3(0.028f, 0.028f, 0.4f), steel, 1f);
            Part(gun, "先端", new Vector3(0f, 0.015f, 0.55f), new Vector3(0.045f, 0.045f, 0.08f), rust, 1f);
            Part(gun, "前の握り", new Vector3(0f, -0.005f, 0.26f), new Vector3(0.056f, 0.066f, 0.2f), wrap, 0.9f);
            Part(gun, "弾倉", new Vector3(0f, -0.12f, 0.06f), new Vector3(0.04f, 0.17f, 0.075f), rust, 0.95f, new Vector3(-12f, 0f, 0f));
            Part(gun, "握り", new Vector3(0f, -0.1f, -0.11f), new Vector3(0.042f, 0.12f, 0.055f), wrap, 0.9f, new Vector3(18f, 0f, 0f));
            Part(gun, "銃床", new Vector3(0f, -0.02f, -0.25f), new Vector3(0.05f, 0.085f, 0.18f), wrap, 0.9f);
            Part(gun, "後ろの照門", new Vector3(-0.019f, 0.075f, -0.06f), new Vector3(0.009f, 0.05f, 0.02f), steel, 1f);
            Part(gun, "後ろの照門", new Vector3(0.019f, 0.075f, -0.06f), new Vector3(0.009f, 0.05f, 0.02f), steel, 1f);
            Part(gun, "前の照星", new Vector3(0f, 0.065f, 0.5f), new Vector3(0.007f, 0.075f, 0.012f), steel, 1f);
            var sight = Part(gun, "照星の光", new Vector3(0f, 0.1f, 0.493f), new Vector3(0.008f, 0.008f, 0.006f), Glow("照星の光", new Color(1f, 0.3f, 0.04f), 1.6f), 1f);
            Part(gun, "左手", new Vector3(-0.012f, -0.05f, 0.25f), new Vector3(0.085f, 0.07f, 0.1f), glove, 0.85f);
            Part(gun, "左腕", new Vector3(-0.1f, -0.15f, 0.07f), new Vector3(0.085f, 0.09f, 0.36f), wrap, 0.9f, new Vector3(-28f, 28f, 0f));
            Part(gun, "右手", new Vector3(0.005f, -0.08f, -0.1f), new Vector3(0.075f, 0.09f, 0.09f), glove, 0.85f);
            Part(gun, "右腕", new Vector3(0.05f, -0.17f, -0.27f), new Vector3(0.09f, 0.1f, 0.34f), wrap, 0.9f, new Vector3(-24f, -14f, 0f));
            foreach (var part in gun.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;

            var muzzle = new GameObject("銃口").transform;
            muzzle.SetParent(gun, false);
            muzzle.localPosition = new Vector3(0f, 0.015f, 0.62f);
            var flash = muzzle.gameObject.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.7f, 0.35f);
            flash.intensity = 5f;
            flash.range = 7f;
            flash.enabled = false;

            var player = root.AddComponent<PlayerCharacter>();
            root.AddComponent<LocalInput>();
            Set(player, ("weapon", DataAsset<WeaponDefinition>("廃材ライフル")), ("view", view), ("gun", gun), ("sight", sight), ("muzzle", muzzle), ("muzzleFlash", flash));
            return player;
        }

        // ---- 敵 ----

        static RustEater BuildEnemy(Vector3 at)
        {
            var root = new GameObject("錆喰い") { layer = Layers.Enemy };
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
            var rigid = root.AddComponent<Rigidbody>();
            rigid.isKinematic = true;
            rigid.useGravity = false;
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 1.1f;
            agent.height = 2.2f;
            agent.acceleration = 26f;
            agent.angularSpeed = 260f;
            agent.stoppingDistance = 2f;
            agent.autoBraking = false;

            Material rust = Mat("錆の装甲", 0.42f, 0.17f, 0.08f, 0.45f, 0.35f), plate = Mat("敵の鉄板", 0.21f, 0.18f, 0.17f, 0.7f, 0.45f), bone = Mat("角", 0.55f, 0.46f, 0.34f);
            Material coreMaterial = Glow("炉心", new Color(1f, 0.55f, 0.12f), 2f), eyeMaterial = Glow("敵の目", new Color(1f, 0.12f, 0.05f), 2f);

            var visual = new GameObject("体").transform;
            visual.SetParent(root.transform, false);
            var torso = new GameObject("胴").transform;
            torso.SetParent(visual, false);
            torso.localPosition = new Vector3(0f, 1.5f, 0f);

            Armor(Part(torso, "胸", new Vector3(0f, 0.12f, 0.75f), new Vector3(2f, 1.35f, 1.3f), rust, 0.72f));
            Armor(Part(torso, "腹", new Vector3(0f, -0.1f, -0.45f), new Vector3(1.45f, 0.95f, 1.6f), plate, 0.85f));
            Part(torso, "肩の板", new Vector3(-0.85f, 0.45f, 0.75f), new Vector3(0.7f, 0.35f, 1.1f), plate, 0.6f, new Vector3(0f, 0f, 22f));
            Part(torso, "肩の板", new Vector3(0.85f, 0.45f, 0.75f), new Vector3(0.7f, 0.35f, 1.1f), plate, 0.6f, new Vector3(0f, 0f, -22f));
            for (int i = 0; i < 3; i++)
                Part(torso, "背びれ", new Vector3(0f, 0.95f - i * 0.02f, 1.15f - i * 0.38f), new Vector3(0.16f, 0.5f - i * 0.08f, 0.3f), bone, 0.2f, new Vector3(-24f, 0f, 0f));

            var core = Part(torso, "炉心", new Vector3(0f, 0.5f, -0.62f), new Vector3(0.78f, 0.78f, 0.78f), coreMaterial, 0.55f);
            var coreHit = core.gameObject.AddComponent<SphereCollider>();
            coreHit.radius = 0.62f;
            MakeHitbox(core, HitZone.Core);
            var coreLight = core.gameObject.AddComponent<Light>();
            coreLight.type = LightType.Point;
            coreLight.color = new Color(1f, 0.55f, 0.15f);
            coreLight.range = 6f;

            Transform Shell(string name, float side)
            {
                var hinge = new GameObject(name).transform;
                hinge.SetParent(torso, false);
                hinge.localPosition = new Vector3(0.66f * side, 0.35f, -0.62f);
                Armor(Part(hinge, "殻", new Vector3(-0.3f * side, 0.28f, 0f), new Vector3(0.62f, 0.16f, 1.15f), rust, 0.8f, new Vector3(0f, 0f, -38f * side)));
                return hinge;
            }
            Transform shellLeft = Shell("左の殻", -1f), shellRight = Shell("右の殻", 1f);

            var head = new GameObject("頭").transform;
            head.SetParent(torso, false);
            head.localPosition = new Vector3(0f, -0.05f, 1.45f);
            Armor(Part(head, "頭蓋", new Vector3(0f, 0f, 0.35f), new Vector3(1.05f, 0.75f, 0.9f), plate, 0.68f));
            Armor(Part(head, "額の板", new Vector3(0f, 0.12f, 0.85f), new Vector3(1.3f, 0.6f, 0.22f), rust, 0.8f, new Vector3(-14f, 0f, 0f)));
            Part(head, "あご", new Vector3(0f, -0.42f, 0.5f), new Vector3(0.75f, 0.2f, 0.75f), rust, 0.85f);
            Part(head, "角", new Vector3(-0.66f, 0.28f, 0.8f), new Vector3(0.24f, 0.95f, 0.24f), bone, 0.12f, new Vector3(62f, -14f, 0f));
            Part(head, "角", new Vector3(0.66f, 0.28f, 0.8f), new Vector3(0.24f, 0.95f, 0.24f), bone, 0.12f, new Vector3(62f, 14f, 0f));
            var eyes = new[]
            {
                Part(head, "目", new Vector3(-0.3f, -0.12f, 0.95f), new Vector3(0.22f, 0.09f, 0.08f), eyeMaterial, 1f, new Vector3(0f, 0f, -14f)).GetComponent<Renderer>(),
                Part(head, "目", new Vector3(0.3f, -0.12f, 0.95f), new Vector3(0.22f, 0.09f, 0.08f), eyeMaterial, 1f, new Vector3(0f, 0f, 14f)).GetComponent<Renderer>(),
            };

            var legs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                bool front = i < 2;
                var leg = new GameObject((side < 0f ? "左" : "右") + (front ? "前脚" : "後脚")).transform;
                leg.SetParent(visual, false);
                leg.localPosition = new Vector3((front ? 1.05f : 0.8f) * side, 1.45f, front ? 0.85f : -0.95f);
                float thick = front ? 0.52f : 0.42f;
                Armor(Part(leg, "もも", new Vector3(0.06f * side, -0.35f, 0f), new Vector3(thick, 0.85f, thick * 1.15f), rust, 1.15f));
                Armor(Part(leg, "すね", new Vector3(0.1f * side, -0.98f, 0.04f), new Vector3(thick * 0.8f, 0.75f, thick * 0.85f), plate, 0.8f));
                Part(leg, "足", new Vector3(0.1f * side, -1.35f, 0.14f), new Vector3(thick * 1.15f, 0.2f, thick * 1.6f), bone, 0.8f);
                legs[i] = leg;
            }

            var eyePoint = new GameObject("見る位置").transform;
            eyePoint.SetParent(root.transform, false);
            eyePoint.localPosition = new Vector3(0f, 1.9f, 0.6f);

            foreach (var child in visual.GetComponentsInChildren<Transform>()) child.gameObject.layer = Layers.Enemy;
            var looks = visual.gameObject.AddComponent<RustEaterBody>();
            Set(looks, ("torso", torso), ("head", head), ("core", core), ("shellLeft", shellLeft), ("shellRight", shellRight), ("coreRenderer", core.GetComponent<Renderer>()), ("coreLight", coreLight));
            SetArray(looks, "legs", legs);
            SetArray(looks, "eyes", eyes);
            var enemy = root.AddComponent<RustEater>();
            Set(enemy, ("definition", DataAsset<EnemyDefinition>("錆喰い")), ("body", looks), ("eye", eyePoint));
            return enemy;
        }

        static void Armor(Transform part)
        {
            part.gameObject.AddComponent<BoxCollider>();
            MakeHitbox(part, HitZone.Armor);
        }

        static void MakeHitbox(Transform part, HitZone zone) => part.gameObject.AddComponent<Hitbox>().zone = zone;

        // ---- 進行・表示・効果 ----

        static void BuildSystems(PlayerCharacter player, RustEater enemy)
        {
            var systems = new GameObject("ゲームの進行").transform;
            var flow = systems.gameObject.AddComponent<GameFlow>();
            Set(flow, ("player", player), ("enemy", enemy));
            systems.gameObject.AddComponent<Sound>();
            var hud = new GameObject("画面表示").AddComponent<Hud>();
            Set(hud, ("flow", flow));

            var fx = new GameObject("効果").AddComponent<Fx>();
            var particle = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/粒.mat");
            if (particle == null)
            {
                particle = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "粒" };
                AssetDatabase.CreateAsset(particle, Generated + "/粒.mat");
            }
            var tracer = Glow("弾道", new Color(1f, 0.62f, 0.22f), 2f);
            Set(fx, ("dust", Particles(fx.transform, "土ぼこり", particle, new Color(0.55f, 0.43f, 0.31f), 0.16f, 0.7f, 4.5f, 0.9f, 42f)),
                ("spark", Particles(fx.transform, "火花", particle, new Color(1f, 0.75f, 0.4f), 0.035f, 0.25f, 8f, 1.5f, 38f)),
                ("coreSpark", Particles(fx.transform, "炉心の火花", particle, new Color(1f, 0.5f, 0.1f), 0.075f, 0.45f, 9f, 1.2f, 55f)),
                ("tracerMaterial", tracer));
        }

        static ParticleSystem Particles(Transform parent, string name, Material material, Color color, float size, float life, float speed, float gravity, float angle)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            system.Stop();
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = color;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size * 1.4f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.2f, speed);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = gravity;
            main.maxParticles = 400;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.05f;
            var shrink = system.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = TaperedBox(1f);
            renderer.sharedMaterial = material;
            return system;
        }

        // ---- 部品 ----

        static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, float turn, Material material, float taper)
        {
            var block = Part(parent, name, center, size, material, taper, new Vector3(0f, turn, 0f)).gameObject;
            block.layer = Layers.Environment;
            block.AddComponent<BoxCollider>();
            return block;
        }

        /// <param name="taper">上の面の大きさ(下の面を1とする)。1より小さいと上がすぼむ。</param>
        static Transform Part(Transform parent, string name, Vector3 position, Vector3 size, Material material, float taper, Vector3 euler = default)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = size;
            part.AddComponent<MeshFilter>().sharedMesh = TaperedBox(taper);
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        static Mesh TaperedBox(float taper)
        {
            string key = $"箱_{Mathf.RoundToInt(taper * 100f)}";
            if (meshes.TryGetValue(key, out var mesh)) return mesh;
            string path = $"{Generated}/{key}.asset";
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = MakeTaperedBox(taper);
                mesh.name = key;
                AssetDatabase.CreateAsset(mesh, path);
            }
            return meshes[key] = mesh;
        }

        static Mesh MakeTaperedBox(float taper)
        {
            float b = 0.5f, t = 0.5f * taper;
            var corners = new[]
            {
                new Vector3(-b, -0.5f, -b), new Vector3(b, -0.5f, -b), new Vector3(b, -0.5f, b), new Vector3(-b, -0.5f, b),
                new Vector3(-t, 0.5f, -t), new Vector3(t, 0.5f, -t), new Vector3(t, 0.5f, t), new Vector3(-t, 0.5f, t),
            };
            int[][] faces = { new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 }, new[] { 4, 7, 6, 5 }, new[] { 0, 1, 2, 3 } };
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var face in faces)
            {
                int start = vertices.Count;
                foreach (int corner in face) vertices.Add(corners[corner]);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Mat(string name, float r, float g, float b, float metallic = 0f, float smoothness = 0.12f)
        {
            var material = LoadMaterial(name);
            material.SetColor("_BaseColor", new Color(r, g, b));
            material.SetFloat("_Metallic", metallic * 0.5f);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        static Material Glow(string name, Color color, float strength)
        {
            var material = LoadMaterial(name);
            material.SetColor("_BaseColor", new Color(color.r * 0.1f, color.g * 0.1f, color.b * 0.1f, 1f)); // 光の色がそのまま見えるように、地の色は暗くする
            material.SetFloat("_Smoothness", 0f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // これがないと光る設定が外される
            material.SetColor("_EmissionColor", color * strength);
            return material;
        }

        static Material LoadMaterial(string name)
        {
            if (materials.TryGetValue(name, out var material)) return material;
            string path = $"{Generated}/{name}.mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            return materials[name] = material;
        }

        static T DataAsset<T>(string name) where T : ScriptableObject
        {
            string path = $"{Data}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static T Recreate<T>(string path) where T : ScriptableObject
        {
            AssetDatabase.DeleteAsset(path);
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void Set(Object target, params (string name, Object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = serialized.FindProperty(name) ?? throw new System.ArgumentException($"{target.GetType().Name}.{name} がありません");
                if (value == null) throw new System.ArgumentNullException(name);
                property.objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object target, string name, Object[] values)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
