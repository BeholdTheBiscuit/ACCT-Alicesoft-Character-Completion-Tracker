using System.Drawing;
using System.Text.RegularExpressions;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class InlineEmphasis
    {
        internal static readonly Regex Pattern = new Regex(
            @"(?<![\w*\\])(?<marker>\*{1,3})(?![\s*])(?<body>(?:\\[\\*]|\\(?![\\*])|[^\\*\r\n])+?)(?<!\s)\k<marker>(?![\w*])");

        internal static FontStyle GetStyle(Match match)
        {
            int length = match.Groups["marker"].Length;
            if (length == 3) return FontStyle.Bold | FontStyle.Italic;
            return length == 2 ? FontStyle.Bold : FontStyle.Italic;
        }

        internal static string GetText(Match match)
        {
            return Regex.Replace(match.Groups["body"].Value, @"\\([\\*])", "$1");
        }

        internal static string NormalizeLineEndings(string text)
        {
            return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        }

        internal static string PlainText(string text)
        {
            return Pattern.Replace(NormalizeLineEndings(text), GetText);
        }

        internal static string Toggle(string text, FontStyle style)
        {
            Match existing = Pattern.Match(text);
            if (existing.Success && existing.Length == text.Length)
            {
                style ^= GetStyle(existing);
                text = GetText(existing);
            }
            if (style == FontStyle.Regular) return text;

            string marker = style == (FontStyle.Bold | FontStyle.Italic) ? "***" : style == FontStyle.Bold ? "**" : "*";
            return marker + text.Replace(@"\", @"\\").Replace("*", @"\*") + marker;
        }
    }
}
