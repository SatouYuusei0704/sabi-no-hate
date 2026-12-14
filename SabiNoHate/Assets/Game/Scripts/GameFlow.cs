using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SabiNoHate
{
    public enum GamePhase { Ready, Playing, Paused, Won, Lost }

    /// <summary>開始・一時停止・勝ち負け・やり直しの流れ。今はソロ専用。</summary>
    public sealed class GameFlow : MonoBehaviour
    {
        [SerializeField] PlayerCharacter player;
        [SerializeField] Expedition expedition;

        /// <summary>自動テスト用。画面のクリックを待たずに始める。</summary>
        public static bool AutoStart;

        LocalInput input;

        public GamePhase Phase { get; private set; } = GamePhase.Ready;
        public float PhaseTime { get; private set; }
        public PlayerCharacter Player => player;
        public Expedition Expedition => expedition;

        void Start()
        {
            input = player.GetComponent<LocalInput>();
            expedition.Lost += () => Enter(GamePhase.Lost);
            expedition.Won += () => Enter(GamePhase.Won);
            Enter(AutoStart ? GamePhase.Playing : GamePhase.Ready);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            Unlock();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && Phase == GamePhase.Playing && !AutoStart) Enter(GamePhase.Paused);
        }

        void Update()
        {
            PhaseTime += Time.unscaledDeltaTime;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null) return;

            switch (Phase)
            {
                case GamePhase.Ready:
                case GamePhase.Paused:
                    if (keys.leftArrowKey.wasPressedThisFrame) Options.Change(-1);
                    if (keys.rightArrowKey.wasPressedThisFrame) Options.Change(1);
                    if (keys.upArrowKey.wasPressedThisFrame) Options.Select(-1);
                    if (keys.downArrowKey.wasPressedThisFrame) Options.Select(1);
                    if (mouse.leftButton.wasPressedThisFrame) Enter(GamePhase.Playing);
                    else if (Phase == GamePhase.Paused && keys.rKey.wasPressedThisFrame) Restart();
                    else if (Phase == GamePhase.Paused && keys.f10Key.wasPressedThisFrame) Application.Quit();
                    break;
                case GamePhase.Playing:
                    // エディタでは Esc を押すとマウスの固定が外れるので、それも一時停止とみなす
                    if (keys.escapeKey.wasPressedThisFrame || (!AutoStart && PhaseTime > 0.5f && Cursor.lockState != CursorLockMode.Locked))
                        Enter(GamePhase.Paused);
                    break;
                default:
                    if (PhaseTime > 1f && keys.rKey.wasPressedThisFrame) Restart();
                    break;
            }
        }

        void Enter(GamePhase phase)
        {
            if (Phase is GamePhase.Won or GamePhase.Lost) return;
            Phase = phase;
            PhaseTime = 0f;
            Options.BeforeStart = phase == GamePhase.Ready;
            Time.timeScale = phase is GamePhase.Ready or GamePhase.Paused ? 0f : 1f;
            if (phase == GamePhase.Playing)
            {
                if (AutoStart) return;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                if (input != null) input.Begin();
            }
            else if (phase is GamePhase.Ready or GamePhase.Paused) Unlock();
        }

        static void Unlock()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        static void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
