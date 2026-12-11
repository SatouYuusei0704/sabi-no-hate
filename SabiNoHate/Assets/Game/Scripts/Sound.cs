using System;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>効果音。今は計算で作った仮の音を使う。あとで録音した音に差し替える。</summary>
    public sealed class Sound : MonoBehaviour
    {
        const int Rate = 44100, VoiceCount = 28;
        static Sound instance;

        public static AudioClip Shot, Hit, WeakHit, Step, Reload, Click, Hurt, Roar, Growl, ChargeUp, Crash, Slam, Swing, Vent,
            Boom, Crack, Explosion, Dodge, Pickup, Drop, Legend, ChestOpen, LevelUp, Beam, Nova, PlateBreak, Bell;

        readonly AudioSource[] voices = new AudioSource[VoiceCount];
        int next;

        void Awake()
        {
            instance = this;
            if (Shot == null) CreateClips();
            for (int i = 0; i < VoiceCount; i++)
            {
                var source = new GameObject("音").AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                source.playOnAwake = false;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.maxDistance = 60f;
                voices[i] = source;
            }
        }

        void OnDestroy() { if (instance == this) instance = null; }

        public static void Play2D(AudioClip clip, float volume) => Begin(clip, Vector3.zero, volume, 0f);
        public static void Play(AudioClip clip, Vector3 position, float volume) => Begin(clip, position, volume, 0.85f);

        static void Begin(AudioClip clip, Vector3 position, float volume, float spatial)
        {
            if (instance == null) return;
            var source = instance.voices[instance.next = (instance.next + 1) % VoiceCount];
            source.transform.position = position;
            source.spatialBlend = spatial;
            source.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            source.clip = clip;
            source.volume = volume;
            source.Play();
        }

        static void CreateClips()
        {
            var random = new System.Random(7);
            float Hiss() => (float)(random.NextDouble() * 2.0 - 1.0);
            float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
            float Saw(float hz, float t) => 2f * Mathf.Repeat(hz * t, 1f) - 1f;

            Shot = Make("銃声", 0.28f, 0.45f, t => Hiss() * Mathf.Exp(-t * 26f) + Sine(150f * Mathf.Exp(-t * 14f), t) * Mathf.Exp(-t * 18f));
            Hit = Make("命中", 0.07f, 0.5f, t => (Sine(900f, t) * 0.5f + Hiss() * 0.4f) * Mathf.Exp(-t * 60f));
            WeakHit = Make("弱点命中", 0.2f, 1f, t => (Sine(1320f, t) + Sine(1980f, t) * 0.6f) * 0.5f * Mathf.Exp(-t * 20f));
            Step = Make("足音", 0.12f, 0.12f, t => (Hiss() + Sine(80f, t)) * Mathf.Exp(-t * 40f));
            Reload = Make("リロード", 0.5f, 0.6f, t => Hiss() * (Mathf.Exp(-t * 70f) + (t > 0.32f ? Mathf.Exp(-(t - 0.32f) * 60f) : 0f)));
            Click = Make("空撃ち", 0.05f, 0.9f, t => Hiss() * Mathf.Exp(-t * 120f));
            Hurt = Make("被弾", 0.3f, 0.2f, t => (Sine(95f, t) + Hiss() * 0.8f) * Mathf.Exp(-t * 11f));
            Roar = Make("咆哮", 1.2f, 0.16f, t => (Saw(62f, t) + Saw(71f, t) * 0.7f + Hiss() * 0.9f) * Mathf.Sin(Mathf.Clamp01(t / 1.2f) * Mathf.PI));
            Growl = Make("うなり", 0.7f, 0.1f, t => (Saw(48f, t) + Hiss() * 0.6f) * Mathf.Sin(Mathf.Clamp01(t / 0.7f) * Mathf.PI));
            ChargeUp = Make("突進の予兆", 0.95f, 0.25f, t => (Mathf.Sin(2f * Mathf.PI * (90f * t + 170f * t * t)) * 0.8f + Hiss() * 0.25f) * Mathf.Clamp01(t * 3f));
            Crash = Make("激突", 0.9f, 0.2f, t => (Hiss() + Sine(52f, t) * 1.2f + Sine(331f, t) * 0.25f) * Mathf.Exp(-t * 5f));
            Slam = Make("叩きつけ", 1f, 0.1f, t => (Hiss() * 0.9f + Sine(44f, t) * 1.5f) * Mathf.Exp(-t * 5.5f));
            Swing = Make("なぎ払い", 0.3f, 0.2f, t => Hiss() * Mathf.Sin(Mathf.Clamp01(t / 0.3f) * Mathf.PI));
            Vent = Make("炉心の開放", 1.4f, 0.7f, t => Hiss() * 0.6f * Mathf.Clamp01(t * 12f) * Mathf.Exp(-t * 2.2f));

            float Chime(float t, float start, float hz, float fade) => t < start ? 0f : (Sine(hz, t - start) + Sine(hz * 2f, t - start) * 0.3f) * Mathf.Exp(-(t - start) * fade);
            Boom = Make("散弾の銃声", 0.45f, 0.3f, t => Hiss() * Mathf.Exp(-t * 15f) + Sine(95f * Mathf.Exp(-t * 8f), t) * 1.3f * Mathf.Exp(-t * 11f));
            Crack = Make("狙撃の銃声", 0.5f, 0.6f, t => Hiss() * (Mathf.Exp(-t * 40f) + 0.3f * Mathf.Exp(-t * 7f)) + Sine(210f * Mathf.Exp(-t * 10f), t) * Mathf.Exp(-t * 13f));
            Explosion = Make("爆発", 1.1f, 0.14f, t => (Hiss() * 1.1f + Sine(58f * Mathf.Exp(-t * 1.5f), t)) * Mathf.Exp(-t * 4.5f));
            Dodge = Make("回避", 0.25f, 0.3f, t => Hiss() * Mathf.Sin(Mathf.Clamp01(t / 0.25f) * Mathf.PI));
            Pickup = Make("錆片", 0.2f, 1f, t => Chime(t, 0f, 1050f, 22f) + Chime(t, 0.05f, 1570f, 22f));
            Drop = Make("武器が出た", 0.5f, 1f, t => Chime(t, 0f, 523f, 9f) + Chime(t, 0.08f, 784f, 9f));
            Legend = Make("伝説の武器", 1.6f, 1f, t => Chime(t, 0f, 523f, 3f) + Chime(t, 0.1f, 659f, 3f) + Chime(t, 0.2f, 784f, 3f) + Chime(t, 0.3f, 1047f, 2.5f));
            ChestOpen = Make("箱が開く", 0.5f, 0.35f, t => (Hiss() * 0.7f + Saw(70f + 60f * t, t) * 0.5f) * Mathf.Exp(-t * 7f));
            LevelUp = Make("強化", 0.9f, 1f, t => Chime(t, 0f, 440f, 5f) + Chime(t, 0.09f, 660f, 5f) + Chime(t, 0.18f, 880f, 4f));
            Beam = Make("光線", 2.2f, 0.4f, t => (Saw(110f + 40f * t, t) * 0.5f + Sine(440f + 220f * t, t) * 0.4f + Hiss() * 0.2f) * Mathf.Clamp01(t * 3f));
            Nova = Make("大爆発の予兆", 3.2f, 0.3f, t => (Mathf.Sin(2f * Mathf.PI * (50f * t + 45f * t * t)) + Hiss() * 0.3f) * Mathf.Clamp01(t / 2.5f));
            PlateBreak = Make("装甲が壊れる", 0.6f, 0.8f, t => (Hiss() + Sine(1720f, t) * 0.4f + Sine(2310f, t) * 0.3f) * Mathf.Exp(-t * 9f));
            Bell = Make("鐘", 2.4f, 0.8f, t => (Sine(196f, t) + Sine(392f, t) * 0.5f + Sine(523f, t) * 0.35f + Sine(1046f, t) * 0.15f) * Mathf.Exp(-t * 1.8f));
        }

        /// <param name="brightness">1 に近いほど高い音を残す</param>
        static AudioClip Make(string name, float seconds, float brightness, Func<float, float> wave)
        {
            int count = (int)(seconds * Rate);
            var data = new float[count];
            float low = 0f, peak = 0.001f;
            for (int i = 0; i < count; i++)
            {
                low += (wave(i / (float)Rate) - low) * brightness;
                data[i] = low;
                peak = Mathf.Max(peak, Mathf.Abs(low));
            }
            for (int i = 0; i < count; i++)
                data[i] *= 0.85f / peak * Mathf.Clamp01((count - i) / 300f); // 終わりの「プツッ」を防ぐ
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
