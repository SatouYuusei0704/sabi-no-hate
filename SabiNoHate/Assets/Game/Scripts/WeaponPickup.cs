using UnityEngine;

namespace SabiNoHate
{
    /// <summary>落ちている武器。光の柱の色で、離れていても希少度がわかる。</summary>
    public sealed class WeaponPickup : Interactable
    {
        Transform display;
        Vector3 from, to;
        float time;

        public WeaponItem Item { get; private set; }

        /// <param name="announce">初めて出てきた物なら true。良い物のときに音を鳴らす</param>
        public static WeaponPickup Drop(WeaponItem item, Vector3 at, bool announce, Vector3 scatter = default)
        {
            var pickup = new GameObject("落ちている " + item.Name).AddComponent<WeaponPickup>();
            pickup.Item = item;
            Vector3 landing = at + scatter;
            if (Physics.Linecast(at + Vector3.up, landing + Vector3.up, out var wall, Layers.EnvironmentMask)) landing = wall.point - scatter.normalized * 0.6f;
            pickup.from = at;
            pickup.to = new Vector3(landing.x, 0f, landing.z);
            pickup.transform.position = pickup.to;
            pickup.display = Instantiate(Catalog.Current.GunDisplay(item.Definition.kind), pickup.transform).transform;
            pickup.display.GetComponent<GunModel>().Dress(item);
            var color = Rarities.Color(item.Rarity);
            float tall = 1.5f + 2.2f * (int)item.Rarity;
            Shapes.Spawn("光の柱", Shapes.Ring, Shapes.Paint(new Color(color.r, color.g, color.b, 0.28f), false), pickup.to, new Vector3(0.09f, tall, 0.09f), pickup.transform);
            Shapes.Spawn("足元の光", Shapes.Disc, Shapes.Paint(new Color(color.r, color.g, color.b, 0.16f), false), pickup.to + Vector3.up * 0.03f, new Vector3(0.45f, 1f, 0.45f), pickup.transform);
            if (announce) Sound.Play(item.Rarity == Rarity.Legendary ? Sound.Legend : Sound.Drop, at, 0.9f);
            pickup.Place();
            return pickup;
        }

        void Update()
        {
            time += Time.deltaTime;
            Place();
        }

        void Place()
        {
            float t = Mathf.Clamp01(time / 0.45f);
            display.position = Vector3.Lerp(from, to, t) + Vector3.up * (0.75f + Mathf.Sin(t * Mathf.PI) * 1.1f + 0.06f * Mathf.Sin(time * 2f));
            display.rotation = Quaternion.Euler(0f, time * 50f, 0f);
        }

        public override Vector3 Center => to + Vector3.up * 0.7f;
        public override bool Usable(PlayerCharacter player) => time > 0.4f;
        public override string Prompt(PlayerCharacter player) => player.Loadout.Weapons[1 - player.Loadout.Active] == null ? "[F] 拾う" : "[F] 手に持っている武器と交換";

        public override void Use(PlayerCharacter player)
        {
            player.PickUp(Item, to);
            Destroy(gameObject);
        }
    }
}
