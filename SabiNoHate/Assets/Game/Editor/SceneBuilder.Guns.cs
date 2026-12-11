using UnityEngine;
using UnityEngine.Rendering;

namespace SabiNoHate.EditorTools
{
    /// <summary>武器の最初の数値と、銃の形。</summary>
    public static partial class SceneBuilder
    {
        static WeaponDefinition[] BuildWeapons() => new[]
        {
            DataAsset<WeaponDefinition>("廃材ライフル", w => { w.displayName = "廃材ライフル"; w.reserve = 270; }),
            DataAsset<WeaponDefinition>("釘打ち短機関銃", w =>
            {
                w.displayName = "釘打ち短機関銃"; w.kind = WeaponKind.Smg; w.damage = 16f; w.roundsPerMinute = 850f; w.magazine = 36; w.reserve = 324; w.reloadSeconds = 1.6f;
                w.hipSpread = 1.9f; w.aimSpread = 0.5f; w.recoil = 0.5f; w.aimView = 58f; w.moveScale = 1.06f; w.stagger = 0.7f; w.buildup = 2.2f; w.range = 70f;
            }),
            DataAsset<WeaponDefinition>("配管散弾銃", w =>
            {
                w.displayName = "配管散弾銃"; w.kind = WeaponKind.Shotgun; w.damage = 19f; w.pellets = 9; w.automatic = false; w.roundsPerMinute = 85f; w.magazine = 7; w.reserve = 70; w.reloadSeconds = 2.3f;
                w.hipSpread = 4f; w.aimSpread = 2.8f; w.recoil = 3.2f; w.aimView = 60f; w.stagger = 1.5f; w.buildup = 2.2f; w.range = 45f;
            }),
            DataAsset<WeaponDefinition>("鉄骨狙撃銃", w =>
            {
                w.displayName = "鉄骨狙撃銃"; w.kind = WeaponKind.Marksman; w.damage = 160f; w.automatic = false; w.roundsPerMinute = 78f; w.magazine = 6; w.reserve = 60; w.reloadSeconds = 2.6f;
                w.hipSpread = 3.4f; w.aimSpread = 0.02f; w.recoil = 3.4f; w.aimView = 28f; w.moveScale = 0.97f; w.stagger = 14f; w.buildup = 19f; w.range = 200f;
            }),
            DataAsset<WeaponDefinition>("解体機関銃", w =>
            {
                w.displayName = "解体機関銃"; w.kind = WeaponKind.MachineGun; w.damage = 25f; w.roundsPerMinute = 540f; w.magazine = 75; w.reserve = 300; w.reloadSeconds = 3.8f;
                w.hipSpread = 2.7f; w.aimSpread = 0.5f; w.recoil = 0.85f; w.aimView = 57f; w.moveScale = 0.88f; w.stagger = 1.3f; w.buildup = 2.4f;
            }),
        };

        /// <param name="held">手に持つ方なら腕も付ける。落ちている方なら付けない</param>
        static GunModel BuildGun(WeaponKind kind, bool held)
        {
            var gun = new GameObject("銃 " + kind).transform;
            Material steel = Mat("銃の鉄", 0.3f, 0.29f, 0.28f, 0.5f, 0.35f), wrap = Mat("銃の布", 0.35f, 0.25f, 0.16f), worn = Mat("錆", 0.45f, 0.21f, 0.11f), glove = Mat("手袋", 0.2f, 0.17f, 0.14f);
            // 銃身の長さ・太さと、弾倉の形で種類の違いを見せる
            (float barrel, float thick, float bodyLength, Vector3 magazine, float magazineTilt) = kind switch
            {
                WeaponKind.Smg => (0.2f, 0.034f, 0.26f, new Vector3(0.036f, 0.24f, 0.05f), -4f),
                WeaponKind.Shotgun => (0.46f, 0.052f, 0.3f, new Vector3(0.05f, 0.04f, 0.34f), 0f),
                WeaponKind.Marksman => (0.66f, 0.03f, 0.4f, new Vector3(0.042f, 0.1f, 0.1f), 0f),
                WeaponKind.MachineGun => (0.46f, 0.045f, 0.4f, new Vector3(0.15f, 0.16f, 0.17f), 0f),
                _ => (0.4f, 0.028f, 0.34f, new Vector3(0.04f, 0.17f, 0.075f), -12f),
            };
            float front = bodyLength * 0.5f, end = front + barrel;
            Part(gun, "機関部", Vector3.zero, new Vector3(kind == WeaponKind.MachineGun ? 0.08f : 0.06f, 0.1f, bodyLength), steel, 0.9f);
            Part(gun, "銃身", new Vector3(0f, 0.015f, front + barrel * 0.5f), new Vector3(thick, thick, barrel), steel, 1f);
            Part(gun, "先端", new Vector3(0f, 0.015f, end - 0.02f), new Vector3(thick * 1.6f, thick * 1.6f, 0.08f), worn, 1f);
            if (kind == WeaponKind.Shotgun)
            {
                Part(gun, "弾の筒", new Vector3(0f, -0.04f, front + 0.17f), magazine, worn, 1f);
                Part(gun, "前の握り", new Vector3(0f, -0.04f, front + 0.14f), new Vector3(0.075f, 0.07f, 0.16f), wrap, 0.9f);
            }
            else
            {
                Part(gun, "弾倉", new Vector3(0f, -0.04f - magazine.y * 0.5f, 0.06f), magazine, worn, 0.95f, new Vector3(magazineTilt, 0f, 0f));
                Part(gun, "前の握り", new Vector3(0f, -0.005f, front + 0.09f), new Vector3(0.056f, 0.066f, 0.2f), wrap, 0.9f);
            }
            bool scoped = kind == WeaponKind.Marksman;
            if (scoped)
            {
                Part(gun, "照準器の台", new Vector3(0f, 0.06f, 0.02f), new Vector3(0.02f, 0.03f, 0.12f), steel, 1f);
                foreach (float x in new[] { -0.024f, 0.024f }) Part(gun, "照準器の枠", new Vector3(x, 0.1f, 0.02f), new Vector3(0.006f, 0.054f, 0.14f), steel, 1f);
                foreach (float y in new[] { 0.074f, 0.126f }) Part(gun, "照準器の枠", new Vector3(0f, y, 0.02f), new Vector3(0.054f, 0.006f, 0.14f), steel, 1f);
            }
            else
            {
                foreach (float x in new[] { -0.019f, 0.019f }) Part(gun, "後ろの照門", new Vector3(x, 0.075f, -0.06f), new Vector3(0.009f, 0.05f, 0.02f), steel, 1f);
                Part(gun, "前の照星", new Vector3(0f, 0.065f, end - 0.08f), new Vector3(0.007f, 0.075f, 0.012f), steel, 1f);
            }
            if (kind == WeaponKind.MachineGun)
                foreach (float x in new[] { -0.05f, 0.05f }) Part(gun, "二脚", new Vector3(x, -0.05f, end - 0.12f), new Vector3(0.012f, 0.16f, 0.012f), steel, 1f, new Vector3(0f, 0f, x * 500f));
            Part(gun, "握り", new Vector3(0f, -0.1f, -0.11f), new Vector3(0.042f, 0.12f, 0.055f), wrap, 0.9f, new Vector3(18f, 0f, 0f));
            if (kind != WeaponKind.Smg) Part(gun, "銃床", new Vector3(0f, -0.02f, -front - 0.08f), new Vector3(0.05f, 0.085f, 0.18f), wrap, 0.9f);

            var sight = Part(gun, "照星の光", new Vector3(0f, 0.1f, scoped ? 0.06f : end - 0.087f), Vector3.one * (scoped ? 0.0022f : 0.008f), Glow("照星の光", new Color(1f, 0.3f, 0.04f), 1.6f), 1f);
            var rarityMark = Part(gun, "希少度の印", new Vector3(0f, 0.052f, -front * 0.45f), new Vector3(0.03f, 0.005f, bodyLength * 0.3f), steel, 1f);
            var elementMark = Part(gun, "属性の印", new Vector3(0f, 0.015f, end - 0.1f), new Vector3(thick * 1.35f, thick * 1.35f, 0.03f), steel, 1f);
            if (held)
            {
                float hand = front + (kind == WeaponKind.Shotgun ? 0.14f : 0.08f);
                Part(gun, "左手", new Vector3(-0.012f, -0.05f, hand), new Vector3(0.085f, 0.07f, 0.1f), glove, 0.85f);
                Part(gun, "左腕", new Vector3(-0.1f, -0.15f, hand - 0.18f), new Vector3(0.085f, 0.09f, 0.36f), wrap, 0.9f, new Vector3(-28f, 28f, 0f));
                Part(gun, "右手", new Vector3(0.005f, -0.08f, -0.1f), new Vector3(0.075f, 0.09f, 0.09f), glove, 0.85f);
                Part(gun, "右腕", new Vector3(0.05f, -0.17f, -0.27f), new Vector3(0.09f, 0.1f, 0.34f), wrap, 0.9f, new Vector3(-24f, -14f, 0f));
            }
            foreach (var part in gun.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;

            var muzzle = Child(gun, "銃口", new Vector3(0f, 0.015f, end + 0.05f));
            var model = gun.gameObject.AddComponent<GunModel>();
            Set(model, ("sight", sight), ("muzzle", muzzle), ("rarityMark", rarityMark.GetComponent<Renderer>()), ("elementMark", elementMark.GetComponent<Renderer>()));
            return model;
        }
    }
}
