using UnityEngine;

namespace SabiNoHate
{
    /// <summary>決まった時間で消える物。</summary>
    public sealed class Fading : MonoBehaviour
    {
        public float Seconds = 1f;
        void Update() { if ((Seconds -= Time.deltaTime) <= 0f) Destroy(gameObject); }
    }
}
