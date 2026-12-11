using UnityEngine;
using UnityEngine.UI;

namespace SabiNoHate
{
    /// <summary>画面表示。体力・弾数・照準・命中の合図・敵の体力・案内文を出す。</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly Color Pale = new(0.93f, 0.89f, 0.8f), Gold = new(1f, 0.74f, 0.2f), Red = new(0.95f, 0.25f, 0.18f);
        static readonly Color Dark = new(0f, 0f, 0f, 0.55f);
        static readonly Vector2 Half = new(0.5f, 0.5f), Top = new(0.5f, 1f), BottomRight = new(1f, 0f);

        [SerializeField] GameFlow flow;

        readonly RectTransform[] crosshair = new RectTransform[4];
        readonly Image[] hitMarks = new Image[4];
        Font font;
        Text ammo, health, weapon, enemyName, hint, title, details, progressLabel;
        Image healthBar, enemyBar, progressBar, vignette, shade;
        GameObject enemyPanel, crosshairRoot, progressPanel;
        float hitLeft, hurtLeft;
        PlayerCharacter player;
        RustEater enemy;

        void Awake()
        {
            player = flow.Player;
            enemy = flow.Enemy;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo UI", "Noto Sans CJK JP", "Arial" }, 32);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            Build();

            player.HitEnemy += OnHitEnemy;
            player.Hurt += _ => hurtLeft = 1f;
        }

        void OnHitEnemy(DamageResult result)
        {
            hitLeft = result.Weak ? 0.25f : 0.14f;
            Sound.Play2D(result.Weak ? Sound.WeakHit : Sound.Hit, result.Weak ? 0.6f : 0.35f);
            foreach (var mark in hitMarks) mark.color = result.Killed ? Red : result.Weak ? Gold : Pale;
        }

        void Build()
        {
            vignette = Fill("被弾", Color.clear);

            crosshairRoot = Group("照準");
            for (int i = 0; i < 4; i++)
            {
                crosshair[i] = Box(crosshairRoot.transform, "線", Half, Vector2.zero, i < 2 ? new Vector2(2f, 10f) : new Vector2(10f, 2f), Pale).rectTransform;
                Outline(crosshair[i].gameObject, 1f);
                var turn = Quaternion.Euler(0f, 0f, 45f + 90f * i);
                hitMarks[i] = Box(transform, "命中", Half, turn * Vector3.up * 16f, new Vector2(3f, 15f), Pale);
                hitMarks[i].rectTransform.localRotation = turn;
                Outline(hitMarks[i].gameObject, 1f);
            }

            Box(transform, "体力の枠", Vector2.zero, new Vector2(220f, 64f), new Vector2(328f, 22f), Dark);
            healthBar = Bar(transform, Vector2.zero, new Vector2(60f, 64f), Pale);
            health = Label(transform, "体力", Vector2.zero, new Vector2(220f, 100f), new Vector2(320f, 40f), 24, TextAnchor.MiddleLeft);
            ammo = Label(transform, "弾数", BottomRight, new Vector2(-220f, 78f), new Vector2(320f, 70f), 52, TextAnchor.MiddleRight);
            weapon = Label(transform, "武器名", BottomRight, new Vector2(-220f, 128f), new Vector2(320f, 36f), 22, TextAnchor.MiddleRight);

            enemyPanel = Group("敵");
            Box(enemyPanel.transform, "枠", Top, new Vector2(0f, -84f), new Vector2(708f, 18f), Dark);
            enemyBar = Bar(enemyPanel.transform, Top, new Vector2(-350f, -84f), Red);
            enemyName = Label(enemyPanel.transform, "名前", Top, new Vector2(0f, -54f), new Vector2(900f, 36f), 24, TextAnchor.MiddleCenter);

            progressPanel = Group("進行");
            Box(progressPanel.transform, "枠", Half, new Vector2(0f, -110f), new Vector2(204f, 8f), Dark);
            progressBar = Bar(progressPanel.transform, Half, new Vector2(-100f, -110f), Pale);
            progressLabel = Label(progressPanel.transform, "説明", Half, new Vector2(0f, -86f), new Vector2(500f, 34f), 20, TextAnchor.MiddleCenter);

            hint = Label(transform, "合図", Half, new Vector2(0f, 210f), new Vector2(1000f, 50f), 30, TextAnchor.MiddleCenter);
            hint.color = Gold;
            shade = Fill("暗幕", new Color(0.04f, 0.03f, 0.02f, 0.72f));
            title = Label(transform, "見出し", Half, new Vector2(0f, 270f), new Vector2(1400f, 110f), 76, TextAnchor.MiddleCenter);
            details = Label(transform, "説明", Half, new Vector2(0f, -50f), new Vector2(1300f, 440f), 28, TextAnchor.MiddleCenter);
            details.lineSpacing = 1.3f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool playing = flow.Phase == GamePhase.Playing;

            float ratio = player.Health / PlayerCharacter.MaxHealth;
            healthBar.rectTransform.sizeDelta = new Vector2(320f * ratio, 14f);
            healthBar.color = ratio > 0.35f ? Pale : Red;
            health.text = $"体力 {Mathf.CeilToInt(player.Health)}    [Q] 回復 ×{player.Medkits}";
            ammo.text = $"{player.Ammo.Magazine} <size=28>/ {player.Ammo.Reserve}</size>";
            ammo.color = player.Ammo.Magazine <= 6 ? Red : Pale;
            weapon.text = player.Weapon.displayName;

            float gap = 5f + player.Spread * 12f;
            crosshair[0].anchoredPosition = new Vector2(0f, gap);
            crosshair[1].anchoredPosition = new Vector2(0f, -gap);
            crosshair[2].anchoredPosition = new Vector2(gap, 0f);
            crosshair[3].anchoredPosition = new Vector2(-gap, 0f);
            crosshairRoot.SetActive(playing && player.AimAmount < 0.6f);

            hitLeft -= dt;
            foreach (var mark in hitMarks) mark.enabled = hitLeft > 0f;
            hurtLeft = Mathf.MoveTowards(hurtLeft, 0f, dt * 2.2f);
            vignette.color = new Color(0.7f, 0.05f, 0.02f, 0.38f * hurtLeft);

            var brain = enemy.Brain;
            enemyPanel.SetActive(brain.State != EnemyState.Idle && enemy.Alive);
            enemyBar.rectTransform.sizeDelta = new Vector2(700f * enemy.HealthRatio, 10f);
            enemyBar.color = brain.CoreOpen ? Gold : Red;
            enemyName.text = enemy.Definition.displayName + (brain.Enraged ? " ― 激昂" : "");
            hint.text = playing && enemy.Alive && brain.State == EnemyState.Stunned ? "炉心が開いた! 背中を狙え" : "";

            progressPanel.SetActive(playing && (player.Ammo.Reloading || player.Healing));
            progressLabel.text = player.Healing ? "回復中" : "リロード中";
            progressBar.rectTransform.sizeDelta = new Vector2(200f * (player.Healing ? player.HealProgress : player.Ammo.ReloadProgress), 4f);

            ShowMessage(flow.Phase);
        }

        void ShowMessage(GamePhase phase)
        {
            bool ended = phase is GamePhase.Won or GamePhase.Lost;
            bool show = ended ? flow.PhaseTime >= 1f : phase != GamePhase.Playing;
            shade.enabled = title.enabled = details.enabled = show;
            if (!show) return;
            string sensitivity = $"マウス感度 {LocalInput.Sensitivity:0.00}(← → キーで変更)";
            switch (phase)
            {
                case GamePhase.Ready:
                    title.text = "錆の果て";
                    details.text = "背中の炉心が弱点。突進を壁にぶつけさせて、隙を作れ\n\n"
                        + "移動 WASD    走る Shift    跳ぶ Space    しゃがむ Ctrl / C\n"
                        + "撃つ 左クリック    構える 右クリック    リロード R    回復 Q\n\n"
                        + sensitivity + "\n\n画面をクリックして開始";
                    break;
                case GamePhase.Paused:
                    title.text = "一時停止";
                    details.text = sensitivity + "\n\nクリックで再開    R でやり直す    F10 で終了";
                    break;
                case GamePhase.Won:
                    title.text = "討伐完了";
                    details.text = $"{flow.FightSeconds:0.0} 秒    残り体力 {Mathf.CeilToInt(player.Health)}\n\nR でもう一度";
                    break;
                case GamePhase.Lost:
                    title.text = "力尽きた";
                    details.text = $"錆喰いの残り体力 {Mathf.CeilToInt(enemy.HealthRatio * 100f)}%\n\nR でやり直す";
                    break;
            }
        }

        GameObject Group(string name)
        {
            var group = new GameObject(name, typeof(RectTransform));
            group.transform.SetParent(transform, false);
            Stretch((RectTransform)group.transform);
            return group;
        }

        Image Fill(string name, Color color)
        {
            var image = Box(transform, name, Half, Vector2.zero, Vector2.zero, color);
            Stretch(image.rectTransform);
            return image;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Image Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            Place(image.rectTransform, parent, anchor, position, size);
            return image;
        }

        /// <summary>左端を固定し、右へ伸び縮みする棒。長さは毎フレーム決める。</summary>
        static Image Bar(Transform parent, Vector2 anchor, Vector2 left, Color color)
        {
            var image = Box(parent, "棒", anchor, left, Vector2.zero, color);
            image.rectTransform.pivot = new Vector2(0f, 0.5f);
            image.rectTransform.anchoredPosition = left;
            return image;
        }

        Text Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor align)
        {
            var text = new GameObject(name).AddComponent<Text>();
            text.raycastTarget = false;
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Pale;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Place(text.rectTransform, parent, anchor, position, size);
            Outline(text.gameObject, 1.6f);
            return text;
        }

        /// <summary>明るい背景でも読めるように、黒い縁を付ける。</summary>
        static void Outline(GameObject target, float width)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = new Color(0.05f, 0.03f, 0.02f, 0.75f);
            outline.effectDistance = new Vector2(width, -width);
        }

        static void Place(RectTransform rect, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
