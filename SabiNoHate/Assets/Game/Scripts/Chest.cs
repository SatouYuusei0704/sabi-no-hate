using UnityEngine;

namespace SabiNoHate
{
    /// <summary>戦利品の箱。大きい箱は、その場所の守護者を倒すまで開かない。</summary>
    public sealed class Chest : Interactable
    {
        [SerializeField] Transform lid;
        [SerializeField] Renderer lamp;
        [SerializeField] bool large;

        float opened;

        public bool Large => large;
        public bool Opened => opened > 0f;
        public bool Locked { get; set; }
        public Rarity Minimum { get; set; }

        public override float HoldSeconds => large ? 0.6f : 0.3f;
        public override bool Usable(PlayerCharacter player) => !Opened;
        public override string Prompt(PlayerCharacter player) => Locked ? "守護者を倒すと開く" : "[F] 長押しで開ける";

        void Update()
        {
            if (!Opened) return;
            opened += Time.deltaTime;
            lid.localRotation = Quaternion.RotateTowards(lid.localRotation, Quaternion.Euler(-105f, 0f, 0f), 300f * Time.deltaTime);
        }

        public override void Use(PlayerCharacter player)
        {
            if (Locked || Opened) { Sound.Play2D(Sound.Click, 0.6f); return; }
            opened = 0.001f;
            lamp.enabled = false;
            Sound.Play(Sound.ChestOpen, transform.position, 0.9f);
            Vector3 mouth = transform.position + Vector3.up * 0.5f;

            player.Loadout.AddAmmo(large ? 3f : 1.5f);
            ScrapPickup.Burst(mouth, large ? 180 : Random.Range(50, 100));
            if ((large || Random.value < 0.35f) && player.Loadout.AddMedkit()) player.Notice("回復薬 +1", new Color(0.5f, 0.95f, 0.55f));

            float luck = Expedition.Current.Luck + (large ? 0.35f : 0f);
            var minimum = large && Minimum < Rarity.Fine ? Rarity.Fine : Minimum;
            int weapons = large ? 2 : 1;
            for (int i = 0; i < weapons; i++)
            {
                var item = LootRoller.RollWeapon(Catalog.Current.Weapons, luck, minimum, () => Random.value);
                WeaponPickup.Drop(item, mouth, true, transform.forward * 1.8f + transform.right * (large ? i * 1.8f - 0.9f : 0f));
            }
        }
    }
}
