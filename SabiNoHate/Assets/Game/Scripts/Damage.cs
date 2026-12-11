using UnityEngine;

namespace SabiNoHate
{
    /// <summary>当たった場所の種類。装甲は撃ち続けると壊れて、下の Flesh が出る。</summary>
    public enum HitZone { Flesh, Armor, Core }

    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly HitZone Zone;
        public readonly Element Element;
        /// <summary>体勢を崩す力と、属性をためる力。</summary>
        public readonly float Stagger, Buildup;
        public readonly Hitbox Part;

        public DamageInfo(float amount, Vector3 point, Vector3 direction, HitZone zone = HitZone.Flesh,
            Element element = Element.None, float stagger = 0f, float buildup = 0f, Hitbox part = null)
        {
            Amount = amount; Point = point; Direction = direction; Zone = zone;
            Element = element; Stagger = stagger; Buildup = buildup; Part = part;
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

    public enum Element { None, Fire, Shock, Frost }

    /// <summary>属性の名前・色・相性。火は冷に、冷は雷に、雷は火に弱い。</summary>
    public static class Elements
    {
        public static readonly Element[] Real = { Element.Fire, Element.Shock, Element.Frost };

        public static string Name(Element e) => e switch { Element.Fire => "火", Element.Shock => "雷", Element.Frost => "冷", _ => "無" };

        public static Color Color(Element e) => e switch
        {
            Element.Fire => new Color(1f, 0.36f, 0.08f),
            Element.Shock => new Color(0.95f, 0.85f, 0.2f),
            Element.Frost => new Color(0.3f, 0.75f, 1f),
            _ => new Color(0.93f, 0.89f, 0.8f),
        };

        public static Element WeaknessOf(Element body) => body switch
        {
            Element.Fire => Element.Frost,
            Element.Frost => Element.Shock,
            Element.Shock => Element.Fire,
            _ => Element.None,
        };
    }
}
