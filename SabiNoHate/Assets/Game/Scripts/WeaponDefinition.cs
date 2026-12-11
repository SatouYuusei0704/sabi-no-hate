using UnityEngine;

namespace SabiNoHate
{
    public enum WeaponKind { Rifle, Smg, Shotgun, Marksman, MachineGun }

    /// <summary>武器の数値。Unity の画面で値を変えると、プログラムを触らずに調整できる。</summary>
    [CreateAssetMenu(menuName = "錆の果て/武器")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string displayName = "廃材ライフル";
        [Tooltip("銃の見た目")] public WeaponKind kind;
        [Tooltip("1発(散弾は1粒)の威力")] public float damage = 22f;
        [Tooltip("1回で出る弾の数")] public int pellets = 1;
        [Tooltip("押しっぱなしで連射できるか")] public bool automatic = true;
        [Tooltip("1分あたりの発射数")] public float roundsPerMinute = 600f;
        public int magazine = 30;
        public int reserve = 150;
        public float reloadSeconds = 2.0f;
        [Tooltip("腰だめの弾の散らばり(度)")] public float hipSpread = 1.7f;
        [Tooltip("構えたときの弾の散らばり(度)")] public float aimSpread = 0.15f;
        [Tooltip("1発ごとの跳ね上がり(度)")] public float recoil = 0.75f;
        [Tooltip("構えたときの視野(度)。小さいほど拡大する")] public float aimView = 52f;
        [Tooltip("持っているときの移動速度の倍率")] public float moveScale = 1f;
        [Tooltip("1発ごとに敵の体勢を崩す力")] public float stagger = 1f;
        [Tooltip("1発ごとにたまる属性の量")] public float buildup = 2.5f;
        public float range = 120f;
        [Tooltip("銃声が敵に聞こえる距離")] public float noiseRadius = 70f;
    }
}
