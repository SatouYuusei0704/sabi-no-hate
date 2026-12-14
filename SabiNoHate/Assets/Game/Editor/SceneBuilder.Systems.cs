using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SabiNoHate.EditorTools
{
    /// <summary>プレイヤーと、進行・画面表示・効果の組み立て。</summary>
    public static partial class SceneBuilder
    {
        static PlayerCharacter BuildPlayer(Vector3 at, float turn, WeaponDefinition firstWeapon, Mood mood)
        {
            var root = new GameObject("プレイヤー") { layer = Layers.Player };
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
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
            view.farClipPlane = 230f;
            view.fieldOfView = 72f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = mood.Haze;
            view.gameObject.AddComponent<AudioListener>();
            var extra = view.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true;
            extra.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var guns = new List<Object>();
            foreach (WeaponKind kind in System.Enum.GetValues(typeof(WeaponKind)))
            {
                var gun = BuildGun(kind, true);
                gun.transform.SetParent(view.transform, false);
                gun.transform.localPosition = new Vector3(0.19f, -0.2f, 0.5f);
                gun.transform.localScale = Vector3.one * 0.8f;
                guns.Add(gun);
            }

            var flash = new GameObject("発射の光").AddComponent<Light>();
            flash.transform.SetParent(view.transform, false);
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.7f, 0.35f);
            flash.intensity = 5f;
            flash.range = 7f;
            flash.enabled = false;

            if (mood.Lantern)
            {
                var lantern = new GameObject("携帯灯").AddComponent<Light>();
                lantern.transform.SetParent(view.transform, false);
                lantern.transform.localPosition = new Vector3(-0.25f, 0.1f, 0f);
                lantern.type = LightType.Spot;
                lantern.color = new Color(1f, 0.93f, 0.8f);
                lantern.intensity = 55f;
                lantern.range = 32f;
                lantern.spotAngle = 78f;
                lantern.innerSpotAngle = 30f;
            }

            var player = root.AddComponent<PlayerCharacter>();
            root.AddComponent<LocalInput>();
            Set(player, ("weapon", firstWeapon), ("view", view), ("muzzleFlash", flash));
            SetArray(player, "guns", guns.ToArray());
            return player;
        }

        /// <summary>両方のマップで使う、銃・敵・箱のひな形。</summary>
        /// <remarks>新しいシーンを開くと読み込んだ物が片付けられるので、場所だけ覚えておき、使うたびに読み直す。</remarks>
        sealed class Kit
        {
            readonly string[] weapons, displays, guardians;
            readonly string king, pylon, supply;

            public Kit(WeaponDefinition[] weapons, GameObject[] displays, Enemy[] guardians, Enemy king, Pylon pylon, Chest supply)
            {
                this.weapons = System.Array.ConvertAll(weapons, AssetDatabase.GetAssetPath);
                this.displays = System.Array.ConvertAll(displays, AssetDatabase.GetAssetPath);
                this.guardians = System.Array.ConvertAll(guardians, AssetDatabase.GetAssetPath);
                this.king = AssetDatabase.GetAssetPath(king);
                this.pylon = AssetDatabase.GetAssetPath(pylon);
                this.supply = AssetDatabase.GetAssetPath(supply);
            }

            public WeaponDefinition[] Weapons => System.Array.ConvertAll(weapons, AssetDatabase.LoadAssetAtPath<WeaponDefinition>);
            public Object[] Displays => System.Array.ConvertAll(displays, path => (Object)AssetDatabase.LoadAssetAtPath<GameObject>(path));
            public Object[] Guardians => System.Array.ConvertAll(guardians, path => (Object)AssetDatabase.LoadAssetAtPath<Enemy>(path));
            public Object King => AssetDatabase.LoadAssetAtPath<Enemy>(king);
            public Object Pylon => AssetDatabase.LoadAssetAtPath<Pylon>(pylon);
            public Object Supply => AssetDatabase.LoadAssetAtPath<Chest>(supply);
        }

        static Kit BuildKit()
        {
            var displays = new List<GameObject>();
            foreach (WeaponKind kind in System.Enum.GetValues(typeof(WeaponKind))) displays.Add(SavePrefab(BuildGun(kind, false), "銃_" + kind).gameObject);
            return new Kit(BuildWeapons(), displays.ToArray(), new[] { BuildRustEater(), BuildChimney(), BuildStalker() }, BuildKing(), BuildPylon(),
                SavePrefab(BuildChest(null, Vector3.zero, 0f, true), "補給物資"));
        }

        static void BuildSystems(PlayerCharacter player, Places places, Kit kit)
        {
            var systems = new GameObject("ゲームの進行");
            var run = systems.AddComponent<Expedition>();
            SetArray(run, "sites", places.Sites.ToArray());
            SetArray(run, "siteChests", places.SiteChests.ToArray());
            SetArray(run, "chests", places.Chests.ToArray());
            SetArray(run, "camps", places.Camps.ToArray());
            SetArray(run, "supplyPoints", places.SupplyPoints.ToArray());
            SetValue(run, "mapCenter", p => p.vector2Value = places.Center);
            SetValue(run, "mapHalf", p => p.floatValue = places.Half);
            Set(systems.AddComponent<GameFlow>(), ("player", player), ("expedition", run));
            systems.AddComponent<Sound>();

            var catalog = systems.AddComponent<Catalog>();
            SetArray(catalog, "weapons", kit.Weapons);
            SetArray(catalog, "gunDisplays", kit.Displays);
            SetArray(catalog, "guardians", kit.Guardians);
            Set(catalog, ("king", kit.King), ("pylon", kit.Pylon), ("supplyChest", kit.Supply),
                ("clearMaterial", Unlit("半透明", true)), ("solidMaterial", Unlit("光る色", false)));

            var hud = new GameObject("画面表示").AddComponent<Hud>();
            Set(hud, ("flow", systems.GetComponent<GameFlow>()));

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

    }
}
