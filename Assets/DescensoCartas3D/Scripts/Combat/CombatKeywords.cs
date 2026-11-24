using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DescensoCartas3D.Combat
{
    /// <summary>Board words a new player may not know. Each one has a drawing in the keyword tooltip.</summary>
    public enum CombatKeyword
    {
        None,
        /// <summary>"adyacentes", "ortogonal": the cells next to a card, up, down and to the sides, in its own section.</summary>
        Adjacent,
        /// <summary>"detrás": the cell behind a card, the one farther from the boss.</summary>
        Behind,
        /// <summary>"frente": the side of the section that faces the boss.</summary>
        Front
    }

    /// <summary>One keyword found in a text: which one and where (characters of the plain text).</summary>
    public readonly struct CombatKeywordMatch
    {
        public CombatKeywordMatch(CombatKeyword keyword, int start, int length)
        {
            Keyword = keyword;
            Start = start;
            Length = length;
        }

        public CombatKeyword Keyword { get; }
        public int Start { get; }
        public int Length { get; }
        public int End => Start + Length;
    }

    /// <summary>
    /// Finds the keywords of a description and colours them as rich text. Pure logic, no scene access:
    /// <see cref="CombatKeywordText"/> (uGUI) and <see cref="CombatKeywordTextPro"/> (TextMeshPro) make them
    /// blink and show their drawing on hover.
    /// </summary>
    public static class CombatKeywords
    {
        private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private static readonly (CombatKeyword keyword, Regex pattern)[] Patterns =
        {
            (CombatKeyword.Adjacent, new Regex(@"\b(?:ortogonalmente\s+)?adyacentes?\b|\bortogonal(?:es|mente)?\b", Options)),
            (CombatKeyword.Behind, new Regex(@"\bdetr[aá]s\b", Options)),
            (CombatKeyword.Front, new Regex(@"\bfrente\b", Options)),
        };

        /// <summary>Every keyword of <paramref name="text"/>, in reading order, without overlaps.</summary>
        public static void Find(string text, List<CombatKeywordMatch> results)
        {
            results.Clear();
            if (string.IsNullOrEmpty(text)) return;
            foreach ((CombatKeyword keyword, Regex pattern) in Patterns)
                foreach (Match match in pattern.Matches(text))
                    results.Add(new CombatKeywordMatch(keyword, match.Index, match.Length));
            results.Sort((a, b) => a.Start.CompareTo(b.Start));
            for (int i = results.Count - 1; i > 0; i--)
                if (results[i].Start < results[i - 1].End) results.RemoveAt(i);
        }

        /// <summary>
        /// The text with every match wrapped in a colour tag. With <paramref name="links"/> each match is also a
        /// TextMeshPro link whose id is the keyword's number, so TMP can tell which one is under the pointer.
        /// </summary>
        public static string Highlight(string text, IReadOnlyList<CombatKeywordMatch> matches, Color color, bool links = false)
        {
            if (string.IsNullOrEmpty(text) || matches == null || matches.Count == 0) return text ?? string.Empty;
            string hex = ColorUtility.ToHtmlStringRGBA(color);
            var builder = new StringBuilder(text.Length + matches.Count * (links ? 42 : 26));
            int cursor = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                CombatKeywordMatch match = matches[i];
                if (match.Start < cursor || match.End > text.Length) continue;
                builder.Append(text, cursor, match.Start - cursor);
                if (links) builder.Append("<link=\"").Append((int)match.Keyword).Append("\">");
                builder.Append("<color=#").Append(hex).Append('>');
                builder.Append(text, match.Start, match.Length);
                builder.Append("</color>");
                if (links) builder.Append("</link>");
                cursor = match.End;
            }
            builder.Append(text, cursor, text.Length - cursor);
            return builder.ToString();
        }

        /// <summary>The keyword a TextMeshPro link id written by <see cref="Highlight(string, IReadOnlyList{CombatKeywordMatch}, Color, bool)"/> names.</summary>
        public static CombatKeyword FromLinkId(string id)
        {
            return int.TryParse(id, out int value) && value > (int)CombatKeyword.None && value <= (int)CombatKeyword.Front
                ? (CombatKeyword)value
                : CombatKeyword.None;
        }

        /// <summary>Shortcut for a text shown where it cannot be hovered: keywords coloured, no blinking.</summary>
        public static string Highlight(string text, Color color)
        {
            var matches = new List<CombatKeywordMatch>(2);
            Find(text, matches);
            return Highlight(text, matches, color);
        }
    }
}
