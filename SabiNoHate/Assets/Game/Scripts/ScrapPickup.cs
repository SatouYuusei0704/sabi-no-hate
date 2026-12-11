using UnityEngine;

namespace SabiNoHate
{
    /// <summary>錆片(レベルを上げるための素材)。近づくと吸い寄せられる。</summary>
    public sealed class ScrapPickup : MonoBehaviour
    {
        static readonly Color Amber = new(1f, 0.6f, 0.18f);
        int amount;
        float reach, time;
        Vector3 from, to;

        /// <summary>倒れて落とした分。地図に印が出る。</summary>
        public static ScrapPickup Lost { get; private set; }

        public static void Burst(Vector3 at, int total)
        {
            total = Mathf.RoundToInt(total * Difficulty.Current.ScrapScale);
            int pieces = Mathf.Clamp(total / 25, 1, 9);
            for (int i = 0; i < pieces; i++)
            {
                Vector2 side = Random.insideUnitCircle * 2.2f;
                Create(at, new Vector3(at.x + side.x, 0.3f, at.z + side.y), total / pieces + (i < total % pieces ? 1 : 0), 7f, 0.13f);
            }
        }

        public static void DropLost(Vector3 at, int total)
        {
            if (Lost != null) Destroy(Lost.gameObject);
            Lost = null;
            if (total <= 0) return;
            Lost = Create(at + Vector3.up, new Vector3(at.x, 0.8f, at.z), total, 2.5f, 0.3f);
        }

        static ScrapPickup Create(Vector3 from, Vector3 to, int amount, float reach, float size)
        {
            var piece = Shapes.Spawn("錆片", Shapes.Ball, Shapes.Paint(Amber * 1.6f, true), from, Vector3.one * size).gameObject.AddComponent<ScrapPickup>();
            piece.from = from; piece.to = to; piece.amount = amount; piece.reach = reach;
            return piece;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            time += dt;
            transform.Rotate(0f, 120f * dt, 0f, Space.World);
            if (time < 0.6f)
            {
                float t = time / 0.6f;
                transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.6f);
                return;
            }
            foreach (var player in PlayerCharacter.All)
            {
                if (!player.Alive) continue;
                Vector3 gap = player.Chest - transform.position;
                if (gap.magnitude > reach) continue;
                transform.position += gap.normalized * Mathf.Min(gap.magnitude, 16f * dt);
                if (gap.magnitude > 0.7f) return;
                int gained = player.Loadout.AddScrap(amount);
                player.Notice($"錆片 +{gained}", Amber);
                Sound.Play2D(Sound.Pickup, 0.35f);
                if (Lost == this) Lost = null;
                Destroy(gameObject);
                return;
            }
        }
    }
}
