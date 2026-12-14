using System;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>敵の行動の種類。どれを、いつ使うかは EnemyDefinition で組み合わせる。</summary>
    public enum MoveKind { Swipe, BackKick, Charge, Slam, Spit, Mortar, Beam, Volley, Pounce, Blink, Decoys, Nova, Shield }

    /// <summary>敵の行動1つ分の数値。</summary>
    [Serializable]
    public sealed class MoveSpec
    {
        public MoveKind kind;
        [Tooltip("予備動作・攻撃・攻撃後の隙の長さ(秒)")] public float windup = 0.5f;
        public float active = 0.3f, recover = 0.5f;
        [Tooltip("使う距離")] public float minRange;
        public float maxRange = 4f;
        [Tooltip("もう一度使えるまでの秒数")] public float cooldown = 3f;
        [Tooltip("選ばれやすさ。0 なら、自分からは選ばない")] public float weight = 1f;
        [Tooltip("この段階から使う(0 が最初)")] public int phase;
        [Tooltip("この段階になった瞬間に必ず使う。-1 なら使わない")] public int onPhase = -1;
        [Tooltip("相手が背後にいるときだけ使う")] public bool behind;
        [Tooltip("見えていなくても使う")] public bool blind;
        [Tooltip("攻撃の後の隙に炉心が開く")] public bool opensCore;
        public float damage = 30f;
        [Tooltip("弾や爆発の数")] public int count = 1;
        [Tooltip("届く範囲や爆発の大きさ")] public float radius = 4f;
        [Tooltip("続けて出す行動と、その確率")] public MoveKind followUp;
        [Range(0f, 1f)] public float followChance;
    }

    public enum EnemyStyle { Rush, Keep, Circle }

    /// <summary>敵の数値。Unity の画面で値を変えて調整できる。</summary>
    [CreateAssetMenu(menuName = "錆の果て/敵")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string displayName = "錆喰い";
        public float health = 5000f;
        [Tooltip("体の半径")] public float radius = 1.3f;

        [Header("弱点")]
        [Tooltip("装甲に当たったときの倍率")] public float armorMultiplier = 0.3f;
        [Tooltip("閉じた炉心に当たったときの倍率")] public float closedCoreMultiplier = 1.2f;
        [Tooltip("開いた炉心に当たったときの倍率")] public float openCoreMultiplier = 2.5f;
        [Tooltip("装甲1枚が壊れるまでに受ける威力")] public float plateHealth = 420f;
        [Tooltip("体勢が崩れるまでの量")] public float poise = 100f;
        [Tooltip("予備動作中に炉心を撃たれたとき、体勢の崩れ方が何倍になるか")] public float counter = 1.5f;
        public float stunSeconds = 4f;

        [Header("索敵")]
        public float sightRange = 34f;
        [Tooltip("見える範囲の角度(左右合計)")] public float sightAngle = 240f;
        [Tooltip("持ち場からこれ以上離れた相手は追わない")] public float leash = 42f;

        [Header("動き方")]
        public EnemyStyle style;
        public float speed = 6f;
        public float chargeSpeed = 19f;
        [Tooltip("保とうとする距離(突っ込んでくる敵では使わない)")] public float keepDistance = 14f;
        [Tooltip("攻撃と攻撃の間の秒数")] public float rest = 0.45f;
        [Tooltip("続けて出せる行動の最大数")] public int maxCombo = 2;
        [Tooltip("体力がこの割合を切るたびに段階が進む")] public float[] phaseAt = { 0.55f };
        public MoveSpec[] moves = Array.Empty<MoveSpec>();

        [Header("報酬")]
        public int scrap = 350;
    }
}
