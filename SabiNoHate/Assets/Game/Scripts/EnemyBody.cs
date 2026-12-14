using UnityEngine;

namespace SabiNoHate
{
    /// <summary>敵の見た目の動き。次に何をするかが、姿勢と光でわかるようにする。</summary>
    public sealed class EnemyBody : MonoBehaviour
    {
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Transform torso, head, core, shellLeft, shellRight;
        [SerializeField] Transform[] legs; // 左前、右前、左後、右後
        [SerializeField] Renderer coreRenderer;
        [SerializeField] Renderer[] eyes;
        [SerializeField] Light coreLight;

        [SerializeField] Vector3 shellTurn = new(0f, 0f, 75f), corePop = new(0f, 0.4f, 0f);

        Vector3 torsoRest, headRest, coreRest;
        Material coreMaterial, eyeMaterial;
        Renderer[] looks;
        Color tint = new(1f, 0.2f, 0.02f);
        float stride, open;
        bool decoy, hiding;

        /// <summary>姿を消す。目の光だけは残るので、よく見れば見つけられる。</summary>
        public bool Hidden { get; set; }
        public Transform Core => core;

        void Awake()
        {
            torsoRest = torso.localPosition;
            headRest = head.localPosition;
            coreRest = core.localPosition;
            coreMaterial = coreRenderer.material;
            eyeMaterial = eyes[0].material;
            foreach (var r in eyes) r.sharedMaterial = eyeMaterial;
            looks = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => System.Array.IndexOf(eyes, r) < 0);
        }

        public void Dress(Element element, bool isDecoy)
        {
            decoy = isDecoy;
            var color = Elements.Color(element);
            tint = color * color; // 光ると白っぽくなるので、濃い色にしておく
            coreLight.color = color;
            coreLight.enabled = !decoy;
        }

        void SetHidden(bool hide)
        {
            if (hiding == hide) return;
            hiding = hide;
            foreach (var look in looks) look.enabled = !hide;
            coreLight.enabled = !hide && !decoy;
        }

        void OnDestroy()
        {
            Destroy(coreMaterial);
            Destroy(eyeMaterial);
        }

        public void Animate(EnemyBrain brain, float speed, float dt)
        {
            float t = brain.StateTime, drop = 0f, pitch = 0f, roll = 0f, headPitch = 0f, rise = 0f, trembling = 0f, eyeGlow = 2f;
            float legLift = 0f, turn = 0f;
            bool flying = false;
            switch (brain.State)
            {
                case EnemyState.Idle:
                    drop = 0.04f * Mathf.Sin(Time.time * 1.6f);
                    headPitch = 12f;
                    eyeGlow = 0.6f;
                    break;
                case EnemyState.Alert:
                    headPitch = -28f * Mathf.Sin(Mathf.Clamp01(t / EnemyBrain.AlertSeconds) * Mathf.PI);
                    trembling = 0.03f;
                    eyeGlow = 6f;
                    break;
                case EnemyState.Windup:
                    float w = Mathf.Clamp01(t / brain.WindupSeconds);
                    eyeGlow = 2f + 12f * w;
                    switch (brain.Move.kind)
                    {
                        case MoveKind.Swipe: roll = -16f * w; legLift = w; turn = -14f * w; break;
                        case MoveKind.BackKick: pitch = 14f * w; drop = -0.1f * w; break;
                        case MoveKind.Charge or MoveKind.Pounce: drop = -0.3f * w; pitch = 10f * w; headPitch = 18f * w; trembling = 0.035f * w; break;
                        case MoveKind.Slam: pitch = -20f * w; drop = -0.3f * w; break;
                        case MoveKind.Spit or MoveKind.Mortar: pitch = -13f * w; headPitch = -26f * w; break;
                        case MoveKind.Beam or MoveKind.Volley: headPitch = 8f * w; trembling = 0.02f * w; break;
                        case MoveKind.Nova: drop = -0.4f * w; trembling = 0.09f * w; pitch = -10f * w; break;
                        default: rise = 0.25f * w; pitch = -10f * w; break;
                    }
                    break;
                case EnemyState.Active:
                    eyeGlow = 12f;
                    float a = Mathf.Clamp01(t / brain.Move.active);
                    switch (brain.Move.kind)
                    {
                        case MoveKind.Swipe: roll = 18f; legLift = 1f; turn = 22f; pitch = 8f; break;
                        case MoveKind.BackKick: pitch = 26f; rise = 0.3f; break;
                        case MoveKind.Charge or MoveKind.Pounce: speed = 16f; pitch = 11f; headPitch = 16f; drop = -0.15f; break;
                        case MoveKind.Slam: flying = true; rise = 2.8f * 4f * a * (1f - a); pitch = Mathf.Lerp(-24f, 20f, a); break;
                        case MoveKind.Spit or MoveKind.Mortar: headPitch = 14f; trembling = 0.05f; break;
                        case MoveKind.Beam: turn = Mathf.Lerp(-40f, 40f, a); headPitch = 6f; break;
                        case MoveKind.Nova: rise = 0.5f; pitch = 15f; break;
                    }
                    break;
                case EnemyState.Recover:
                    drop = brain.CoreOpen ? -0.35f : -0.1f;
                    headPitch = 20f;
                    eyeGlow = 0.8f;
                    break;
                case EnemyState.Stunned:
                    drop = -0.45f * (1f - Mathf.Clamp01((t - brain.StunSeconds + 0.5f) * 2f));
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

            SetHidden(Hidden);
            float ease = 1f - Mathf.Exp(-18f * dt);
            transform.localPosition = Vector3.Lerp(transform.localPosition, new Vector3(0f, rise, 0f), flying ? 1f : ease);
            torso.localPosition = Vector3.Lerp(torso.localPosition, torsoRest + Vector3.up * drop, ease) + (trembling > 0f ? Random.insideUnitSphere * trembling : Vector3.zero);
            torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(pitch, turn, roll), ease);
            head.localPosition = headRest;
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(headPitch, 0f, 0f), ease);

            stride += speed * dt * 2.1f;
            float amount = Mathf.Clamp01(speed / 4f) * 26f;
            for (int i = 0; i < legs.Length; i++)
            {
                float phase = legs.Length == 4 ? (i is 0 or 3 ? 0f : Mathf.PI) : i * 2f * Mathf.PI / legs.Length; // 4本脚は、対角の脚を同時に出す
                float angle = Mathf.Sin(stride + phase) * amount;
                float splay = brain.State == EnemyState.Dead ? Mathf.Clamp01(brain.StateTime * 1.6f) * (i % 2 == 0 ? -55f : 55f) : 0f;
                if (i == 1 && legLift > 0f) angle = -70f * legLift;
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(angle, 0f, splay), ease);
            }

            open = Mathf.MoveTowards(open, brain.CoreOpen ? 1f : 0f, dt * 6f);
            shellLeft.localRotation = Quaternion.Euler(shellTurn * open);
            shellRight.localRotation = Quaternion.Euler(shellTurn * -open);
            core.localPosition = coreRest + corePop * open;

            bool dead = brain.State == EnemyState.Dead;
            float pulse = dead ? 0f : 1f + 0.35f * Mathf.Sin(Time.time * (brain.Phase > 0 ? 14f : 6f));
            float glow = decoy ? 0f : (0.8f + 1.3f * open + (brain.State == EnemyState.Windup ? 0.9f : 0f)) * pulse;
            coreMaterial.SetColor(Emission, tint * glow);
            eyeMaterial.SetColor(Emission, Color.Lerp(new Color(1f, 0.05f, 0.02f), tint, 0.35f) * (0.15f + 0.16f * eyeGlow));
            coreLight.intensity = glow * (2f + 5f * open);
        }
    }
}
