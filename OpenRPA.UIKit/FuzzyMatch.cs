using System;
using System.Text.RegularExpressions;

namespace OpenRPA.UIKit
{
    /// <summary>
    /// The attributes of one UI element that targeting compares: what the last item of an
    /// OpenRPA Windows selector holds, or what a candidate element on screen reports.
    /// </summary>
    public class ElementAttributes
    {
        public string Name { get; set; }
        public string ControlType { get; set; }
        public string ClassName { get; set; }
        public string AutomationId { get; set; }
        public override string ToString()
        {
            return string.Format("ControlType={0} Name='{1}' AutomationId='{2}' ClassName='{3}'", ControlType, Name, AutomationId, ClassName);
        }
    }

    /// <summary>
    /// Fuzzy scoring, the idea behind UiPath's fuzzy selector: instead of every attribute
    /// having to match exactly, each attribute gets a similarity between 0 and 1 and the
    /// element with the highest weighted score wins, if it is above a threshold.
    /// </summary>
    public static class FuzzyMatch
    {
        public const double WeightAutomationId = 0.35;
        public const double WeightName = 0.35;
        public const double WeightClassName = 0.20;
        public const double WeightControlType = 0.10;

        /// <summary>
        /// Score 0..1 of how well a candidate matches the target. Only attributes the target
        /// actually has are counted. A different ControlType (e.g. Text instead of Edit) scores 0:
        /// typing into the wrong kind of element is worse than finding nothing.
        /// </summary>
        public static double Score(ElementAttributes target, ElementAttributes candidate)
        {
            if (target == null || candidate == null) return 0;
            if (!string.IsNullOrEmpty(target.ControlType) && !string.IsNullOrEmpty(candidate.ControlType)
                && !string.Equals(target.ControlType, candidate.ControlType, StringComparison.OrdinalIgnoreCase))
                return 0;
            double total = 0, weights = 0;
            Add(ref total, ref weights, WeightAutomationId, target.AutomationId, candidate.AutomationId);
            Add(ref total, ref weights, WeightName, target.Name, candidate.Name);
            Add(ref total, ref weights, WeightClassName, target.ClassName, candidate.ClassName);
            if (!string.IsNullOrEmpty(target.ControlType))
            {
                total += WeightControlType;
                weights += WeightControlType;
            }
            if (weights == 0) return 0;
            return total / weights;
        }

        private static void Add(ref double total, ref double weights, double weight, string expected, string actual)
        {
            if (string.IsNullOrEmpty(expected)) return;
            weights += weight;
            total += weight * Similarity(expected, actual);
        }

        /// <summary>
        /// 1 for an exact (case-insensitive) or wildcard match, otherwise
        /// 1 - LevenshteinDistance / length of the longer string.
        /// </summary>
        public static double Similarity(string expected, string actual)
        {
            if (expected == null) expected = "";
            if (actual == null) actual = "";
            expected = expected.Trim();
            actual = actual.Trim();
            if (expected.Length == 0 && actual.Length == 0) return 1;
            if (expected.IndexOf('*') > -1 || expected.IndexOf('?') > -1)
            {
                if (WildcardMatch(expected, actual)) return 1;
                expected = expected.Replace("*", "").Replace("?", "");
            }
            if (string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase)) return 1;
            int longest = Math.Max(expected.Length, actual.Length);
            if (longest == 0) return 1;
            int distance = Levenshtein(expected.ToLowerInvariant(), actual.ToLowerInvariant());
            return Math.Max(0, 1.0 - (double)distance / longest);
        }

        public static bool WildcardMatch(string pattern, string value)
        {
            var regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(value ?? "", regex, RegexOptions.IgnoreCase | RegexOptions.Singleline);
        }

        public static int Levenshtein(string a, string b)
        {
            var previous = new int[b.Length + 1];
            var current = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) previous[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                current[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
                }
                var swap = previous; previous = current; current = swap;
            }
            return previous[b.Length];
        }
    }
}
