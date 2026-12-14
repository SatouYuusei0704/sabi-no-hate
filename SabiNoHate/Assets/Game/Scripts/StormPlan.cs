using UnityEngine;

namespace SabiNoHate
{
    /// <summary>錆の嵐の時間割。円の中が安全で、2回に分けて鐘のある場所(座標の原点)へ縮む。</summary>
    public sealed class StormPlan
    {
        public const float StartRadius = 118f, MiddleRadius = 56f, FinalRadius = 27f;
        public const float FirstAt = 180f, FirstEnd = 230f, SecondAt = 360f, SecondEnd = 410f;

        readonly Vector2 middle, start;
        float hurryFrom = -1f, hurryRadius;
        Vector2 hurryCenter;

        /// <param name="middle">1回目に縮む先の中心。毎回ずらすと、行ける場所が変わる</param>
        /// <param name="start">地図の真ん中。鐘の場所とは限らない</param>
        public StormPlan(Vector2 middle, Vector2 start = default) => (this.middle, this.start) = (middle, start);

        /// <summary>鐘を鳴らしたとき、すぐに最後の大きさまで縮める。</summary>
        public void Hurry(float now)
        {
            if (hurryFrom >= 0f || now >= SecondEnd) return;
            (hurryCenter, hurryRadius) = At(now);
            hurryFrom = now;
        }

        public (Vector2 center, float radius) At(float time)
        {
            if (hurryFrom >= 0f) return Between(hurryCenter, Vector2.zero, hurryRadius, FinalRadius, (time - hurryFrom) / 12f);
            return time < SecondAt ? Between(start, middle, StartRadius, MiddleRadius, Mathf.InverseLerp(FirstAt, FirstEnd, time))
                : Between(middle, Vector2.zero, MiddleRadius, FinalRadius, Mathf.InverseLerp(SecondAt, SecondEnd, time));
        }

        /// <summary>次に安全になる円。</summary>
        public (Vector2 center, float radius) Next(float time) => hurryFrom >= 0f || time >= FirstEnd ? (Vector2.zero, FinalRadius) : (middle, MiddleRadius);

        public string Describe(float time)
        {
            if (hurryFrom >= 0f || time >= SecondEnd) return "";
            if (time < FirstAt) return $"嵐が迫るまで {Clock(FirstAt - time)}";
            if (time < FirstEnd) return "嵐が迫っている";
            if (time < SecondAt) return $"最後の嵐まで {Clock(SecondAt - time)}";
            return "嵐が閉じていく ― 主が来る";
        }

        static (Vector2, float) Between(Vector2 a, Vector2 b, float from, float to, float t) => (Vector2.Lerp(a, b, t), Mathf.Lerp(from, to, t));
        static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
    }
}
