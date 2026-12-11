using UnityEngine;

namespace SabiNoHate
{
    /// <summary>「錆喰い」の見た目の動き。次に何をするかが、姿勢と光でわかるようにする。</summary>
    public sealed class RustEaterBody : MonoBehaviour
    {
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Transform torso, head, core, shellLeft, shellRight;
        [SerializeField] Transform[] legs; // 左前、右前、左後、右後
        [SerializeField] Renderer coreRenderer;
        [SerializeField] Renderer[] eyes;
        [SerializeField] Light coreLight;

        Vector3 torsoRest, headRest, coreRest;
        Material coreMaterial, eyeMaterial;
        float stride, open;

        void Awake()
        {
            torsoRest = torso.localPosition;
            headRest = head.localPosition;
            coreRest = core.localPosition;
            coreMaterial = coreRenderer.material;
            eyeMaterial = eyes[0].material;
            foreach (var r in eyes) r.sharedMaterial = eyeMaterial;
        }

        void OnDestroy()
        {
            Destroy(coreMaterial);
            Destroy(eyeMaterial);
        }

        public void Animate(EnemyBrain brain, float speed, float dt)
        {
            float t = brain.StateTime, drop = 0f, pitch = 0f, roll = 0f, headPitch = 0f, rise = 0f, shake = 0f, eyeGlow = 2f;
            float legLift = 0f;
            switch (brain.State)
            {
                case EnemyState.Idle:
                    drop = 0.04f * Mathf.Sin(Time.time * 1.6f);
                    headPitch = 12f;
                    eyeGlow = 0.6f;
                    break;
                case EnemyState.Alert:
                    headPitch = -28f * Mathf.Sin(Mathf.Clamp01(t / EnemyBrain.AlertSeconds) * Mathf.PI);
                    shake = 0.03f;
                    eyeGlow = 6f;
                    break;
                case EnemyState.Swipe:
                    float swing = t < EnemyBrain.SwipeHitAt ? -t / EnemyBrain.SwipeHitAt : Mathf.Max(0f, 1f - (t - EnemyBrain.SwipeHitAt) * 3f);
                    roll = swing * 14f;
                    legLift = swing;
                    eyeGlow = 5f;
                    break;
                case EnemyState.ChargeWindup:
                    float w = Mathf.Clamp01(t / brain.ChargeWindupSeconds);
                    drop = -0.28f * w;
                    pitch = 9f * w;
                    headPitch = 18f * w;
                    shake = 0.035f * w;
                    eyeGlow = 2f + 12f * w;
                    break;
                case EnemyState.Charge:
                    speed = 16f;
                    pitch = 11f;
                    headPitch = 16f;
                    drop = -0.15f;
                    eyeGlow = 14f;
                    break;
                case EnemyState.SlamWindup:
                    float s = Mathf.Clamp01(t / brain.SlamWindupSeconds);
                    pitch = -20f * s;
                    drop = -0.3f * s;
                    eyeGlow = 8f;
                    break;
                case EnemyState.Slam:
                    float a = Mathf.Clamp01(t / EnemyBrain.SlamAirSeconds);
                    rise = 2.6f * 4f * a * (1f - a);
                    pitch = Mathf.Lerp(-24f, 20f, a);
                    eyeGlow = 8f;
                    break;
                case EnemyState.Recover:
                    drop = -0.35f * (1f - Mathf.Clamp01((t - 1.2f) * 2f));
                    headPitch = 20f;
                    eyeGlow = 0.8f;
                    break;
                case EnemyState.Stunned:
                    drop = -0.45f * (1f - Mathf.Clamp01((t - 2.9f) * 2f));
                    roll = 5f * Mathf.Sin(t * 3f);
                    headPitch = 30f;
                    eyeGlow = 0.3f;
                    break;
                case EnemyState.Dead:
                    float d = Mathf.Clamp01(t * 1.6f);
                    drop = -0.75f * d * d;
                    roll = 14f * d;
                    headPitch = 35f * d;
                    eyeGlow = 0f;
                    break;
            }

            float ease = 1f - Mathf.Exp(-18f * dt);
            transform.localPosition = Vector3.Lerp(transform.localPosition, new Vector3(0f, rise, 0f), brain.State == EnemyState.Slam ? 1f : ease);
            torso.localPosition = Vector3.Lerp(torso.localPosition, torsoRest + Vector3.up * drop, ease) + (shake > 0f ? Random.insideUnitSphere * shake : Vector3.zero);
            torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(pitch, 0f, roll), ease);
            head.localPosition = headRest;
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(headPitch, 0f, 0f), ease);

            stride += speed * dt * 2.1f;
            float amount = Mathf.Clamp01(speed / 4f) * 26f;
            for (int i = 0; i < legs.Length; i++)
            {
                float phase = i is 0 or 3 ? 0f : Mathf.PI; // 対角の脚を同時に出す
                float angle = Mathf.Sin(stride + phase) * amount;
                float splay = brain.State == EnemyState.Dead ? Mathf.Clamp01(brain.StateTime * 1.6f) * (i % 2 == 0 ? -55f : 55f) : 0f;
                if (i == 1 && legLift != 0f) angle = -70f * Mathf.Abs(legLift);
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(angle, 0f, splay), ease);
            }

            open = Mathf.MoveTowards(open, brain.CoreOpen ? 1f : 0f, dt * 6f);
            shellLeft.localRotation = Quaternion.Euler(0f, 0f, 75f * open);
            shellRight.localRotation = Quaternion.Euler(0f, 0f, -75f * open);
            core.localPosition = coreRest + Vector3.up * (0.4f * open);

            bool dead = brain.State == EnemyState.Dead;
            float pulse = dead ? 0f : 1f + 0.35f * Mathf.Sin(Time.time * (brain.Enraged ? 14f : 6f));
            float glow = (0.8f + 1.3f * open) * pulse;
            coreMaterial.SetColor(Emission, new Color(1f, 0.2f, 0.02f) * glow);
            eyeMaterial.SetColor(Emission, new Color(1f, 0.05f, 0.02f) * (0.15f + 0.16f * eyeGlow));
            coreLight.intensity = glow * (2f + 5f * open);
        }
    }
}
