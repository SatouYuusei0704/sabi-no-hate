using UnityEngine;

namespace SabiNoHate
{
    /// <summary>敵の数値。Unity の画面で値を変えて調整できる。</summary>
    [CreateAssetMenu(menuName = "錆の果て/敵")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string displayName = "錆喰い";
        public float health = 1800f;

        [Header("弱点")]
        [Tooltip("装甲に当たったときの倍率")] public float armorMultiplier = 0.3f;
        [Tooltip("閉じた炉心に当たったときの倍率")] public float closedCoreMultiplier = 1f;
        [Tooltip("開いた炉心に当たったときの倍率")] public float openCoreMultiplier = 2.5f;

        [Header("索敵")]
        public float sightRange = 45f;
        [Tooltip("見える範囲の角度(左右合計)")] public float sightAngle = 220f;

        [Header("移動")]
        public float chaseSpeed = 5.2f;
        public float chargeSpeed = 16f;

        [Header("攻撃力")]
        public float swipeDamage = 24f;
        public float chargeDamage = 42f;
        public float slamDamage = 34f;
        public float slamRadius = 5.5f;
    }
}
