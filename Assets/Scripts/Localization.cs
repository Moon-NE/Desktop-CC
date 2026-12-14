using System;
namespace MintUnityFull
{
    internal static class Localization
    {
        internal static string Normalize(string code)
        {
            return string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase) ? "zh"
                : string.Equals(code, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ja";
        }
        private static int Index(string code) { return Normalize(code) == "zh" ? 1 : Normalize(code) == "en" ? 2 : 0; }
        private static readonly string[][] actions = {
            new[] { "のんびり", "ごあいさつ", "猫のポーズ", "耳をかく", "考え中", "背伸び", "あくび", "ピース" },
            new[] { "摆腿待机", "单手招呼", "猫爪撒娇", "挠挠猫耳", "歪头思考", "伸个懒腰", "掩嘴哈欠", "脸旁比V" },
            new[] { "Relaxing", "Waving", "Cat paws", "Ear scratch", "Thinking", "Stretching", "Yawning", "Peace sign" }
        };
        private static readonly string[][] reclineActions = {
            new[] { "横になってひと休み", "そっと手を振る", "おちゃめにピース", "しっぽをゆらす", "猫の手でじゃれる", "口元を隠して笑う" },
            new[] { "侧卧休息", "轻轻招手", "俏皮比V", "悠闲甩尾", "猫爪逗你", "掩嘴轻笑" },
            new[] { "Resting on her side", "Gentle wave", "Playful peace sign", "Tail swish", "Playful cat paw", "Shy giggle" }
        };
        internal static string ActionName(string code, int action, int posture = 0) { return (posture == 2 ? reclineActions : actions)[Index(code)][action]; }
    }
}

