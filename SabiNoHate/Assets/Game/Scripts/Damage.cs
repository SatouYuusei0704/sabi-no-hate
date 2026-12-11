using UnityEngine;

namespace SabiNoHate
{
    /// <summary>当たった場所の種類。敵ごとに、どこが弱点かを変えられる。</summary>
    public enum HitZone { Flesh, Armor, Core }

    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly HitZone Zone;

        public DamageInfo(float amount, Vector3 point, Vector3 direction, HitZone zone = HitZone.Flesh)
        {
            Amount = amount; Point = point; Direction = direction; Zone = zone;
        }
    }

    public readonly struct DamageResult
    {
        public readonly float Dealt;
        public readonly bool Weak;
        public readonly bool Killed;

        public DamageResult(float dealt, bool weak, bool killed) { Dealt = dealt; Weak = weak; Killed = killed; }
    }

    /// <summary>
    /// ダメージを受けるもの。体力を減らす処理は必ずここを通す。
    /// 協力プレイでは、この入口をホスト側だけで実行する。
    /// </summary>
    public interface IDamageable
    {
        DamageResult ApplyDamage(in DamageInfo info);
    }

    public static class Layers
    {
        public const int Environment = 6, Player = 7, Enemy = 8;
        public const int EnvironmentMask = 1 << Environment;
        public const int ShotMask = (1 << Environment) | (1 << Enemy);
    }

    /// <summary>音が出たことを敵に知らせる。</summary>
    public static class Noise
    {
        public static event System.Action<Vector3, float> Made;
        public static void Make(Vector3 position, float radius) => Made?.Invoke(position, radius);
    }
}
