using System;

namespace Taksi.Core
{
    /// <summary>UnityEngine'e bağımlı olmayan küçük 2B vektör (x = doğu, y = kuzey/Unity z).</summary>
    [Serializable]
    public struct V2 : IEquatable<V2>
    {
        public float x;
        public float y;

        public V2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public static V2 operator +(V2 a, V2 b) => new V2(a.x + b.x, a.y + b.y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.x - b.x, a.y - b.y);
        public static V2 operator *(V2 a, float s) => new V2(a.x * s, a.y * s);
        public static V2 operator *(float s, V2 a) => new V2(a.x * s, a.y * s);
        public static V2 operator /(V2 a, float s) => new V2(a.x / s, a.y / s);
        public static V2 operator -(V2 a) => new V2(-a.x, -a.y);

        public float Length => (float)Math.Sqrt(x * x + y * y);
        public float SqrLength => x * x + y * y;
        public V2 Normalized
        {
            get
            {
                float l = Length;
                return l > 1e-6f ? new V2(x / l, y / l) : new V2(0f, 0f);
            }
        }

        /// <summary>Sağa dik (saat yönünde 90°): ileri (0,1) için (1,0).</summary>
        public V2 Right => new V2(y, -x);

        public static float Dot(V2 a, V2 b) => a.x * b.x + a.y * b.y;
        public static float Cross(V2 a, V2 b) => a.x * b.y - a.y * b.x;
        public static float Distance(V2 a, V2 b) => (a - b).Length;
        public static V2 Lerp(V2 a, V2 b, float t) => new V2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);

        public bool Equals(V2 o) => Math.Abs(x - o.x) < 1e-4f && Math.Abs(y - o.y) < 1e-4f;
        public override bool Equals(object obj) => obj is V2 o && Equals(o);
        public override int GetHashCode() => ((int)(x * 100f) * 397) ^ (int)(y * 100f);
        public override string ToString() => "(" + x.ToString("0.0") + ", " + y.ToString("0.0") + ")";
    }

    /// <summary>Tekrarlanabilir, platformdan bağımsız rastgele sayı üreteci (xorshift).</summary>
    public sealed class Rng
    {
        private uint _s;

        public Rng(int seed)
        {
            _s = (uint)seed * 2654435761u + 0x9E3779B9u;
            if (_s == 0) _s = 0xA341316Cu;
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public uint NextUInt()
        {
            uint x = _s;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _s = x;
            return x;
        }

        /// <summary>[0,1)</summary>
        public float Value() => (NextUInt() >> 8) * (1f / 16777216f);
        public float Range(float a, float b) => a + (b - a) * Value();
        /// <summary>[a, b) tam sayı</summary>
        public int Range(int a, int b) => b <= a ? a : a + (int)(NextUInt() % (uint)(b - a));
        public bool Chance(float p) => Value() < p;
        public T Pick<T>(T[] arr) => arr[Range(0, arr.Length)];
    }

    public static class MathF2
    {
        public static float Clamp(float v, float a, float b) => v < a ? a : (v > b ? b : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float InverseLerp(float a, float b, float v) => Math.Abs(b - a) < 1e-6f ? 0f : Clamp01((v - a) / (b - a));
    }
}
