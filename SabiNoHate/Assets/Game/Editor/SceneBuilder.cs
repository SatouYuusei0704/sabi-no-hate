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
    /// シーン(マップ・プレイヤー・光)と、敵・銃・箱のひな形を作る道具。
    /// メニュー「錆の果て > シーンを作り直す」で実行する。シーンに手で加えた変更は消えるので注意。
    /// 武器と敵の数値(Data フォルダ)は、すでにあれば上書きしない。
    /// </summary>
    public static partial class SceneBuilder
    {
        const string Root = "Assets/Game", Generated = Root + "/Generated", Data = Root + "/Data", Prefabs = Root + "/Prefabs";
        public static readonly string[] ScenePaths = { Root + "/Scenes/Arena.unity", Root + "/Scenes/Dungeon.unity" };

        static readonly Dictionary<string, Material> materials = new();
        static readonly Dictionary<string, Mesh> meshes = new();
        static bool resetData;

        [MenuItem("錆の果て/シーンを作り直す")]
        static void BuildFromMenu()
        {
            if (EditorUtility.DisplayDialog("シーンを作り直す", "2つのマップのシーンを最初から作り直します。シーンに手で加えた変更は消えます。", "作り直す", "やめる"))
                Build();
        }

        [MenuItem("錆の果て/武器と敵の数値も最初の値に戻す")]
        static void ResetFromMenu()
        {
            if (EditorUtility.DisplayDialog("数値を戻す", "シーンを作り直し、Data フォルダの武器と敵の数値も最初の値に戻します。自分で変えた数値は消えます。", "戻す", "やめる"))
                BuildWithDefaults();
        }

        public static void BuildWithDefaults()
        {
            resetData = true;
            try { Build(); }
            finally { resetData = false; }
        }

        public static void Build()
        {
            materials.Clear();
            meshes.Clear();
            foreach (var folder in new[] { Generated, Data, Prefabs, Root + "/Scenes" }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            SetUpProject();

            // ひな形は両方のマップで使うので、先に1度だけ作る
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MapMaterials();
            var kit = BuildKit();
            BuildScene(ScenePaths[0], Wasteland, kit, BuildWasteland);
            BuildScene(ScenePaths[1], Underground, kit, BuildDungeon);

            EditorBuildSettings.scenes = System.Array.ConvertAll(ScenePaths, path => new EditorBuildSettingsScene(path, true));
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] 完了: " + string.Join(", ", ScenePaths));
        }

        static void BuildScene(string path, Mood mood, Kit kit, System.Func<Places> build)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            materials.Clear();
            meshes.Clear();
            MapMaterials();
            SetUpLight(mood, name);
            var places = build();
            foreach (Transform child in places.Root.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, child.GetComponentInParent<Interactable>() ? 0 : StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            var player = BuildPlayer(places.Start, places.StartTurn, kit.Weapons[0], mood);
            BuildSystems(player, places, kit);
            BakeNavigation(places.Root, name);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[SceneBuilder] {name}: 拠点 {places.Sites.Count}、箱 {places.Chests.Count}、補給所 {places.Camps.Count}、落下点 {places.SupplyPoints.Count}");
        }

        /// <summary>マップごとの光と空気。</summary>
        sealed class Mood
        {
            public Color Haze, Sky, Equator, Ground;
            public float Fog, Exposure;
            public bool Sun, Lantern;
        }

        static readonly Mood Wasteland = new()
        {
            Haze = new(0.8f, 0.69f, 0.55f), Sky = new(0.74f, 0.74f, 0.8f), Equator = new(0.66f, 0.58f, 0.52f), Ground = new(0.42f, 0.35f, 0.29f),
            Fog = 0.0085f, Exposure = 0.1f, Sun = true,
        };
        static readonly Mood Underground = new()
        {
            Haze = new(0.06f, 0.055f, 0.06f), Sky = new(0.2f, 0.21f, 0.25f), Equator = new(0.2f, 0.185f, 0.18f), Ground = new(0.13f, 0.11f, 0.1f),
            Fog = 0.016f, Exposure = 0.25f, Lantern = true,
        };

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

        static void SetUpLight(Mood mood, string name)
        {
            if (mood.Sun) BuildSun();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = mood.Sky;
            RenderSettings.ambientEquatorColor = mood.Equator;
            RenderSettings.ambientGroundColor = mood.Ground;
            RenderSettings.reflectionIntensity = mood.Sun ? 0.3f : 0.1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = mood.Haze;
            RenderSettings.fogDensity = mood.Fog;

            var profile = Recreate<VolumeProfile>($"{Generated}/{name}Volume.asset");
            var tone = AddEffect<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);
            var bloom = AddEffect<Bloom>(profile);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.9f);
            var color = AddEffect<ColorAdjustments>(profile);
            color.postExposure.Override(mood.Exposure);
            color.contrast.Override(10f);
            color.saturation.Override(-6f);
            var vignette = AddEffect<Vignette>(profile);
            vignette.intensity.Override(0.24f);

            var volume = new GameObject("画面の色調").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static void BuildSun()
        {
            var sun = new GameObject("夕日").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.84f, 0.66f);
            sun.intensity = 2.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(28f, -52f, 0f);
            RenderSettings.sun = sun;
        }

        static T AddEffect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var effect = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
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

        /// <summary>数値のファイル。すでにあるときは、手で変えた値を残すためそのまま使う。</summary>
        static T DataAsset<T>(string name, System.Action<T> fill) where T : ScriptableObject
        {
            string path = $"{Data}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null && !resetData) return asset;
            var fresh = ScriptableObject.CreateInstance<T>();
            fresh.name = name;
            fill(fresh);
            if (asset == null) AssetDatabase.CreateAsset(asset = fresh, path);
            else
            {
                EditorUtility.CopySerialized(fresh, asset);
                EditorUtility.SetDirty(asset);
                Object.DestroyImmediate(fresh);
            }
            return asset;
        }

        /// <summary>組み立てた物をひな形として保存し、シーンからは取り除く。</summary>
        static T SavePrefab<T>(T built, string name) where T : Component
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(built.gameObject, $"{Prefabs}/{name}.prefab");
            Object.DestroyImmediate(built.gameObject);
            return prefab.GetComponent<T>();
        }

        /// <summary>半透明や光るだけの材質。影や光の計算をしないので軽い。</summary>
        static Material Unlit(string name, bool clear)
        {
            string path = $"{Generated}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name }, path);
            material.SetFloat("_Cull", 0f); // 裏からも見える
            material.doubleSidedGI = true;
            if (!clear) return material;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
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

        static void SetValue(Object target, string name, System.Action<SerializedProperty> write)
        {
            var serialized = new SerializedObject(target);
            write(serialized.FindProperty(name));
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
