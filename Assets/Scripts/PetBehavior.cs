using System;
using System.Globalization;

namespace MintUnityFull
{
    internal sealed class ActionSchedule
    {
        internal bool Enabled { get; private set; }
        internal int Seconds { get; private set; }
        internal double NextAt { get; private set; }
        internal void Configure(bool enabled, int seconds, double now)
        {
            if (seconds < 1 || seconds > 999) throw new ArgumentOutOfRangeException("seconds");
            Enabled = enabled; Seconds = seconds; Restart(now);
        }
        internal void Restart(double now) { NextAt = Enabled ? now + Seconds : double.PositiveInfinity; }
        internal bool IsDue(double now) { return Enabled && now >= NextAt; }
        internal static bool TrySeconds(string text, out int seconds)
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out seconds) && seconds >= 1 && seconds <= 999;
        }
    }
}
