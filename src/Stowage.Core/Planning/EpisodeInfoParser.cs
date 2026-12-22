using System.Globalization;
using System.Text.RegularExpressions;

namespace Stowage.Core.Planning {
    public static class EpisodeInfoParser {
        public const string Pattern =
            @"(?i)(?<title>.*?)[ ._\-]*(?<![\p{L}\p{N}])(?:S(?<season>[0-9]{1,3})(?:[ ._\-]*E[0-9]{1,4})*"
            + @"|(?:Season|Сезон)[ ._\-]+(?<season>[0-9]{1,3})|(?<season>[0-9]{1,2})x[0-9]{2,3})(?![\p{L}\p{N}])";

        const string YearPattern = "(?:19|20)[0-9]{2}";

        const string YearRangePattern =
            @"[\[(]" + YearPattern + @"\s*[-–—]\s*(?:" + YearPattern + @"|[0-9]{2})?\s*[\])]"
            + @"|(?<![\p{L}\p{N}])" + YearPattern + @"\s*[-–—]\s*" + YearPattern + @"(?![\p{L}\p{N}])";

        static readonly Regex Matcher = new(Pattern, RegexOptions.CultureInvariant);

        static readonly Regex SeasonRangeEndMatcher = new(
            @"^[ ._]*[-–—][ ._]*S[0-9]{1,3}(?![\p{L}\p{N}])",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        static readonly Regex YearRangeMatcher = new(
            @"[ ._\-]*(?:" + YearRangePattern + @")[ ._\-]*",
            RegexOptions.CultureInvariant);

        static readonly Regex YearPrefixMatcher = new(
            @"^\s*[\[(]" + YearPattern + @"[\])][ ._\-]*",
            RegexOptions.CultureInvariant);

        public static EpisodeInfo? Parse(string text) {
            Match match = Matcher.Match(text);
            if(!match.Success) {
                return null;
            }

            bool isSeasonRange = SeasonRangeEndMatcher.IsMatch(text[(match.Index + match.Length)..]);
            int? season = isSeasonRange ? null : int.Parse(match.Groups["season"].Value, CultureInfo.InvariantCulture);
            return new EpisodeInfo(CleanTitle(match.Groups["title"].Value), season);
        }

        public static string GetTorrentTitle(string torrentName) {
            bool hasOnlySeasonMarker = Parse(torrentName)?.Title.Length == 0;
            string title = RemoveYears(torrentName);
            return hasOnlySeasonMarker || title.Length == 0 ? torrentName : title;
        }

        static string CleanTitle(string text) {
            return RemoveYears(text).Replace('.', ' ').Replace('_', ' ').Trim(' ', '-').TrimEnd(' ', '-', '(', '[');
        }

        static string RemoveYears(string text) {
            return YearPrefixMatcher.Replace(YearRangeMatcher.Replace(text, " "), "").Trim();
        }
    }
}
