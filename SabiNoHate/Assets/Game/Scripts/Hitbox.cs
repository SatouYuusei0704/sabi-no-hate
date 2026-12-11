using UnityEngine;

namespace SabiNoHate
{
    /// <summary>敵の体の一部に付ける当たり判定。</summary>
    public sealed class Hitbox : MonoBehaviour
    {
        public HitZone zone = HitZone.Armor;
        IDamageable owner;
        public IDamageable Owner => owner ??= GetComponentInParent<IDamageable>();
    }
}
