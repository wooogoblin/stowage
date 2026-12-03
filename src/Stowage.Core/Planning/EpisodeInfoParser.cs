using System.Globalization;
using System.Text.RegularExpressions;

namespace Stowage.Core.Planning {
    public static class EpisodeInfoParser {
        public const string Pattern =
            @"(?i)(?<title>.*?)[ ._\-]*(?<![\p{L}\p{N}])(?:S(?<season>[0-9]{1,3})(?:[ ._\-]*E[0-9]{1,4})*"
            + @"|(?:Season|Сезон)[ ._\-]+(?<season>[0-9]{1,3})|(?<season>[0-9]{1,2})x[0-9]{2,3})(?![\p{L}\p{N}])";

        static readonly Regex Matcher = new(Pattern, RegexOptions.CultureInvariant);

        public static EpisodeInfo? Parse(string text) {
            Match match = Matcher.Match(text);
            if(!match.Success) {
                return null;
            }

            string title = match.Groups["title"].Value.Replace('.', ' ').Replace('_', ' ').Trim(' ', '-');
            int season = int.Parse(match.Groups["season"].Value, CultureInfo.InvariantCulture);
            return new EpisodeInfo(title, season);
        }
    }
}
