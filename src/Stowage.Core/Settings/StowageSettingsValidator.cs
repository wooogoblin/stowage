using System.Text.RegularExpressions;
using Stowage.Core.Planning;
using Stowage.Core.Texts;

namespace Stowage.Core.Settings {
    public static class StowageSettingsValidator {
        static readonly LocalizedText NotSet = new(TextCodes.ValueNotSet);

        static readonly Regex GroupNameMatcher = new("^[A-Za-z][A-Za-z0-9]*$");

        public static IReadOnlyList<ValidationError> Validate(StowageSettings settings) {
            List<ValidationError> errors = [];

            if(settings.PollIntervalSeconds is < 10 or > 3600) {
                errors.Add(new ValidationError("pollIntervalSeconds", new LocalizedText(TextCodes.PollIntervalRange)));
            }

            if(settings.RetentionDays is < 1 or > 3650) {
                errors.Add(new ValidationError("retentionDays", new LocalizedText(TextCodes.RetentionRange)));
            }

            errors.AddRange(ValidateTransmission(settings.Transmission));
            ValidateCleanup(settings.DefaultCleanup, "defaultCleanup", errors);
            string? sourceDir = ValidatePathMapping(settings.PathMapping, errors);
            ValidateCategories(settings.Categories, sourceDir, errors);
            ValidateRules(settings.Rules, settings.Categories, errors);
            return errors;
        }

        public static IReadOnlyList<ValidationError> ValidateTransmission(TransmissionConnection? connection) {
            if(connection == null) {
                return [new ValidationError("transmission", NotSet)];
            }

            List<ValidationError> errors = [];
            if(connection.Url == null) {
                errors.Add(new ValidationError("transmission.url", NotSet));
            } else if(connection.Url.Length > 0 && !IsValidTransmissionUrl(connection.Url)) {
                errors.Add(new ValidationError("transmission.url", new LocalizedText(TextCodes.TransmissionUrlInvalid)));
            } else if(HasCredentialsInUrl(connection.Url)) {
                errors.Add(new ValidationError("transmission.url", new LocalizedText(TextCodes.TransmissionUrlCredentials)));
            }

            if(connection.User == null) {
                errors.Add(new ValidationError("transmission.user", NotSet));
            } else if(connection.User.Length == 0 && !string.IsNullOrEmpty(connection.Password)) {
                errors.Add(new ValidationError("transmission.user", new LocalizedText(TextCodes.PasswordWithoutUser)));
            }

            return errors;
        }

        static bool HasCredentialsInUrl(string url) {
            return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.UserInfo.Length > 0;
        }

        static bool IsValidTransmissionUrl(string url) {
            return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
                && uri.Scheme is "http" or "https"
                && uri.Host.Length > 0
                && url.IndexOfAny(['?', '#']) < 0;
        }

        static string? ValidatePathMapping(PathMapping? mapping, List<ValidationError> errors) {
            if(mapping == null) {
                errors.Add(new ValidationError("pathMapping", NotSet));
                return null;
            }

            if(mapping.TransmissionDownloadDir == null || !mapping.TransmissionDownloadDir.StartsWith('/')) {
                errors.Add(new ValidationError(
                    "pathMapping.transmissionDownloadDir",
                    new LocalizedText(TextCodes.DownloadDirNotAbsolute)));
            }

            LocalizedText? sourceError = LibraryPathValidator.Validate(mapping.LibrarySourceDir);
            if(sourceError != null) {
                errors.Add(new ValidationError("pathMapping.librarySourceDir", sourceError));
                return null;
            }

            return mapping.LibrarySourceDir;
        }

        static void ValidateCleanup(CleanupPolicy? cleanup, string field, List<ValidationError> errors) {
            if(cleanup == null) {
                errors.Add(new ValidationError(field, NotSet));
                return;
            }

            if(cleanup.SeedDays is { } seedDays && (!double.IsFinite(seedDays) || seedDays < 0)) {
                errors.Add(new ValidationError(field + ".seedDays", new LocalizedText(TextCodes.SeedDaysInvalid)));
            }

            if(cleanup.Ratio is { } ratio && (!double.IsFinite(ratio) || ratio < 0)) {
                errors.Add(new ValidationError(field + ".ratio", new LocalizedText(TextCodes.RatioInvalid)));
            }

            if(cleanup.Kind == CleanupKind.AfterThreshold && !(cleanup.SeedDays > 0) && !(cleanup.Ratio > 0)) {
                errors.Add(new ValidationError(field + ".kind", new LocalizedText(TextCodes.ThresholdRequired)));
            }
        }

        static void ValidateCategories(
            IReadOnlyList<Category>? categories,
            string? sourceDir,
            List<ValidationError> errors) {
            if(categories == null) {
                errors.Add(new ValidationError("categories", NotSet));
                return;
            }

            HashSet<Guid> ids = [];
            for(int i = 0; i < categories.Count; i++) {
                Category? category = categories[i];
                string field = $"categories[{i}]";
                if(category == null) {
                    errors.Add(new ValidationError(field, NotSet));
                    continue;
                }

                if(!ids.Add(category.Id)) {
                    errors.Add(new ValidationError(field + ".id", new LocalizedText(TextCodes.CategoryIdNotUnique)));
                }

                if(string.IsNullOrWhiteSpace(category.Name)) {
                    errors.Add(new ValidationError(field + ".name", new LocalizedText(TextCodes.CategoryNameRequired)));
                }

                ValidateDestination(category.Destination, sourceDir, field + ".destination", errors);

                if(category.Layout == CategoryLayout.Template) {
                    ValidateTemplateSettings(category, field, errors);
                }

                if(category.IncludeExtensions == null) {
                    errors.Add(new ValidationError(field + ".includeExtensions", NotSet));
                }

                if(category.MinFileSizeMiB < 0) {
                    errors.Add(new ValidationError(field + ".minFileSizeMiB", new LocalizedText(TextCodes.MinFileSizeNegative)));
                }

                if(category.Cleanup != null && category.Action != FileAction.Move) {
                    ValidateCleanup(category.Cleanup, field + ".cleanup", errors);
                }
            }
        }

        static void ValidateDestination(string? destination, string? sourceDir, string field, List<ValidationError> errors) {
            if(destination == null) {
                errors.Add(new ValidationError(field, NotSet));
                return;
            }

            if(destination.Length == 0) {
                return;
            }

            LocalizedText? pathError = LibraryPathValidator.Validate(destination);
            if(pathError != null) {
                errors.Add(new ValidationError(field, pathError));
            } else if(sourceDir != null && PathMapper.IsWithin(destination, sourceDir)) {
                errors.Add(new ValidationError(field, new LocalizedText(TextCodes.DestinationInsideDownloads)));
            } else if(sourceDir != null && PathMapper.IsWithin(sourceDir, destination)) {
                errors.Add(new ValidationError(field, new LocalizedText(TextCodes.DestinationContainsDownloads)));
            }
        }

        static void ValidateTemplateSettings(Category category, string field, List<ValidationError> errors) {
            HashSet<string>? groups = ValidateNamePattern(category.NamePattern, field + ".namePattern", errors);
            ValidateTemplate(category.Template, groups, field + ".template", errors);
        }

        static HashSet<string>? ValidateNamePattern(string? namePattern, string field, List<ValidationError> errors) {
            if(namePattern == null) {
                errors.Add(new ValidationError(field, NotSet));
                return null;
            }

            if(namePattern.Length == 0) {
                return [];
            }

            Regex regex;
            try {
                regex = new Regex(namePattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            } catch(ArgumentException ex) {
                errors.Add(new ValidationError(field, new LocalizedText(TextCodes.PatternNotCompiled, ("error", ex.Message))));
                return null;
            }

            HashSet<string> groups = [];
            foreach(string groupName in regex.GetGroupNames()) {
                if(groupName.All(char.IsAsciiDigit)) {
                    continue;
                }

                if(GroupNameMatcher.IsMatch(groupName)) {
                    groups.Add(groupName);
                } else {
                    errors.Add(new ValidationError(field, new LocalizedText(TextCodes.GroupNameInvalid, ("group", groupName))));
                }
            }

            return groups;
        }

        static void ValidateTemplate(string? template, HashSet<string>? groups, string field, List<ValidationError> errors) {
            if(template == null) {
                errors.Add(new ValidationError(field, NotSet));
                return;
            }

            if(groups == null) {
                return;
            }

            HashSet<string> known = [.. PathTemplateRenderer.BuiltInTokens, .. groups];
            foreach(Match token in PathTemplateRenderer.TokenMatcher.Matches(template)) {
                if(!known.Contains(token.Groups[1].Value)) {
                    string allowed = string.Join(", ", known.Select(t => "{" + t + "}"));
                    errors.Add(new ValidationError(
                        field,
                        new LocalizedText(TextCodes.UnknownToken, ("token", "{" + token.Groups[1].Value + "}"), ("allowed", allowed))));
                    return;
                }
            }

            if(PathTemplateRenderer.TokenMatcher.Replace(template, "").AsSpan().IndexOfAny('{', '}') >= 0) {
                errors.Add(new ValidationError(field, new LocalizedText(TextCodes.MalformedToken)));
                return;
            }

            string probe = PathTemplateRenderer.TokenMatcher.Replace(template, match => match.Groups[2].Success ? "1" : "x");
            LocalizedText? pathError = LibraryPathValidator.Validate(probe);
            if(pathError != null) {
                errors.Add(new ValidationError(field, pathError));
            }
        }

        static void ValidateRules(
            IReadOnlyList<ClassificationRule>? rules,
            IReadOnlyList<Category>? categories,
            List<ValidationError> errors) {
            if(rules == null) {
                errors.Add(new ValidationError("rules", NotSet));
                return;
            }

            HashSet<Guid> categoryIds = categories == null
                ? []
                : categories.Where(c => c != null).Select(c => c.Id).ToHashSet();
            HashSet<Guid> ids = [];
            for(int i = 0; i < rules.Count; i++) {
                ClassificationRule? rule = rules[i];
                string field = $"rules[{i}]";
                if(rule == null) {
                    errors.Add(new ValidationError(field, NotSet));
                    continue;
                }

                if(!ids.Add(rule.Id)) {
                    errors.Add(new ValidationError(field + ".id", new LocalizedText(TextCodes.RuleIdNotUnique)));
                }

                if(string.IsNullOrWhiteSpace(rule.Name)) {
                    errors.Add(new ValidationError(field + ".name", new LocalizedText(TextCodes.RuleNameRequired)));
                }

                if(!categoryIds.Contains(rule.CategoryId)) {
                    errors.Add(new ValidationError(field + ".categoryId", new LocalizedText(TextCodes.RuleCategoryMissing)));
                }

                ValidateConditions(rule, field, errors);
            }
        }

        static void ValidateConditions(ClassificationRule rule, string field, List<ValidationError> errors) {
            if(rule.Labels == null) {
                errors.Add(new ValidationError(field + ".labels", NotSet));
            }

            if(rule.TrackerDomain == null) {
                errors.Add(new ValidationError(field + ".trackerDomain", NotSet));
            }

            if(rule.NamePattern == null) {
                errors.Add(new ValidationError(field + ".namePattern", NotSet));
            }

            if(rule.Extensions == null) {
                errors.Add(new ValidationError(field + ".extensions", NotSet));
            }

            if(rule.Labels == null || rule.TrackerDomain == null || rule.NamePattern == null || rule.Extensions == null) {
                return;
            }

            bool hasCondition = rule.Labels.Count > 0
                || rule.TrackerDomain.Length > 0
                || rule.NamePattern.Length > 0
                || rule.Extensions.Count > 0;
            if(!hasCondition) {
                errors.Add(new ValidationError(field, new LocalizedText(TextCodes.ConditionRequired)));
            }

            if(rule.NamePattern.Length > 0 && !IsValidRegex(rule.NamePattern)) {
                errors.Add(new ValidationError(field + ".namePattern", new LocalizedText(TextCodes.RulePatternInvalid)));
            }

            if(rule.Extensions.Count > 0 && rule.MinExtensionSharePercent is < 1 or > 100) {
                errors.Add(new ValidationError(
                    field + ".minExtensionSharePercent",
                    new LocalizedText(TextCodes.ExtensionShareRange)));
            }

            if(rule.MaxMatchingFiles < 1) {
                errors.Add(new ValidationError(
                    field + ".maxMatchingFiles",
                    new LocalizedText(TextCodes.MaxFilesMin)));
            }

            if(rule.MaxMatchingFiles != null && rule.Extensions.Count == 0) {
                errors.Add(new ValidationError(
                    field + ".maxMatchingFiles",
                    new LocalizedText(TextCodes.MaxFilesNeedsExtensions)));
            }
        }

        static bool IsValidRegex(string pattern) {
            try {
                _ = new Regex(pattern);
                return true;
            } catch(ArgumentException) {
                return false;
            }
        }
    }
}
