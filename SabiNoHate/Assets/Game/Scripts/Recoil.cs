using UnityEngine;

namespace SabiNoHate
{
    /// <summary>
    /// 反動。狙っている向きそのものは変えず、一時的なずれとして足す。
    /// 撃つのをやめると、必ず元の照準に戻る。
    /// </summary>
    public sealed class Recoil
    {
        Vector2 pending, offset;

        /// <summary>x が左右、y が上方向のずれ(度)。</summary>
        public Vector2 Offset => offset;

        public void Kick(float up, float side) => pending += new Vector2(side, up);

        public void Tick(float dt)
        {
            Vector2 step = pending * (1f - Mathf.Exp(-35f * dt));
            pending -= step;
            offset = (offset + step) * Mathf.Exp(-8f * dt);
            if (offset.sqrMagnitude < 1e-6f) offset = Vector2.zero;
        }
    }
}
