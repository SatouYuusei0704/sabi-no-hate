using UnityEngine;

namespace SabiNoHate
{
    /// <summary>敵の結界を支える柱。全部壊すと結界が消え、敵が大きく崩れる。</summary>
    public sealed class Pylon : MonoBehaviour, IDamageable
    {
        [SerializeField] Renderer crystal;
        Enemy owner;
        Transform link;
        float health;

        public bool Alive => health > 0f;
        public Vector3 Center => crystal.transform.position;

        public void Setup(Enemy owner, float health, Element element)
        {
            this.owner = owner;
            this.health = health;
            crystal.sharedMaterial = Shapes.Paint(Elements.Color(element) * 2f, true);
            link = Shapes.Spawn("結界の線", Shapes.Box, Shapes.Paint(Elements.Color(element) * 1.5f, true), transform.position, Vector3.one, transform);
            Fx.Burst(transform.position, Vector3.up, FxKind.Dust, 30);
        }

        void Update()
        {
            if (owner == null || !owner.Alive) { Destroy(gameObject); return; }
            crystal.transform.Rotate(0f, 90f * Time.deltaTime, 0f);
            Vector3 from = Center, to = owner.transform.position + Vector3.up * owner.Definition.radius;
            link.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(to - from));
            link.localScale = new Vector3(0.05f, 0.05f, (to - from).magnitude);
        }

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (!Alive) return default;
            float dealt = Mathf.Min(health, info.Amount);
            health -= dealt;
            if (Alive) return new DamageResult(dealt, true, false);
            Fx.Burst(Center, Vector3.up, FxKind.Core, 60);
            Sound.Play(Sound.PlateBreak, transform.position, 1f);
            owner.PylonBroken(this);
            Destroy(gameObject);
            return new DamageResult(dealt, true, true);
        }
    }
}
