using UnityEngine;

namespace SabiNoHate
{
    /// <summary>敵の体の一部に付ける当たり判定。装甲は、撃ち続けると壊れて柔らかくなる。</summary>
    public sealed class Hitbox : MonoBehaviour
    {
        public HitZone zone = HitZone.Armor;
        [SerializeField] Material brokenMaterial;
        IDamageable owner;
        float worn;
        public IDamageable Owner => owner ??= GetComponentInParent<IDamageable>();

        /// <returns>この1発で壊れたら true</returns>
        public bool Wear(float amount, float limit)
        {
            if (zone != HitZone.Armor || brokenMaterial == null) return false;
            worn += amount;
            if (worn < limit) return false;
            zone = HitZone.Flesh;
            if (TryGetComponent(out Renderer look)) look.sharedMaterial = brokenMaterial;
            transform.localScale *= 0.86f;
            return true;
        }
    }
}
