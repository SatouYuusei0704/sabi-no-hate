using UnityEngine;

namespace SabiNoHate
{
    /// <summary>補給所。体力・回復薬・弾を満たし、錆片でレベルを上げる。倒れたときは、ここから再開する。</summary>
    public sealed class Camp : Interactable
    {
        const float RefillEvery = 75f;
        [SerializeField] Light lamp;
        float wait;

        public bool Ready => wait <= 0f;

        void Update()
        {
            wait -= Time.deltaTime;
            lamp.intensity = Ready ? 9f + Mathf.Sin(Time.time * 7f) : 2.5f;
        }

        public override Vector3 Center => transform.position + Vector3.up * 0.8f;
        public override bool Usable(PlayerCharacter player) => !Expedition.Current.KingStage; // 主との戦いの間は使えない

        public override string Prompt(PlayerCharacter player)
        {
            var kit = player.Loadout;
            string refill = Ready ? "[F] 補給する" : $"次の補給まで {Mathf.CeilToInt(wait)} 秒";
            string level = kit.Level >= Loadout.MaxLevel ? "レベルは最大"
                : kit.CanLevelUp ? $"[F] レベルを上げる({kit.Level} → {kit.Level + 1}、錆片 {kit.LevelCost})"
                : $"レベル上げに必要な錆片 {kit.Scrap} / {kit.LevelCost}";
            return kit.CanLevelUp && !Ready ? level : refill + "    " + level;
        }

        public override void Use(PlayerCharacter player)
        {
            bool done = false;
            if (Ready)
            {
                wait = RefillEvery;
                player.Heal(player.MaxHealth);
                player.Loadout.RefillMedkits();
                player.Loadout.AddAmmo(3f);
                player.Notice("補給した", new Color(0.5f, 0.95f, 0.55f));
                done = true;
            }
            if (player.Loadout.LevelUp())
            {
                player.Notice($"レベル {player.Loadout.Level} ― 攻撃力と最大体力が上がった", new Color(1f, 0.74f, 0.2f));
                done = true;
            }
            Sound.Play2D(done ? Sound.LevelUp : Sound.Click, 0.6f);
        }
    }
}
