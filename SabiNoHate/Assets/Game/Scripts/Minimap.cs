using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SabiNoHate
{
    /// <summary>右上の地図。上が北で固定し、自分の向きは矢印で示す。</summary>
    public sealed class Minimap : MonoBehaviour
    {
        const float Size = 270f, HalfWorld = 80f, ChestRange = 32f;
        static readonly Color Green = new(0.4f, 0.95f, 0.55f), Gold = new(1f, 0.78f, 0.25f), Red = new(1f, 0.3f, 0.22f);

        readonly List<Image> dots = new();
        readonly HashSet<Chest> found = new();
        GameFlow flow;
        RectTransform arrow, storm, next;
        int used;

        public void Build(GameFlow flow, Font font)
        {
            this.flow = flow;
            var rect = (RectTransform)transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-36f, -36f);
            rect.sizeDelta = new Vector2(Size, Size);
            gameObject.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.05f, 0.62f);
            gameObject.AddComponent<RectMask2D>();

            var circle = Circle();
            next = Ring("次の安全地帯", circle, new Color(0.95f, 0.93f, 0.88f, 0.95f));
            storm = Ring("嵐", circle, new Color(1f, 0.38f, 0.15f, 1f));

            var text = new GameObject("自分").AddComponent<Text>();
            text.font = font;
            text.text = "▲";
            text.fontSize = 24;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            arrow = text.rectTransform;
            arrow.SetParent(transform, false);
            arrow.sizeDelta = new Vector2(30f, 30f);
        }

        void LateUpdate()
        {
            if (flow == null) return;
            var run = flow.Expedition;
            var (center, radius) = run.Safe;
            PutCircle(storm, center, radius);
            var (nextCenter, nextRadius) = run.Storm.Next(run.Time);
            next.gameObject.SetActive(!run.KingStage);
            PutCircle(next, nextCenter, nextRadius);

            used = 0;
            var player = flow.Player;
            foreach (var camp in run.Camps) Dot(camp.transform.position, Green, 11f, 0f);
            foreach (var chest in run.Chests)
            {
                if (!chest.gameObject.activeSelf || chest.Opened) continue;
                if (!found.Contains(chest) && (chest.transform.position - player.transform.position).magnitude > ChestRange) continue;
                found.Add(chest);
                Dot(chest.transform.position, Gold, 6f, 0f);
            }
            if (!run.KingStage)
            {
                foreach (var chest in run.SiteChests) if (!chest.Opened && !chest.Locked) Dot(chest.transform.position, Gold, 12f, 0f);
                foreach (var guardian in run.Guardians) if (guardian != null) Dot(guardian.transform.position, Red, 14f, 45f);
                Dot(Vector3.zero, new Color(0.8f, 0.7f, 1f), 9f, 45f);
            }
            if (run.Supply != null && !run.Supply.Opened) Dot(run.Supply.transform.position, Gold, 9f + 4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)), 45f);
            if (ScrapPickup.Lost != null) Dot(ScrapPickup.Lost.transform.position, new Color(1f, 0.55f, 0.15f), 9f, 45f);
            if (run.King != null && run.King.Alive) Dot(run.King.transform.position, Red, 18f, 45f);
            for (int i = used; i < dots.Count; i++) dots[i].enabled = false;

            arrow.anchoredPosition = ToMap(player.transform.position);
            arrow.localRotation = Quaternion.Euler(0f, 0f, -player.transform.eulerAngles.y);
            arrow.SetAsLastSibling();
        }

        void Dot(Vector3 at, Color color, float size, float turn)
        {
            if (used == dots.Count)
            {
                var image = new GameObject("印").AddComponent<Image>();
                image.raycastTarget = false;
                image.rectTransform.SetParent(transform, false);
                dots.Add(image);
            }
            var dot = dots[used++];
            dot.enabled = true;
            dot.color = color;
            dot.rectTransform.sizeDelta = new Vector2(size, size);
            dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            dot.rectTransform.anchoredPosition = ToMap(at);
        }

        static Vector2 ToMap(Vector3 at) => new Vector2(at.x, at.z) * (Size * 0.5f / HalfWorld);

        static void PutCircle(RectTransform circle, Vector2 center, float radius)
        {
            circle.anchoredPosition = center * (Size * 0.5f / HalfWorld);
            circle.sizeDelta = Vector2.one * (radius * Size / HalfWorld);
        }

        RectTransform Ring(string name, Sprite sprite, Color color)
        {
            var image = new GameObject(name).AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.SetParent(transform, false);
            return image.rectTransform;
        }

        static Sprite Circle()
        {
            const int n = 256;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float edge = n * 0.5f - new Vector2(x - n * 0.5f + 0.5f, y - n * 0.5f + 0.5f).magnitude;
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(1.8f - Mathf.Abs(edge - 2.5f))));
                }
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
