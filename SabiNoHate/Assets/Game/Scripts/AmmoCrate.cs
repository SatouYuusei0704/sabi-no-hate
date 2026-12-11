using UnityEngine;

namespace SabiNoHate
{
    /// <summary>近づくと弾を補給できる箱。1回だけ使える。</summary>
    public sealed class AmmoCrate : MonoBehaviour
    {
        [SerializeField] int rounds = 90;
        [SerializeField] Transform lid;
        [SerializeField] Renderer lamp;
        bool used;

        void Update()
        {
            if (used)
            {
                lid.localRotation = Quaternion.RotateTowards(lid.localRotation, Quaternion.Euler(-105f, 0f, 0f), 300f * Time.deltaTime);
                return;
            }
            foreach (var player in PlayerCharacter.All)
            {
                if (!player.Alive || (player.transform.position - transform.position).sqrMagnitude > 1.9f * 1.9f) continue;
                used = true;
                lamp.enabled = false;
                player.AddAmmo(rounds);
                return;
            }
        }
    }
}
