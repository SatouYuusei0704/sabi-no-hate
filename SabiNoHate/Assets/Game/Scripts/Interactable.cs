using System.Collections.Generic;
using UnityEngine;

namespace SabiNoHate
{
    /// <summary>近づいて F で使う物。</summary>
    public abstract class Interactable : MonoBehaviour
    {
        const float Reach = 2.9f;
        public static readonly List<Interactable> All = new();

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        public virtual float HoldSeconds => 0f;
        public virtual Vector3 Center => transform.position + Vector3.up * 0.5f;
        public virtual bool Usable(PlayerCharacter player) => true;
        public abstract string Prompt(PlayerCharacter player);
        public abstract void Use(PlayerCharacter player);

        /// <summary>手の届く物のうち、視線にいちばん近い物。</summary>
        public static Interactable Nearest(PlayerCharacter player)
        {
            Interactable best = null;
            float bestAngle = 55f;
            foreach (var item in All)
            {
                Vector3 to = item.Center - player.Eye;
                if (new Vector2(to.x, to.z).magnitude > Reach || !item.Usable(player)) continue;
                float angle = Vector3.Angle(player.View.transform.forward, to);
                if (angle < bestAngle) { bestAngle = angle; best = item; }
            }
            return best;
        }
    }
}
