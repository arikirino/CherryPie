using System;
using System.Numerics;
using CherryPie.Config;

namespace CherryPie.Helpers
{
    internal static class EasingHelper
    {
        public static float Ease(float t, RingEasingType easing)
        {
            t = Math.Clamp(t, 0f, 1f);
            return easing switch
            {
                RingEasingType.Linear => t,
                RingEasingType.CubicOut => 1f - MathF.Pow(1f - t, 3f),
                RingEasingType.QuintOut => 1f - MathF.Pow(1f - t, 5f),
                RingEasingType.ExpoOut => t >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * t),
                RingEasingType.BackOut => BackOut(t),
                RingEasingType.ElasticOut => ElasticOut(t),
                _ => 1f - MathF.Pow(1f - t, 3f),
            };
        }

        private static float BackOut(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static float ElasticOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * MathF.PI) / 3f;
            return MathF.Pow(2f, -10f * t) * MathF.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static float Damp(float current, float target, float speed, float dt)
        {
            if (dt <= 0f) return current;
            float factor = 1f - MathF.Exp(-speed * dt);
            return current + (target - current) * factor;
        }

        public static Vector2 Damp(Vector2 current, Vector2 target, float speed, float dt)
        {
            if (dt <= 0f) return current;
            float factor = 1f - MathF.Exp(-speed * dt);
            return Vector2.Lerp(current, target, factor);
        }
    }
}
