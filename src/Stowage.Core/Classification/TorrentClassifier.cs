using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Classification {
    public class TorrentClassifier(ILogger<TorrentClassifier> logger) {
        static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);

        public ClassificationResult Classify(TorrentDto torrent, IReadOnlyList<ClassificationRule> rules) {
            List<TorrentFileDto> wantedFiles = torrent.Files.Where(f => f.Wanted).ToList();
            foreach(ClassificationRule rule in rules) {
                if(rule.Enabled && IsMatch(torrent, wantedFiles, rule)) {
                    return new ClassificationResult(rule.CategoryId, rule.Name, new LocalizedText(TextCodes.RuleMatched, ("rule", rule.Name)));
                }
            }

            return new ClassificationResult(null, null, new LocalizedText(TextCodes.NoRuleMatched));
        }

        bool IsMatch(TorrentDto torrent, IReadOnlyList<TorrentFileDto> wantedFiles, ClassificationRule rule) {
            if(rule.Labels.Count > 0
                && !torrent.Labels.Any(l => rule.Labels.Contains(l, StringComparer.OrdinalIgnoreCase))) {
                return false;
            }

            if(rule.TrackerDomain.Length > 0 && !torrent.TrackerHosts.Any(h => IsHostInDomain(h, rule.TrackerDomain))) {
                return false;
            }

            if(rule.NamePattern.Length > 0 && !IsNameMatch(torrent, wantedFiles, rule)) {
                return false;
            }

            return rule.Extensions.Count == 0 || IsExtensionMatch(wantedFiles, rule);
        }

        static bool IsHostInDomain(string host, string domain) {
            return host.Equals(domain, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
        }

        bool IsNameMatch(TorrentDto torrent, IReadOnlyList<TorrentFileDto> wantedFiles, ClassificationRule rule) {
            Regex regex = new(rule.NamePattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, RegexTimeout);
            try {
                return regex.IsMatch(torrent.Name) || wantedFiles.Any(f => regex.IsMatch(f.Path));
            } catch(RegexMatchTimeoutException) {
                logger.LogWarning(
                    "Rule {RuleName} skipped: name pattern check timed out for torrent {TorrentName}",
                    rule.Name,
                    torrent.Name);
                return false;
            }
        }

        static bool IsExtensionMatch(IReadOnlyList<TorrentFileDto> wantedFiles, ClassificationRule rule) {
            HashSet<string> extensions = new(rule.Extensions, StringComparer.OrdinalIgnoreCase);
            List<TorrentFileDto> matching = wantedFiles.Where(f => extensions.Contains(FileExtensions.Of(f.Path))).ToList();
            if(rule.MinExtensionSharePercent > 0) {
                long total = wantedFiles.Sum(f => f.Length);
                long matched = matching.Sum(f => f.Length);
                if(total == 0 || matched * 100 < total * rule.MinExtensionSharePercent) {
                    return false;
                }
            }

            return rule.MaxMatchingFiles == null
                || matching.Count(f => !ExtraFileDetector.IsExtra(f.Path)) <= rule.MaxMatchingFiles;
        }
    }
}
