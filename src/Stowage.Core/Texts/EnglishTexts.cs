using System.Text.RegularExpressions;

namespace Stowage.Core.Texts {
    public static class EnglishTexts {
        public static readonly IReadOnlyDictionary<string, string> Templates = new Dictionary<string, string> {
            [TextCodes.Text] = "{text}",

            [TextCodes.RuleMatched] = "Rule \"{rule}\"",
            [TextCodes.NoRuleMatched] = "No rule matched",
            [TextCodes.CategoryChosenManually] = "Category chosen manually",

            [TextCodes.CategoryDestinationMissing] = "Set a destination folder for category \"{category}\".",
            [TextCodes.OutsideDownloadDir] = "Torrent folder {path} is outside the Transmission download folder {downloadDir}.",
            [TextCodes.AllFilesFiltered] = "All files of the torrent are filtered out.",
            [TextCodes.DuplicateDestination] = "Two files map to the same path: {path}.",
            [TextCodes.DirectoryClash] = "File {path} has the same path as a folder of another file.",
            [TextCodes.NameMismatch] =
                "Names did not match the pattern of category \"{category}\": {count} file(s) placed as in the torrent.",
            [TextCodes.MoveNeedsAllFiles] = "Move requires placing every file of the torrent: {count} skipped.",

            [TextCodes.NamePatternTimeout] = "Name parsing took longer than 100 ms",
            [TextCodes.NamePatternMismatch] = "Name \"{name}\" does not match the name pattern of category \"{category}\"",
            [TextCodes.TokenNoValue] = "No value for token {token} in \"{name}\"",
            [TextCodes.TokenNotNumber] = "Token {token} is not a number: \"{value}\"",

            [TextCodes.PathNotSet] = "Path is not set.",
            [TextCodes.PathInvalidChars] = "Path \"{path}\" contains invalid characters.",
            [TextCodes.PathEmptySegment] = "Path \"{path}\" contains an empty segment.",
            [TextCodes.PathDotSegment] = "Path \"{path}\" contains segment \"{segment}\".",
            [TextCodes.PathSegmentTrailingDot] = "Segment \"{segment}\" of path \"{path}\" ends with a dot or a space.",

            [TextCodes.SourceMissing] = "Source file is missing or has changed: {path}",
            [TextCodes.DestinationBusy] = "Path is already taken: {path}",
            [TextCodes.SourceChangedDuringApply] = "Source file changed while placing: {path}",
            [TextCodes.InstalledChanged] = "Library file was changed or deleted: {path}",
            [TextCodes.StagedLost] = "Temporary file is lost: {path}",
            [TextCodes.RollbackSourceRemoved] = "Cannot roll back: the source files were already removed from Transmission.",
            [TextCodes.RollbackSingleCopy] = "Source is gone, rolling back would delete the only copy: {path}",
            [TextCodes.FileSystemError] = "File system error ({path}): {error}",
            [TextCodes.RollbackDestinationChanged] = "Library file was changed, rollback not done: {path}",

            [TextCodes.TorrentFound] = "Torrent found",
            [TextCodes.ApplyStarted] = "Placing started",
            [TextCodes.PlanUpdated] = "Plan updated",
            [TextCodes.ApplyDone] = "Files placed: {installed}, skipped: {skipped}",
            [TextCodes.ApplyStopped] = "Placing stopped: {error}",
            [TextCodes.SourceRemoved] = "Torrent removed from Transmission",
            [TextCodes.RemovalRequested] = "Requested removal of the torrent from Transmission",
            [TextCodes.RemovalDeferred] = "Removal postponed: {reason}",
            [TextCodes.SourceFilesRemain] = "Torrent removed from Transmission, source files remain: {files}",
            [TextCodes.RemovedWhileProcessing] = "Torrent was removed from Transmission while processing",
            [TextCodes.RemovedBeforeApply] = "Torrent disappeared from Transmission before placing",
            [TextCodes.RollbackDone] = "Rolled back",
            [TextCodes.RollbackFailed] = "Rollback failed: {error}",
            [TextCodes.CategoryRemoved] = "Category was removed from settings",
            [TextCodes.LibraryFileChanged] = "library file {path} was changed or deleted",
            [TextCodes.SourceFileChanged] = "source file {path} has changed",
            [TextCodes.SharedFile] = "file {path} is used by torrent \"{torrent}\"",
            [TextCodes.CleanupPathsChanged] = "the torrent's current download folder or file list differs from the placement",
            [TextCodes.CleanupSnapshotIncomplete] = "some Transmission torrents could not be read, so shared files could not be ruled out",
            [TextCodes.CleanupSettingsChanged] = "the settings changed during the scan",
            [TextCodes.CleanupTorrentIncomplete] = "Transmission is verifying the torrent or reports it as incomplete",

            [TextCodes.ActionNoLongerAvailable] = "Action \"{action}\" is no longer available",
            [TextCodes.TorrentGoneActionCancelled] = "Torrent is no longer in Transmission, action \"{action}\" cancelled",
            [TextCodes.PlanChangedApproveAgain] = "Plan has changed, approve it again",
            [TextCodes.CategoryAssigned] = "Category chosen manually: {category}",
            [TextCodes.IgnoredManually] = "Torrent ignored manually",
            [TextCodes.InternalError] = "Internal error: {type}: {error}",

            [TextCodes.ActionUnavailable] = "Action \"{action}\" is not available for a torrent in status \"{status}\"",
            [TextCodes.CategoryNotFound] = "Category not found",
            [TextCodes.TorrentGone] = "Torrent is no longer in Transmission",
            [TextCodes.PlacementNotFound] = "Placement not found",
            [TextCodes.NothingToPreview] = "Pick a torrent or enter a file name",
            [TextCodes.NotSettingsFile] = "The file is not a Stowage settings file: {error}",
            [TextCodes.SettingsFileEmpty] = "The file is not a Stowage settings file: the document is empty",
            [TextCodes.SettingsConflict] = "Settings were changed in another tab.",

            [TextCodes.CommandApprove] = "Approve",
            [TextCodes.CommandAssignCategory] = "Choose category",
            [TextCodes.CommandRetry] = "Retry",
            [TextCodes.CommandIgnore] = "Ignore",
            [TextCodes.CommandRollback] = "Roll back",

            [TextCodes.StatusUnclassified] = "Needs review",
            [TextCodes.StatusPlanned] = "Awaiting approval",
            [TextCodes.StatusApplying] = "Placing",
            [TextCodes.StatusDone] = "Placed",
            [TextCodes.StatusFailed] = "Failed",
            [TextCodes.StatusIgnored] = "Ignored",
            [TextCodes.StatusRollingBack] = "Rolling back",
            [TextCodes.StatusRolledBack] = "Rolled back",
            [TextCodes.StatusCleaningSource] = "Removing torrent",

            [TextCodes.ValueNotSet] = "Value is not set.",
            [TextCodes.PollIntervalRange] = "Poll interval must be between 10 and 3600 seconds.",
            [TextCodes.RetentionRange] = "Retention must be between 1 and 3650 days.",
            [TextCodes.TransmissionUrlInvalid] =
                "Transmission URL must look like http://192.168.1.10:9091/transmission/rpc: http or https, a host name or IP, no ? or #.",
            [TextCodes.TransmissionUrlCredentials] = "Put the user name and password in their own fields, not in the URL.",
            [TextCodes.PasswordWithoutUser] = "Password is set without a user name.",
            [TextCodes.DownloadDirNotAbsolute] = "Transmission download folder must be an absolute path, such as /downloads.",
            [TextCodes.SeedDaysInvalid] = "Seeding days must be a number of 0 or more.",
            [TextCodes.RatioInvalid] = "Ratio must be a number of 0 or more.",
            [TextCodes.ThresholdRequired] = "Set seeding days or a ratio to remove after a threshold.",
            [TextCodes.CategoryIdNotUnique] = "Category id is not unique.",
            [TextCodes.CategoryNameRequired] = "Enter a category name.",
            [TextCodes.MinFileSizeNegative] = "Minimum file size cannot be negative.",
            [TextCodes.DestinationInsideDownloads] = "Destination folder is inside the download folder.",
            [TextCodes.DestinationContainsDownloads] = "Destination folder contains the download folder.",
            [TextCodes.PatternNotCompiled] = "Regular expression does not compile: {error}",
            [TextCodes.GroupNameInvalid] = "Group name \"{group}\" is invalid: use Latin letters and digits, starting with a letter.",
            [TextCodes.UnknownToken] = "Unknown token {token}. Allowed: {allowed}.",
            [TextCodes.MalformedToken] = "Template has an unclosed or extra curly brace. Write tokens as {name} or {name:00}.",
            [TextCodes.RuleIdNotUnique] = "Rule id is not unique.",
            [TextCodes.RuleNameRequired] = "Enter a rule name.",
            [TextCodes.RuleCategoryMissing] = "The selected category does not exist.",
            [TextCodes.ConditionRequired] = "Add at least one condition.",
            [TextCodes.RulePatternInvalid] = "Name pattern is not a valid regular expression.",
            [TextCodes.ExtensionShareRange] = "Extension share must be between 1 and 100 percent.",
            [TextCodes.MaxFilesMin] = "Maximum number of files must be at least 1.",
            [TextCodes.MaxFilesNeedsExtensions] = "Maximum number of files can only be set together with extensions.",

            [TextCodes.TransmissionVersion] = "Connected, Transmission {version}",
            [TextCodes.TransmissionInvalidResponse] = "Transmission returned an invalid response.",
            [TextCodes.TransmissionRejected] = "Transmission rejected the request: {error}",
            [TextCodes.TransmissionUnauthorized] = "Transmission returned HTTP 401. Check the RPC user name and password.",
            [TextCodes.TransmissionForbidden] = "Transmission returned HTTP 403. Check rpc-whitelist.",
            [TextCodes.TransmissionHttpStatus] = "Transmission returned HTTP {status}.",
            [TextCodes.TransmissionUnavailable] = "Transmission is unavailable: {error}",
            [TextCodes.TransmissionSessionRejected] = "Transmission did not accept the session id.",
            [TextCodes.TransmissionUrlNotSet] = "Transmission URL is not set. Set it in Settings → Transmission.",

            [TextCodes.NotRegularFile] = "Expected a regular file: {path}",
            [TextCodes.SymbolicLink] = "Path contains a symbolic link: {path}",
            [TextCodes.OutsideLibrary] = "Path is outside the library: {path}",
            [TextCodes.DownloadDirNotFound] = "Download folder not found: {path}",
            [TextCodes.DestinationDirNotFound] = "Destination folder not found: {path}",
            [TextCodes.DestinationNotWritable] = "Cannot write to the destination folder: {error}",
            [TextCodes.NoFilesForHardlinkCheck] = "The download folder has no files, so hardlinks cannot be checked.",
            [TextCodes.CrossDevice] =
                "Source and destination are on different file systems. Choose Copy in the category or mount them as one file system.",
            [TextCodes.HardlinkCheckFailed] = "Cannot create a hardlink: {error}"
        };

        static readonly Regex Placeholder = new(@"\{([A-Za-z][A-Za-z0-9]*)\}");

        public static string Format(LocalizedText text) {
            string template = Templates.GetValueOrDefault(text.Code, text.Code);
            return Placeholder.Replace(
                template,
                match => FormatArg(text, match.Groups[1].Value) ?? match.Value);
        }

        static string? FormatArg(LocalizedText text, string name) {
            if(text.Args.TryGetValue(name, out string? value)) {
                return value;
            }

            return text.Nested.TryGetValue(name, out LocalizedText? nested) ? Format(nested) : null;
        }
    }
}
