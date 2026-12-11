using System;

namespace SabiNoHate
{
    /// <summary>弾数・連射間隔・リロードの計算だけを受け持つ。画面や音には触れない。</summary>
    public sealed class WeaponState
    {
        readonly float interval, reloadSeconds;
        float cooldown, fireRate = 1f, reloadSpeed = 1f;

        public int MagazineSize { get; private set; }
        public int Magazine { get; private set; }
        public int Reserve { get; private set; }
        public float ReloadLeft { get; private set; }
        public bool Reloading => ReloadLeft > 0f;
        public float ReloadProgress => Reloading ? 1f - ReloadLeft / reloadSeconds : 0f;

        public WeaponState(int magazineSize, int reserve, float roundsPerMinute, float reloadSeconds)
        {
            MagazineSize = magazineSize;
            this.reloadSeconds = reloadSeconds;
            interval = 60f / roundsPerMinute;
            Magazine = magazineSize;
            Reserve = reserve;
        }

        /// <summary>特殊効果や強化を反映する。</summary>
        public void Tune(int magazineSize, float fireRate, float reloadSpeed)
        {
            MagazineSize = magazineSize;
            this.fireRate = fireRate;
            this.reloadSpeed = reloadSpeed;
        }

        public void Tick(float dt)
        {
            // 連射中の端数は次の発射に持ち越し、fps が違っても連射速度を同じにする
            cooldown = Math.Max(cooldown - dt * fireRate, -dt);
            if (!Reloading) return;
            ReloadLeft -= dt * reloadSpeed;
            if (ReloadLeft > 0f) return;
            ReloadLeft = 0f;
            int moved = Math.Min(Math.Max(0, MagazineSize - Magazine), Reserve);
            Magazine += moved;
            Reserve -= moved;
        }

        public bool TryFire()
        {
            if (Reloading || Magazine <= 0 || cooldown > 0f) return false;
            cooldown += interval;
            Magazine--;
            return true;
        }

        public bool TryReload()
        {
            if (Reloading || Magazine >= MagazineSize || Reserve <= 0) return false;
            ReloadLeft = reloadSeconds;
            return true;
        }

        public void CancelReload() => ReloadLeft = 0f;
        public void AddReserve(int rounds) => Reserve += rounds;
    }
}
