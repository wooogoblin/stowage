using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Planning {
    public static class PathTemplateRenderer {
        public static readonly IReadOnlyList<string> BuiltInTokens = ["name", "title", "season"];

        public static readonly Regex TokenMatcher = new(@"\{([A-Za-z][A-Za-z0-9]*)(:00)?\}");

        static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);

        public static TemplateRenderResult Render(Category category, string torrentName, string filePath) {
            Dictionary<string, string> values = [];
            string subject = filePath;
            if(category.NamePattern.Length > 0) {
                subject = category.MatchEachFile ? filePath : torrentName;
                try {
                    Regex regex = new(category.NamePattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, RegexTimeout);
                    Match match = regex.Match(subject);
                    if(!match.Success) {
                        return new TemplateRenderResult(
                            null,
                            new LocalizedText(TextCodes.NamePatternMismatch, ("name", subject), ("category", category.Name)));
                    }

                    foreach(string groupName in regex.GetGroupNames()) {
                        string value = Normalize(match.Groups[groupName].Value);
                        if(!groupName.All(char.IsAsciiDigit) && value.Length > 0) {
                            values[groupName] = value;
                        }
                    }
                } catch(RegexMatchTimeoutException) {
                    return new TemplateRenderResult(null, new LocalizedText(TextCodes.NamePatternTimeout));
                }
            }

            AddBuiltInValues(values, torrentName, filePath);

            StringBuilder path = new();
            int position = 0;
            foreach(Match token in TokenMatcher.Matches(category.Template)) {
                string name = token.Groups[1].Value;
                if(!values.TryGetValue(name, out string? value)) {
                    return new TemplateRenderResult(
                        null,
                        new LocalizedText(TextCodes.TokenNoValue, ("token", "{" + name + "}"), ("name", subject))) {
                        ShowFolder = name == "season"
                            ? FindShowFolder(category.Template[..token.Index], path + category.Template[position..token.Index])
                            : null
                    };
                }

                if(token.Groups[2].Success) {
                    if(!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number)) {
                        return new TemplateRenderResult(
                            null,
                            new LocalizedText(TextCodes.TokenNotNumber, ("token", "{" + name + "}"), ("value", value)));
                    }

                    value = number.ToString("00", CultureInfo.InvariantCulture);
                }

                path.Append(category.Template, position, token.Index - position).Append(Sanitize(value));
                position = token.Index + token.Length;
            }

            path.Append(category.Template, position, category.Template.Length - position);
            return new TemplateRenderResult(path.ToString(), null);
        }

        static string? FindShowFolder(string templatePrefix, string renderedPrefix) {
            int templateEnd = templatePrefix.LastIndexOf('/');
            return templateEnd > 0 && templatePrefix[..templateEnd].Contains("{title}")
                ? renderedPrefix[..renderedPrefix.LastIndexOf('/')]
                : null;
        }

        static void AddBuiltInValues(Dictionary<string, string> values, string torrentName, string filePath) {
            List<EpisodeInfo> episodes = FindEpisodes(torrentName, filePath);
            values.TryAdd("name", torrentName);
            values.TryAdd(
                "title",
                episodes.FirstOrDefault(e => e.Title.Length > 0)?.Title ?? EpisodeInfoParser.GetTorrentTitle(torrentName));
            int? season = episodes.FirstOrDefault()?.Season;
            if(season != null) {
                values.TryAdd("season", season.Value.ToString(CultureInfo.InvariantCulture));
            }
        }

        static List<EpisodeInfo> FindEpisodes(string torrentName, string filePath) {
            List<EpisodeInfo> episodes = [];
            foreach(string text in filePath.Split('/').Reverse().Append(torrentName)) {
                EpisodeInfo? episode = EpisodeInfoParser.Parse(text);
                if(episode != null) {
                    episodes.Add(episode);
                }
            }

            return episodes;
        }

        static string Normalize(string value) {
            return value.Replace('.', ' ').Replace('_', ' ').Trim(' ', '-');
        }

        static string Sanitize(string value) {
            return value.Replace('/', '_').Replace('\\', '_').Replace(':', '_');
        }
    }
}
