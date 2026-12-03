using System.Text.RegularExpressions;
using Stowage.Core.Planning;

namespace Stowage.Core.Settings {
    public static class StowageSettingsValidator {
        const string NotSetMessage = "Значение не задано.";
        const string PatternNotCompiledFormat = "Регулярное выражение не компилируется: {0}";
        const string GroupNameInvalidFormat = "Имя группы «{0}» недопустимо: только латиница и цифры, первая — буква.";
        const string UnknownTokenFormat = "Неизвестный токен {0}. Допустимы: {1}.";
        const string TransmissionUrlInvalidMessage =
            "Адрес Transmission должен быть вида http://192.168.1.10:9091/transmission/rpc: схема http или https, имя или IP сервера, без ? и #.";
        const string TransmissionUrlCredentialsMessage =
            "Логин и пароль укажите в отдельных полях, а не в адресе.";
        const string MalformedTokenMessage = "Шаблон содержит незакрытую или лишнюю фигурную скобку. Токены записываются как {имя} или {имя:00}.";

        static readonly Regex GroupNameMatcher = new("^[A-Za-z][A-Za-z0-9]*$");

        public static IReadOnlyList<ValidationError> Validate(StowageSettings settings) {
            List<ValidationError> errors = [];

            if(settings.PollIntervalSeconds is < 10 or > 3600) {
                errors.Add(new ValidationError(
                    "pollIntervalSeconds",
                    "Интервал опроса должен быть от 10 до 3600 секунд."));
            }

            if(settings.RetentionDays is < 1 or > 3650) {
                errors.Add(new ValidationError("retentionDays", "Срок хранения должен быть от 1 до 3650 дней."));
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
                return [new ValidationError("transmission", NotSetMessage)];
            }

            List<ValidationError> errors = [];
            if(connection.Url == null) {
                errors.Add(new ValidationError("transmission.url", NotSetMessage));
            } else if(connection.Url.Length > 0 && !IsValidTransmissionUrl(connection.Url)) {
                errors.Add(new ValidationError("transmission.url", TransmissionUrlInvalidMessage));
            } else if(HasCredentialsInUrl(connection.Url)) {
                errors.Add(new ValidationError("transmission.url", TransmissionUrlCredentialsMessage));
            }

            if(connection.User == null) {
                errors.Add(new ValidationError("transmission.user", NotSetMessage));
            } else if(connection.User.Length == 0 && !string.IsNullOrEmpty(connection.Password)) {
                errors.Add(new ValidationError("transmission.user", "Пароль задан без логина."));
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
                errors.Add(new ValidationError("pathMapping", NotSetMessage));
                return null;
            }

            if(mapping.TransmissionDownloadDir == null || !mapping.TransmissionDownloadDir.StartsWith('/')) {
                errors.Add(new ValidationError(
                    "pathMapping.transmissionDownloadDir",
                    "Папка загрузок Transmission должна быть абсолютным путём, например /downloads."));
            }

            string? sourceError = LibraryPathValidator.Validate(mapping.LibrarySourceDir);
            if(sourceError != null) {
                errors.Add(new ValidationError("pathMapping.librarySourceDir", sourceError));
                return null;
            }

            return mapping.LibrarySourceDir;
        }

        static void ValidateCleanup(CleanupPolicy? cleanup, string field, List<ValidationError> errors) {
            if(cleanup == null) {
                errors.Add(new ValidationError(field, NotSetMessage));
                return;
            }

            if(cleanup.SeedDays is { } seedDays && (!double.IsFinite(seedDays) || seedDays < 0)) {
                errors.Add(new ValidationError(
                    field + ".seedDays",
                    "Срок раздачи должен быть числом не меньше 0."));
            }

            if(cleanup.Ratio is { } ratio && (!double.IsFinite(ratio) || ratio < 0)) {
                errors.Add(new ValidationError(field + ".ratio", "Ратио должно быть числом не меньше 0."));
            }

            if(cleanup.Kind == CleanupKind.AfterThreshold && !(cleanup.SeedDays > 0) && !(cleanup.Ratio > 0)) {
                errors.Add(new ValidationError(
                    field + ".kind",
                    "Для очистки после порога задайте срок раздачи или ратио."));
            }
        }

        static void ValidateCategories(
            IReadOnlyList<Category>? categories,
            string? sourceDir,
            List<ValidationError> errors) {
            if(categories == null) {
                errors.Add(new ValidationError("categories", NotSetMessage));
                return;
            }

            HashSet<Guid> ids = [];
            for(int i = 0; i < categories.Count; i++) {
                Category? category = categories[i];
                string field = $"categories[{i}]";
                if(category == null) {
                    errors.Add(new ValidationError(field, NotSetMessage));
                    continue;
                }

                if(!ids.Add(category.Id)) {
                    errors.Add(new ValidationError(field + ".id", "Идентификатор категории не уникален."));
                }

                if(string.IsNullOrWhiteSpace(category.Name)) {
                    errors.Add(new ValidationError(field + ".name", "Укажите название категории."));
                }

                ValidateDestination(category.Destination, sourceDir, field + ".destination", errors);

                if(category.Layout == CategoryLayout.Template) {
                    ValidateTemplateSettings(category, field, errors);
                }

                if(category.IncludeExtensions == null) {
                    errors.Add(new ValidationError(field + ".includeExtensions", NotSetMessage));
                }

                if(category.MinFileSizeMiB < 0) {
                    errors.Add(new ValidationError(
                        field + ".minFileSizeMiB",
                        "Минимальный размер файла не может быть отрицательным."));
                }

                if(category.Cleanup != null && category.Action != FileAction.Move) {
                    ValidateCleanup(category.Cleanup, field + ".cleanup", errors);
                }
            }
        }

        static void ValidateDestination(string? destination, string? sourceDir, string field, List<ValidationError> errors) {
            if(destination == null) {
                errors.Add(new ValidationError(field, NotSetMessage));
                return;
            }

            if(destination.Length == 0) {
                return;
            }

            string? pathError = LibraryPathValidator.Validate(destination);
            if(pathError != null) {
                errors.Add(new ValidationError(field, pathError));
            } else if(sourceDir != null && PathMapper.IsWithin(destination, sourceDir)) {
                errors.Add(new ValidationError(field, "Папка назначения находится внутри папки загрузок."));
            } else if(sourceDir != null && PathMapper.IsWithin(sourceDir, destination)) {
                errors.Add(new ValidationError(field, "Папка назначения содержит папку загрузок."));
            }
        }

        static void ValidateTemplateSettings(Category category, string field, List<ValidationError> errors) {
            HashSet<string>? groups = ValidateNamePattern(category.NamePattern, field + ".namePattern", errors);
            ValidateTemplate(category.Template, groups, field + ".template", errors);
        }

        static HashSet<string>? ValidateNamePattern(string? namePattern, string field, List<ValidationError> errors) {
            if(namePattern == null) {
                errors.Add(new ValidationError(field, NotSetMessage));
                return null;
            }

            if(namePattern.Length == 0) {
                return [];
            }

            Regex regex;
            try {
                regex = new Regex(namePattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            } catch(ArgumentException ex) {
                errors.Add(new ValidationError(field, string.Format(PatternNotCompiledFormat, ex.Message)));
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
                    errors.Add(new ValidationError(field, string.Format(GroupNameInvalidFormat, groupName)));
                }
            }

            return groups;
        }

        static void ValidateTemplate(string? template, HashSet<string>? groups, string field, List<ValidationError> errors) {
            if(template == null) {
                errors.Add(new ValidationError(field, NotSetMessage));
                return;
            }

            if(groups == null) {
                return;
            }

            HashSet<string> known = [.. PathTemplateRenderer.BuiltInTokens, .. groups];
            foreach(Match token in PathTemplateRenderer.TokenMatcher.Matches(template)) {
                if(!known.Contains(token.Groups[1].Value)) {
                    string allowed = string.Join(", ", known.Select(t => "{" + t + "}"));
                    errors.Add(new ValidationError(field, string.Format(UnknownTokenFormat, "{" + token.Groups[1].Value + "}", allowed)));
                    return;
                }
            }

            if(PathTemplateRenderer.TokenMatcher.Replace(template, "").AsSpan().IndexOfAny('{', '}') >= 0) {
                errors.Add(new ValidationError(field, MalformedTokenMessage));
                return;
            }

            string probe = PathTemplateRenderer.TokenMatcher.Replace(template, match => match.Groups[2].Success ? "1" : "x");
            string? pathError = LibraryPathValidator.Validate(probe);
            if(pathError != null) {
                errors.Add(new ValidationError(field, pathError));
            }
        }

        static void ValidateRules(
            IReadOnlyList<ClassificationRule>? rules,
            IReadOnlyList<Category>? categories,
            List<ValidationError> errors) {
            if(rules == null) {
                errors.Add(new ValidationError("rules", NotSetMessage));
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
                    errors.Add(new ValidationError(field, NotSetMessage));
                    continue;
                }

                if(!ids.Add(rule.Id)) {
                    errors.Add(new ValidationError(field + ".id", "Идентификатор правила не уникален."));
                }

                if(string.IsNullOrWhiteSpace(rule.Name)) {
                    errors.Add(new ValidationError(field + ".name", "Укажите название правила."));
                }

                if(!categoryIds.Contains(rule.CategoryId)) {
                    errors.Add(new ValidationError(field + ".categoryId", "Выбранная категория не существует."));
                }

                ValidateConditions(rule, field, errors);
            }
        }

        static void ValidateConditions(ClassificationRule rule, string field, List<ValidationError> errors) {
            if(rule.Labels == null) {
                errors.Add(new ValidationError(field + ".labels", NotSetMessage));
            }

            if(rule.TrackerDomain == null) {
                errors.Add(new ValidationError(field + ".trackerDomain", NotSetMessage));
            }

            if(rule.NamePattern == null) {
                errors.Add(new ValidationError(field + ".namePattern", NotSetMessage));
            }

            if(rule.Extensions == null) {
                errors.Add(new ValidationError(field + ".extensions", NotSetMessage));
            }

            if(rule.Labels == null || rule.TrackerDomain == null || rule.NamePattern == null || rule.Extensions == null) {
                return;
            }

            bool hasCondition = rule.Labels.Count > 0
                || rule.TrackerDomain.Length > 0
                || rule.NamePattern.Length > 0
                || rule.Extensions.Count > 0;
            if(!hasCondition) {
                errors.Add(new ValidationError(field, "Задайте хотя бы одно условие."));
            }

            if(rule.NamePattern.Length > 0 && !IsValidRegex(rule.NamePattern)) {
                errors.Add(new ValidationError(
                    field + ".namePattern",
                    "Шаблон имени не является корректным регулярным выражением."));
            }

            if(rule.Extensions.Count > 0 && rule.MinExtensionSharePercent is < 1 or > 100) {
                errors.Add(new ValidationError(
                    field + ".minExtensionSharePercent",
                    "Доля расширений должна быть от 1 до 100 процентов."));
            }

            if(rule.MaxMatchingFiles < 1) {
                errors.Add(new ValidationError(
                    field + ".maxMatchingFiles",
                    "Максимальное число файлов должно быть не меньше 1."));
            }

            if(rule.MaxMatchingFiles != null && rule.Extensions.Count == 0) {
                errors.Add(new ValidationError(
                    field + ".maxMatchingFiles",
                    "Максимальное число файлов задаётся только вместе с расширениями."));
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
