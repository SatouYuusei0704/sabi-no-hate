using UnityEngine;

namespace SabiNoHate
{
    /// <summary>手に持つ銃の見た目1つ分。希少度と属性の色を、飾りの部分に付ける。</summary>
    public sealed class GunModel : MonoBehaviour
    {
        public Transform sight, muzzle;
        public Renderer rarityMark, elementMark;

        public void Dress(WeaponItem item)
        {
            rarityMark.enabled = item.Rarity != Rarity.Common;
            rarityMark.sharedMaterial = Shapes.Paint(Rarities.Color(item.Rarity) * 0.8f, true);
            elementMark.enabled = item.Element != Element.None;
            elementMark.sharedMaterial = Shapes.Paint(Elements.Color(item.Element) * 1.8f, true);
        }
    }
}
