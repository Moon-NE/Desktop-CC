using System;
namespace MintUnityFull
{
    internal static class Motion
    {
        internal const double MinSize = 112, MaxSize = 640, DefaultSize = 256;
        internal static double Clamp(double value, double low, double high) => Math.Max(low, Math.Min(high, value));
    }
}
