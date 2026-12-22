using System.Globalization;
using System.Text.RegularExpressions;

namespace Stowage.Core.Planning {
    public static class EpisodeInfoParser {
        public const string Pattern =
            @"(?i)(?<title>.*?)[ ._\-]*(?<![\p{L}\p{N}])(?:S(?<season>[0-9]{1,3})(?:[ ._\-]*E[0-9]{1,4})*"
            + @"|(?:Season|Сезон)[ ._\-]+(?<season>[0-9]{1,3})|(?<season>[0-9]{1,2})x[0-9]{2,3})(?![\p{L}\p{N}])";

        const string YearsPattern = @"(?:19|20)[0-9]{2}(?:\s*[-–—]\s*(?:(?:19|20)[0-9]{2})?)?";

        static readonly Regex Matcher = new(Pattern, RegexOptions.CultureInvariant);

        static readonly Regex YearPrefixMatcher = new(
            @"^\s*(?:\[" + YearsPattern + @"\]|\(" + YearsPattern + @"\))[ ._\-]*",
            RegexOptions.CultureInvariant);

        public static EpisodeInfo? Parse(string text) {
            Match match = Matcher.Match(text);
            if(!match.Success) {
                return null;
            }

            string title = RemoveYearPrefix(match.Groups["title"].Value).Replace('.', ' ').Replace('_', ' ').Trim(' ', '-');
            int season = int.Parse(match.Groups["season"].Value, CultureInfo.InvariantCulture);
            return new EpisodeInfo(title, season);
        }

        public static string GetTorrentTitle(string torrentName) {
            string title = RemoveYearPrefix(torrentName);
            return title.Length > 0 ? title : torrentName;
        }

        static string RemoveYearPrefix(string text) {
            return YearPrefixMatcher.Replace(text, "");
        }
    }
}
