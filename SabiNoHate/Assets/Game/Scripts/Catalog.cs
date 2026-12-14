using UnityEngine;

namespace SabiNoHate
{
    /// <summary>遊んでいる間に作り出す物の元(武器の一覧、敵、材質など)。</summary>
    public sealed class Catalog : MonoBehaviour
    {
        [SerializeField] WeaponDefinition[] weapons;
        [SerializeField] GameObject[] gunDisplays; // WeaponKind の順
        [SerializeField] Enemy[] guardians;
        [SerializeField] Enemy king;
        [SerializeField] Pylon pylon;
        [SerializeField] Chest supplyChest;
        [SerializeField] Material clearMaterial, solidMaterial;

        static Catalog current;
        public static Catalog Current => current != null ? current : current = FindFirstObjectByType<Catalog>();

        public WeaponDefinition[] Weapons => weapons;
        public Enemy[] Guardians => guardians;
        public Enemy King => king;
        public Pylon Pylon => pylon;
        public Chest SupplyChest => supplyChest;
        public Material ClearMaterial => clearMaterial;
        public Material SolidMaterial => solidMaterial;

        public GameObject GunDisplay(WeaponKind kind) => gunDisplays[(int)kind];
    }
}
