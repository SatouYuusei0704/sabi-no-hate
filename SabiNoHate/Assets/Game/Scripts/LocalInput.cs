using UnityEngine;
using UnityEngine.InputSystem;

namespace SabiNoHate
{
    /// <summary>
    /// このPCのマウスとキーボードを PlayerCommand に変える。
    /// 視点はマウスが動いた量だけ動かす。なめらかにする処理や加速は入れない(手を止めたら即座に止まる)。
    /// </summary>
    public sealed class LocalInput : MonoBehaviour, ICommandSource
    {
        const float DegreesPerCount = 0.086f;
        const string SensitivityKey = "look-sensitivity";

        PlayerCharacter player;
        float yaw, pitch;
        bool skipDelta, waitRelease;

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat(SensitivityKey, 1f);
            set => PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(Mathf.Round(value * 20f) / 20f, 0.1f, 4f));
        }

        void Awake()
        {
            player = GetComponent<PlayerCharacter>();
            yaw = transform.eulerAngles.y;
        }

        /// <summary>開始・再開の直後に、視点が飛んだり、開始のクリックで弾が出たりするのを防ぐ。</summary>
        public void Begin() => skipDelta = waitRelease = true;

        public PlayerCommand Read()
        {
            var command = new PlayerCommand { Yaw = yaw, Pitch = pitch };
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            if (mouse == null || keys == null || Cursor.lockState != CursorLockMode.Locked) return command;

            if (skipDelta) skipDelta = false;
            else
            {
                Vector2 delta = mouse.delta.ReadValue() * (DegreesPerCount * Sensitivity * player.LookScale);
                yaw = Mathf.Repeat(yaw + delta.x, 360f);
                pitch = Mathf.Clamp(pitch - delta.y, -88f, 88f);
            }

            command.Yaw = yaw;
            command.Pitch = pitch;
            command.Move = new Vector2(Axis(keys.dKey.isPressed, keys.aKey.isPressed), Axis(keys.wKey.isPressed, keys.sKey.isPressed));
            command.Jump = keys.spaceKey.wasPressedThisFrame;
            command.Sprint = keys.leftShiftKey.isPressed;
            command.Crouch = keys.leftCtrlKey.isPressed || keys.cKey.isPressed;
            if (!mouse.leftButton.isPressed) waitRelease = false;
            command.Fire = mouse.leftButton.isPressed && !waitRelease;
            command.Aim = mouse.rightButton.isPressed;
            command.Reload = keys.rKey.wasPressedThisFrame;
            command.Heal = keys.qKey.wasPressedThisFrame;
            command.Dodge = keys.eKey.wasPressedThisFrame;
            command.Interact = keys.fKey.isPressed;
            command.Swap = Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f;
            command.Number = keys.digit1Key.wasPressedThisFrame ? 1 : keys.digit2Key.wasPressedThisFrame ? 2 : keys.digit3Key.wasPressedThisFrame ? 3 : 0;
            return command;
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }
}
