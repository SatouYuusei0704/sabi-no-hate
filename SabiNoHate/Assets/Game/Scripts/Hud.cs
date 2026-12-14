using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SabiNoHate
{
    /// <summary>画面表示。体力・武器・照準・敵の体力・戦利品の比較・強化の選択・案内文を出す。</summary>
    public sealed class Hud : MonoBehaviour
    {
        sealed class Floating { public Text Text; public Vector3 At; public float Left; }

        const int NoticeLines = 5;
        static readonly Color Pale = new(0.93f, 0.89f, 0.8f), Gold = new(1f, 0.74f, 0.2f), Red = new(0.95f, 0.25f, 0.18f);
        static readonly Color Dark = new(0f, 0f, 0f, 0.55f);
        static readonly Vector2 Half = new(0.5f, 0.5f), Top = new(0.5f, 1f), Bottom = new(0.5f, 0f), BottomRight = new(1f, 0f);

        [SerializeField] GameFlow flow;

        readonly RectTransform[] crosshair = new RectTransform[4];
        readonly Image[] hitMarks = new Image[4], dodgePips = new Image[4];
        readonly Floating[] numbers = new Floating[24];
        readonly Text[] cardTitles = new Text[3], cardTexts = new Text[3];
        readonly List<(string text, Color color, float until)> notices = new();
        Font font;
        Text ammo, health, weapon, affixes, other, growth, powers, status, notice, storm, enemyName, enemyStatus, hint, prompt, pickupText, banner, bannerDetails, title, details, progressLabel;
        Image healthBar, enemyBar, poiseBar, buildupBar, progressBar, vignette, shade, pickupEdge;
        GameObject enemyPanel, crosshairRoot, progressPanel, pickupPanel, offerPanel;
        float hitLeft, hurtLeft, hintLeft, bannerLeft;
        int nextNumber;
        PlayerCharacter player;
        Expedition run;

        void Awake()
        {
            player = flow.Player;
            run = flow.Expedition;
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
            player.Noticed += (text, color) =>
            {
                notices.Insert(0, (text, color, Time.unscaledTime + 4f));
                if (notices.Count > NoticeLines) notices.RemoveAt(NoticeLines);
            };
            run.Announced += (text, more) => { banner.text = text; bannerDetails.text = more; bannerLeft = 4.5f; };
            Enemy.Hinted += OnHint;
        }

        void OnDestroy() => Enemy.Hinted -= OnHint;

        void OnHint(string text) { hint.text = text; hintLeft = 3f; }

        void OnHitEnemy(DamageResult result, Vector3 at)
        {
            hitLeft = result.Weak ? 0.25f : 0.14f;
            Sound.Play2D(result.Weak ? Sound.WeakHit : Sound.Hit, result.Weak ? 0.5f : 0.35f);
            foreach (var mark in hitMarks) mark.color = result.Killed ? Red : result.Weak ? Gold : Pale;

            var number = numbers[nextNumber = (nextNumber + 1) % numbers.Length];
            number.At = at + Random.insideUnitSphere * 0.25f;
            number.Left = 0.7f;
            number.Text.text = Mathf.Max(1, Mathf.RoundToInt(result.Dealt)).ToString();
            number.Text.color = result.Weak ? Gold : Pale;
            number.Text.fontSize = result.Weak ? 34 : 24;
        }

        void Build()
        {
            vignette = Fill("被弾", Color.clear);

            for (int i = 0; i < numbers.Length; i++)
                numbers[i] = new Floating { Text = Label(transform, "ダメージ", Vector2.zero, Vector2.zero, new Vector2(160f, 40f), 24, TextAnchor.MiddleCenter) };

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

            // 左下: 体力・回避・レベル
            Box(transform, "体力の枠", Vector2.zero, new Vector2(240f, 64f), new Vector2(368f, 22f), Dark);
            healthBar = Bar(transform, Vector2.zero, new Vector2(60f, 64f), Pale);
            health = Label(transform, "体力", Vector2.zero, new Vector2(240f, 100f), new Vector2(360f, 40f), 24, TextAnchor.MiddleLeft);
            growth = Label(transform, "成長", Vector2.zero, new Vector2(240f, 134f), new Vector2(360f, 36f), 22, TextAnchor.MiddleLeft);
            for (int i = 0; i < dodgePips.Length; i++) dodgePips[i] = Box(transform, "回避", Vector2.zero, new Vector2(76f + i * 38f, 40f), new Vector2(32f, 7f), Pale);
            status = Label(transform, "状態", Vector2.zero, new Vector2(240f, 170f), new Vector2(360f, 36f), 24, TextAnchor.MiddleLeft);
            notice = Label(transform, "知らせ", new Vector2(0f, 0.5f), new Vector2(300f, -120f), new Vector2(480f, 200f), 22, TextAnchor.LowerLeft);
            powers = Label(transform, "強化", new Vector2(0f, 1f), new Vector2(300f, -190f), new Vector2(480f, 300f), 22, TextAnchor.UpperLeft);

            // 右下: 武器
            ammo = Label(transform, "弾数", BottomRight, new Vector2(-220f, 78f), new Vector2(320f, 70f), 52, TextAnchor.MiddleRight);
            weapon = Label(transform, "武器名", BottomRight, new Vector2(-320f, 130f), new Vector2(520f, 36f), 25, TextAnchor.MiddleRight);
            affixes = Label(transform, "特殊効果", BottomRight, new Vector2(-320f, 200f), new Vector2(520f, 100f), 20, TextAnchor.LowerRight);
            other = Label(transform, "控えの武器", BottomRight, new Vector2(-320f, 36f), new Vector2(520f, 30f), 21, TextAnchor.MiddleRight);

            // 上: 敵
            enemyPanel = Group("敵");
            Box(enemyPanel.transform, "枠", Top, new Vector2(0f, -84f), new Vector2(708f, 18f), Dark);
            enemyBar = Bar(enemyPanel.transform, Top, new Vector2(-350f, -84f), Red);
            Box(enemyPanel.transform, "体勢の枠", Top, new Vector2(0f, -101f), new Vector2(708f, 8f), Dark);
            poiseBar = Bar(enemyPanel.transform, Top, new Vector2(-350f, -101f), Pale);
            buildupBar = Bar(enemyPanel.transform, Top, new Vector2(-350f, -110f), Pale);
            enemyName = Label(enemyPanel.transform, "名前", Top, new Vector2(0f, -54f), new Vector2(900f, 36f), 24, TextAnchor.MiddleCenter);
            enemyStatus = Label(enemyPanel.transform, "状態", Top, new Vector2(0f, -132f), new Vector2(900f, 30f), 20, TextAnchor.MiddleCenter);

            // 右上: 地図
            new GameObject("地図", typeof(RectTransform)).transform.SetParent(transform, false);
            transform.Find("地図").gameObject.AddComponent<Minimap>().Build(flow, font);
            storm = Label(transform, "嵐", Vector2.one, new Vector2(-236f, -350f), new Vector2(400f, 80f), 22, TextAnchor.UpperRight);

            progressPanel = Group("進行");
            Box(progressPanel.transform, "枠", Half, new Vector2(0f, -110f), new Vector2(204f, 8f), Dark);
            progressBar = Bar(progressPanel.transform, Half, new Vector2(-100f, -110f), Pale);
            progressLabel = Label(progressPanel.transform, "説明", Half, new Vector2(0f, -86f), new Vector2(500f, 34f), 20, TextAnchor.MiddleCenter);

            prompt = Label(transform, "操作", Half, new Vector2(0f, -150f), new Vector2(1200f, 40f), 25, TextAnchor.MiddleCenter);
            pickupPanel = Group("戦利品");
            Box(pickupPanel.transform, "背景", Half, new Vector2(430f, -20f), new Vector2(430f, 250f), new Color(0.05f, 0.04f, 0.03f, 0.82f));
            pickupEdge = Box(pickupPanel.transform, "縁", Half, new Vector2(217f, -20f), new Vector2(6f, 250f), Pale);
            pickupText = Label(pickupPanel.transform, "内容", Half, new Vector2(440f, -20f), new Vector2(390f, 226f), 21, TextAnchor.UpperLeft);

            offerPanel = Group("強化の選択");
            Label(offerPanel.transform, "見出し", Bottom, new Vector2(0f, 338f), new Vector2(900f, 40f), 25, TextAnchor.MiddleCenter).text = "強化を1つ選ぶ";
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 350f;
                Box(offerPanel.transform, "札", Bottom, new Vector2(x, 252f), new Vector2(334f, 126f), new Color(0.07f, 0.055f, 0.04f, 0.85f));
                Box(offerPanel.transform, "札の縁", Bottom, new Vector2(x, 313f), new Vector2(334f, 4f), Gold);
                cardTitles[i] = Label(offerPanel.transform, "名前", Bottom, new Vector2(x, 288f), new Vector2(310f, 36f), 25, TextAnchor.MiddleCenter);
                cardTitles[i].color = Gold;
                cardTexts[i] = Label(offerPanel.transform, "効果", Bottom, new Vector2(x, 234f), new Vector2(310f, 70f), 19, TextAnchor.MiddleCenter);
                cardTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            hint = Label(transform, "合図", Half, new Vector2(0f, 190f), new Vector2(1200f, 50f), 31, TextAnchor.MiddleCenter);
            hint.color = Gold;
            banner = Label(transform, "出来事", Half, new Vector2(0f, 310f), new Vector2(1400f, 70f), 46, TextAnchor.MiddleCenter);
            bannerDetails = Label(transform, "出来事の説明", Half, new Vector2(0f, 260f), new Vector2(1400f, 40f), 25, TextAnchor.MiddleCenter);
            shade = Fill("暗幕", new Color(0.04f, 0.03f, 0.02f, 0.78f));
            title = Label(transform, "見出し", Half, new Vector2(0f, 440f), new Vector2(1400f, 110f), 76, TextAnchor.MiddleCenter);
            details = Label(transform, "説明", Half, new Vector2(0f, -70f), new Vector2(1500f, 860f), 26, TextAnchor.MiddleCenter);
            details.lineSpacing = 1.25f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool playing = flow.Phase == GamePhase.Playing;
            ShowPlayer(dt, playing);
            ShowWeapons();
            ShowEnemy();
            ShowLoot(playing);
            ShowNews(dt, playing);
            ShowMessage(flow.Phase);
        }

        void ShowPlayer(float dt, bool playing)
        {
            var kit = player.Loadout;
            float ratio = player.Health / player.MaxHealth;
            healthBar.rectTransform.sizeDelta = new Vector2(360f * ratio, 14f);
            healthBar.color = ratio > 0.35f ? Pale : Red;
            health.text = $"体力 {Mathf.CeilToInt(player.Health)} / {Mathf.CeilToInt(player.MaxHealth)}    [Q] 回復 ×{kit.Medkits}";
            growth.text = $"レベル {kit.Level}    錆片 {kit.Scrap}" + (kit.CanLevelUp ? "  <color=#FFBD33>補給所でレベルを上げられる</color>" : "");
            for (int i = 0; i < dodgePips.Length; i++)
            {
                dodgePips[i].enabled = i < player.MaxDodges;
                dodgePips[i].color = i < player.Dodges ? Pale : Dark;
            }
            status.text = (player.Burning ? "<color=#FF6A22>燃焼</color>  " : "") + (player.Chilled ? "<color=#59C4FF>凍え(移動が遅い)</color>  " : "") + (player.Shocked ? "<color=#F2DC40>感電(回避できない)</color>" : "");
            var text = new StringBuilder();
            foreach (var p in kit.Powers) text.Append("◆ ").Append(p.Name).Append('\n');
            powers.text = text.ToString();

            float gap = 5f + player.Spread * 12f;
            crosshair[0].anchoredPosition = new Vector2(0f, gap);
            crosshair[1].anchoredPosition = new Vector2(0f, -gap);
            crosshair[2].anchoredPosition = new Vector2(gap, 0f);
            crosshair[3].anchoredPosition = new Vector2(-gap, 0f);
            crosshairRoot.SetActive(playing && player.AimAmount < 0.6f);

            hitLeft -= dt;
            foreach (var mark in hitMarks) mark.enabled = hitLeft > 0f;
            hurtLeft = Mathf.MoveTowards(hurtLeft, 0f, dt * 2.2f);
            bool storming = run.Outside(player.transform.position);
            vignette.color = new Color(0.7f, 0.05f, 0.02f, Mathf.Max(0.38f * hurtLeft, storming ? 0.14f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f) : 0f));

            foreach (var number in numbers)
            {
                number.Left -= dt;
                Vector3 view = player.View.WorldToViewportPoint(number.At + Vector3.up * (0.7f - number.Left) * 1.2f);
                number.Text.enabled = number.Left > 0f && view.z > 0f;
                if (!number.Text.enabled) continue;
                number.Text.rectTransform.anchorMin = number.Text.rectTransform.anchorMax = view;
                var color = number.Text.color;
                color.a = Mathf.Clamp01(number.Left * 3f);
                number.Text.color = color;
            }
        }

        static string Tint(Color color, string text) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        static string List(Modifier[] modifiers)
        {
            var text = new StringBuilder();
            foreach (var m in modifiers) text.Append(text.Length > 0 ? "\n" : "").Append(m.Text);
            return text.ToString();
        }

        void ShowWeapons()
        {
            var kit = player.Loadout;
            ammo.text = $"{player.Ammo.Magazine} <size=28>/ {player.Ammo.Reserve}</size>";
            ammo.color = player.Ammo.Magazine <= player.Ammo.MagazineSize / 5 ? Red : Pale;
            weapon.text = Tint(Rarities.Color(player.Held.Rarity), player.Held.Name);
            affixes.text = List(player.Held.Affixes);
            var second = kit.Weapons[1 - kit.Active];
            other.text = second == null ? "" : $"[{2 - kit.Active}] " + Tint(Rarities.Color(second.Rarity), second.Name) + $"  {second.Ammo.Magazine} / {second.Ammo.Reserve}";
        }

        Enemy Opponent()
        {
            if (run.King != null) return run.King.Alive ? run.King : null;
            Enemy best = null;
            float nearest = 70f;
            foreach (var e in Enemy.All)
            {
                if (e.IsDecoy || !e.Alive || e.Brain.State == EnemyState.Idle) continue;
                float distance = (e.transform.position - player.transform.position).magnitude;
                if (distance < nearest) { nearest = distance; best = e; }
            }
            return best;
        }

        void ShowEnemy()
        {
            var enemy = Opponent();
            enemyPanel.SetActive(enemy != null);
            if (enemy == null) return;
            enemyBar.rectTransform.sizeDelta = new Vector2(700f * enemy.HealthRatio, 10f);
            enemyBar.color = enemy.Shielded ? new Color(0.5f, 0.5f, 0.5f) : enemy.Brain.CoreOpen ? Gold : Red;
            poiseBar.rectTransform.sizeDelta = new Vector2(700f * enemy.PoiseRatio, 4f);
            buildupBar.rectTransform.sizeDelta = new Vector2(700f * enemy.BuildupRatio, 4f);
            buildupBar.color = Elements.Color(enemy.BuildupElement);
            enemyName.text = Tint(Elements.Color(enemy.Element), Elements.Name(enemy.Element) + "の") + enemy.Definition.displayName + (enemy.Brain.Phase > 0 ? " ― 激昂" : "")
                + "    弱点 " + Tint(Elements.Color(enemy.Weakness), Elements.Name(enemy.Weakness));
            enemyStatus.text = enemy.Shielded ? $"結界 ― 残りの柱 {enemy.Pylons.Count}" : enemy.Brain.State == EnemyState.Stunned ? Tint(Gold, "炉心が開いた! 撃て")
                : (enemy.Burning ? Tint(Elements.Color(Element.Fire), "燃焼  ") : "") + (enemy.Frozen ? Tint(Elements.Color(Element.Frost), "凍結") : "");
        }

        void ShowLoot(bool playing)
        {
            var focus = playing ? player.Focus : null;
            prompt.text = focus != null ? focus.Prompt(player) : "";
            var pickup = focus as WeaponPickup;
            pickupPanel.SetActive(pickup != null);
            if (pickup != null)
            {
                var item = pickup.Item;
                float now = player.Held.DamagePerSecond, change = (item.DamagePerSecond / now - 1f) * 100f;
                pickupEdge.color = Rarities.Color(item.Rarity);
                pickupText.text = $"<size=27>{Tint(Rarities.Color(item.Rarity), item.Name)}</size>\n{Rarities.Name(item.Rarity)}    属性 {Tint(Elements.Color(item.Element), Elements.Name(item.Element))}\n"
                    + $"毎秒の威力 {item.DamagePerSecond:0}  {Tint(change >= 0f ? new Color(0.45f, 0.95f, 0.5f) : Red, $"({change:+0;-0}%)")}\n弾倉 {item.Definition.magazine}\n\n"
                    + Tint(new Color(0.75f, 0.85f, 1f), List(item.Affixes));
            }

            var offer = player.Loadout.Offer;
            offerPanel.SetActive(playing && offer != null);
            if (offer != null)
                for (int i = 0; i < 3; i++) { cardTitles[i].text = $"[{i + 1}] {offer[i].Name}"; cardTexts[i].text = offer[i].Text; }

            float opening = player.InteractProgress;
            progressPanel.SetActive(playing && (player.Ammo.Reloading || player.Healing || opening > 0f));
            progressLabel.text = opening > 0f ? "" : player.Healing ? "回復中" : "リロード中";
            progressBar.rectTransform.sizeDelta = new Vector2(200f * (opening > 0f ? opening : player.Healing ? player.HealProgress : player.Ammo.ReloadProgress), 4f);
        }

        void ShowNews(float dt, bool playing)
        {
            if (playing) { hintLeft -= dt; bannerLeft -= dt; }
            hint.enabled = playing && hintLeft > 0f;
            banner.enabled = bannerDetails.enabled = playing && (bannerLeft > 0f || run.RespawnLeft > 0f);
            if (run.RespawnLeft > 0f) { banner.text = "力尽きた"; bannerDetails.text = $"{Mathf.CeilToInt(run.RespawnLeft)} 秒後に補給所から再開する"; bannerLeft = 0f; }

            notices.RemoveAll(n => n.until < Time.unscaledTime);
            var text = new StringBuilder();
            for (int i = notices.Count - 1; i >= 0; i--) text.Append(Tint(notices[i].color, notices[i].text)).Append('\n');
            notice.text = text.ToString();

            string clock = run.Storm.Describe(run.Time);
            storm.text = run.KingStage ? "" : clock + $"\n守護者 残り {run.Guardians.Count}    今夜の主の弱点 " + Tint(Elements.Color(Elements.WeaknessOf(run.KingElement)), Elements.Name(Elements.WeaknessOf(run.KingElement)));
        }

        void ShowMessage(GamePhase phase)
        {
            bool ended = phase is GamePhase.Won or GamePhase.Lost;
            bool show = ended ? flow.PhaseTime >= 1.5f : phase != GamePhase.Playing;
            shade.enabled = title.enabled = details.enabled = show;
            if (!show) return;
            string controls = "移動 WASD    走る Shift    跳ぶ Space    しゃがむ Ctrl / C    <color=#FFBD33>回避 E</color>\n"
                + "撃つ 左クリック    構える 右クリック    リロード R    回復 Q    拾う・使う F    武器の切り替え 1 / 2 / ホイール\n\n";
            switch (phase)
            {
                case GamePhase.Ready:
                    title.text = "錆の果て";
                    details.text = "守護者を狩って武器と力を集め、嵐が閉じた後に現れる「主」を倒せ\n"
                        + $"<color=#B8AFA0>{Maps.Name} ― {Maps.About}</color>\n"
                        + $"今夜の主の弱点は {Tint(Elements.Color(Elements.WeaknessOf(run.KingElement)), Elements.Name(Elements.WeaknessOf(run.KingElement)))}\n\n"
                        + "地図の印    赤 守護者    黄 戦利品    緑 補給所    紫 主を呼ぶ鐘\n"
                        + "敵は炉心が弱点。攻撃の直前に炉心を撃つか、突進を壁にぶつけると大きく崩れる\n\n"
                        + controls + OptionRows() + "\n画面をクリックして開始";
                    break;
                case GamePhase.Paused:
                    title.text = "一時停止";
                    details.text = controls + OptionRows() + "\nクリックで再開    R でやり直す    F10 で終了";
                    break;
                case GamePhase.Won:
                    title.text = "主を討伐した";
                    details.text = Result() + "\n\nR でもう一度";
                    break;
                case GamePhase.Lost:
                    title.text = "力尽きた";
                    details.text = $"主の残り体力 {Mathf.CeilToInt((run.King != null ? run.King.HealthRatio : 1f) * 100f)}%\n" + Result() + "\n\nR でもう一度";
                    break;
            }
        }

        static string OptionRows()
        {
            var text = new StringBuilder("<color=#B8AFA0>設定    ↑ ↓ で選び、← → で変更</color>\n");
            for (int i = Options.First; i < Options.Rows.Length; i++)
            {
                string row = $"{Options.Rows[i].name}    ◀  {Options.Rows[i].value()}  ▶";
                text.Append(i == Options.Selected ? Tint(Gold, row) : row).Append('\n');
            }
            return text.ToString();
        }

        string Result()
        {
            var kit = player.Loadout;
            var text = new StringBuilder($"{(int)run.Time / 60}分{(int)run.Time % 60:00}秒    守護者 {run.Slain} 体    レベル {kit.Level}    倒れた回数 {run.Falls}\n{Maps.Name}    難易度 {Difficulty.Current.Name}\n\n");
            foreach (var w in kit.Weapons) if (w != null) text.Append(Tint(Rarities.Color(w.Rarity), w.Name)).Append("    ");
            text.Append('\n');
            foreach (var p in kit.Powers) text.Append("◆").Append(p.Name).Append("  ");
            return text.ToString();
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
