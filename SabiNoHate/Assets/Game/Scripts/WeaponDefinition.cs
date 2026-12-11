using UnityEngine;

namespace SabiNoHate
{
    /// <summary>武器の数値。Unity の画面で値を変えると、プログラムを触らずに調整できる。</summary>
    [CreateAssetMenu(menuName = "錆の果て/武器")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string displayName = "廃材ライフル";
        public float damage = 22f;
        [Tooltip("1分あたりの発射数")] public float roundsPerMinute = 600f;
        public int magazine = 30;
        public int reserve = 150;
        public float reloadSeconds = 2.0f;
        [Tooltip("腰だめの弾の散らばり(度)")] public float hipSpread = 1.7f;
        [Tooltip("構えたときの弾の散らばり(度)")] public float aimSpread = 0.15f;
        [Tooltip("1発ごとの跳ね上がり(度)")] public float recoil = 0.75f;
        public float range = 120f;
        [Tooltip("銃声が敵に聞こえる距離")] public float noiseRadius = 70f;
    }
}
