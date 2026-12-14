using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal static class CharacterChatLinks
    {
        internal sealed class Part
        {
            internal string Text;
            internal string Url;
        }

        static readonly Regex Link = new Regex(@"\[(?<label>[^\]\r\n]{1,512})\]\((?<url>https?://(?:[^\s()<>]|\([^\s()<>]*\))+)\)", RegexOptions.IgnoreCase);

        static bool IsWebUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.Host.Length > 0 && uri.UserInfo.Length == 0;

        internal static Part[] Split(string text)
        {
            var parts = new List<Part>();
            int offset = 0;
            foreach (Match match in Link.Matches(text))
            {
                string url = match.Groups["url"].Value;
                if (!IsWebUrl(url)) continue;
                AddText(parts, text.Substring(offset, match.Index - offset));
                parts.Add(new Part { Text = match.Groups["label"].Value, Url = url });
                offset = match.Index + match.Length;
            }
            AddText(parts, text.Substring(offset));
            return parts.ToArray();
        }

        static void AddText(List<Part> parts, string value)
        {
            value = value.Trim();
            if (value.Length > 0) parts.Add(new Part { Text = value });
        }

        internal static string WithCitations(JObject part)
        {
            string text = (string)part["text"] ?? (string)part["refusal"] ?? "";
            if (!(part["annotations"] is JArray annotations)) return text;
            // Work backwards so inserting a link cannot displace an earlier annotation.
            foreach (var note in annotations.OfType<JObject>().Where(a => (string)a["type"] == "url_citation")
                .OrderByDescending(a => (int?)a["end_index"] ?? int.MaxValue))
            {
                string url = (string)note["url"];
                if (!IsWebUrl(url)) continue;
                string original = (string)part["text"] ?? "";
                int start = Utf16Offset(original, (int?)note["start_index"] ?? original.Length);
                int end = Math.Max(start, Utf16Offset(original, (int?)note["end_index"] ?? original.Length));
                // Some providers already supply a Markdown citation spanning the annotated text.
                if (Link.Matches(original).Cast<Match>().Any(m => m.Index <= end && m.Index + m.Length >= start && m.Groups["url"].Value == url)) continue;
                string label = ((string)note["title"] ?? "").Replace("[","(").Replace("]",")").Replace('\n',' ').Replace('\r',' ').Trim();
                if (label.Length == 0) label = new Uri(url).Host;
                if (label.Length > 160) label = label.Substring(0,157) + "…";
                string target = url.Replace("(", "%28").Replace(")", "%29");
                text = text.Insert(end, " [" + label + "](" + target + ") ");
            }
            return text;
        }

        static int Utf16Offset(string text, int codePoints)
        {
            int pos = 0;
            for (int i = 0; i < codePoints && pos < text.Length; ++i)
                pos += char.IsSurrogatePair(text, pos) ? 2 : 1;
            return pos;
        }
    }
}
