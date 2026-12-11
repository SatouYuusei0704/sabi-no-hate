using UnityEngine;

namespace SabiNoHate
{
    /// <summary>
    /// 1フレーム分の操作。プレイヤーはキーボードを直接見ず、これだけを受け取って動く。
    /// 協力プレイでは、この内容を通信で送る。
    /// </summary>
    public struct PlayerCommand
    {
        public Vector2 Move;
        public float Yaw, Pitch;
        public bool Jump, Sprint, Crouch, Fire, Aim, Reload, Heal;
    }

    public interface ICommandSource
    {
        PlayerCommand Read();
    }
}
