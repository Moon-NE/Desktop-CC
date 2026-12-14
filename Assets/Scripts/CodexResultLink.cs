using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace MintUnityFull
{
    internal sealed class CodexResultLink
    {
        internal string Label, Target;
        static readonly Regex Markdown = new Regex(@"\[(?<label>[^\]\r\n]{1,512})\]\(\s*(?:<(?<target>[^<>\r\n]+)>|(?<target>(?:[^()\r\n]|\([^()\r\n]*\))+))\s*\)");

        internal static List<CodexResultLink> Find(string text)
        {
            var result = new List<CodexResultLink>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in Markdown.Matches(text ?? ""))
            {
                var target = match.Groups["target"].Value.Trim();
                if (seen.Add(target)) result.Add(new CodexResultLink { Label = match.Groups["label"].Value, Target = target });
            }
            return result;
        }

        internal static string LocalPath(string target, string directory)
        {
            if (string.IsNullOrWhiteSpace(target)) return null;
            var value = Uri.UnescapeDataString(target).Replace('/', '\\');
            if (value.Length > 3 && value[0] == '\\' && value[2] == ':') value = value.Substring(1);
            value = Regex.Replace(value, @":\d+(?::\d+)?$", "");
            if (value.StartsWith(@"\\") || value.Contains("\"") || value.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
            string path = Path.GetFullPath(Path.Combine(directory ?? "",value));
            return File.Exists(path) || Directory.Exists(path) ? path : null;
        }
    }
}
