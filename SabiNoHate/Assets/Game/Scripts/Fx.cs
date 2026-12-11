using UnityEngine;

namespace SabiNoHate
{
    public enum FxKind { Dust, Spark, Core }

    /// <summary>火花・土ぼこり・弾道。作り置きした部品を使い回し、処理を軽くする。</summary>
    public sealed class Fx : MonoBehaviour
    {
        const int TracerCount = 16;
        const float TracerSeconds = 0.06f;
        static Fx instance;

        [SerializeField] ParticleSystem dust, spark, coreSpark;
        [SerializeField] Material tracerMaterial;

        readonly LineRenderer[] tracers = new LineRenderer[TracerCount];
        readonly float[] tracerLeft = new float[TracerCount];
        int next;

        void Awake()
        {
            instance = this;
            for (int i = 0; i < TracerCount; i++)
            {
                var line = new GameObject("弾道").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = tracerMaterial;
                line.startWidth = 0.012f;
                line.endWidth = 0.035f;
                line.positionCount = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.enabled = false;
                tracers[i] = line;
            }
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void Update()
        {
            for (int i = 0; i < TracerCount; i++)
            {
                if (!tracers[i].enabled) continue;
                tracerLeft[i] -= Time.deltaTime;
                if (tracerLeft[i] <= 0f) tracers[i].enabled = false;
            }
        }

        public static void Tracer(Vector3 from, Vector3 to)
        {
            if (instance == null) return;
            int i = instance.next = (instance.next + 1) % TracerCount;
            var line = instance.tracers[i];
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.enabled = true;
            instance.tracerLeft[i] = TracerSeconds;
        }

        public static void Burst(Vector3 position, Vector3 normal, FxKind kind, int count)
        {
            if (instance == null) return;
            var system = kind switch { FxKind.Dust => instance.dust, FxKind.Spark => instance.spark, _ => instance.coreSpark };
            system.transform.SetPositionAndRotation(position + normal * 0.05f, Quaternion.LookRotation(normal));
            system.Emit(count);
        }
    }
}
