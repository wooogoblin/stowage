namespace Stowage.Core.Texts {
    public static class TextCodes {
        public const string Text = "text";

        public const string RuleMatched = "ruleMatched";
        public const string NoRuleMatched = "noRuleMatched";
        public const string CategoryChosenManually = "categoryChosenManually";

        public const string CategoryDestinationMissing = "categoryDestinationMissing";
        public const string OutsideDownloadDir = "outsideDownloadDir";
        public const string AllFilesFiltered = "allFilesFiltered";
        public const string DuplicateDestination = "duplicateDestination";
        public const string DirectoryClash = "directoryClash";
        public const string NameMismatch = "nameMismatch";
        public const string MoveNeedsAllFiles = "moveNeedsAllFiles";

        public const string NamePatternTimeout = "namePatternTimeout";
        public const string NamePatternMismatch = "namePatternMismatch";
        public const string TokenNoValue = "tokenNoValue";
        public const string TokenNotNumber = "tokenNotNumber";

        public const string PathNotSet = "pathNotSet";
        public const string PathInvalidChars = "pathInvalidChars";
        public const string PathEmptySegment = "pathEmptySegment";
        public const string PathDotSegment = "pathDotSegment";
        public const string PathSegmentTrailingDot = "pathSegmentTrailingDot";

        public const string SourceMissing = "sourceMissing";
        public const string DestinationBusy = "destinationBusy";
        public const string SourceChangedDuringApply = "sourceChangedDuringApply";
        public const string InstalledChanged = "installedChanged";
        public const string StagedLost = "stagedLost";
        public const string RollbackSourceRemoved = "rollbackSourceRemoved";
        public const string RollbackSingleCopy = "rollbackSingleCopy";
        public const string FileSystemError = "fileSystemError";
        public const string RollbackDestinationChanged = "rollbackDestinationChanged";

        public const string TorrentFound = "torrentFound";
        public const string PlanUpdated = "planUpdated";
        public const string ApplyStarted = "applyStarted";
        public const string ApplyDone = "applyDone";
        public const string ApplyStopped = "applyStopped";
        public const string SourceRemoved = "sourceRemoved";
        public const string RemovalRequested = "removalRequested";
        public const string RemovalDeferred = "removalDeferred";
        public const string SourceFilesRemain = "sourceFilesRemain";
        public const string RemovedWhileProcessing = "removedWhileProcessing";
        public const string RemovedBeforeApply = "removedBeforeApply";
        public const string RollbackDone = "rollbackDone";
        public const string RollbackFailed = "rollbackFailed";
        public const string CategoryRemoved = "categoryRemoved";
        public const string LibraryFileChanged = "libraryFileChanged";
        public const string SourceFileChanged = "sourceFileChanged";
        public const string SharedFile = "sharedFile";
        public const string CleanupPathsChanged = "cleanupPathsChanged";
        public const string CleanupSnapshotIncomplete = "cleanupSnapshotIncomplete";
        public const string CleanupSettingsChanged = "cleanupSettingsChanged";
        public const string CleanupTorrentIncomplete = "cleanupTorrentIncomplete";

        public const string ActionNoLongerAvailable = "actionNoLongerAvailable";
        public const string TorrentGoneActionCancelled = "torrentGoneActionCancelled";
        public const string PlanChangedApproveAgain = "planChangedApproveAgain";
        public const string CategoryAssigned = "categoryAssigned";
        public const string IgnoredManually = "ignoredManually";
        public const string InternalError = "internalError";

        public const string ActionUnavailable = "actionUnavailable";
        public const string CategoryNotFound = "categoryNotFound";
        public const string TorrentGone = "torrentGone";
        public const string PlacementNotFound = "placementNotFound";
        public const string NothingToPreview = "nothingToPreview";
        public const string NotSettingsFile = "notSettingsFile";
        public const string SettingsFileEmpty = "settingsFileEmpty";
        public const string SettingsConflict = "settingsConflict";

        public const string CommandApprove = "commandApprove";
        public const string CommandAssignCategory = "commandAssignCategory";
        public const string CommandRetry = "commandRetry";
        public const string CommandIgnore = "commandIgnore";
        public const string CommandRollback = "commandRollback";

        public const string StatusUnclassified = "statusUnclassified";
        public const string StatusPlanned = "statusPlanned";
        public const string StatusApplying = "statusApplying";
        public const string StatusDone = "statusDone";
        public const string StatusFailed = "statusFailed";
        public const string StatusIgnored = "statusIgnored";
        public const string StatusRollingBack = "statusRollingBack";
        public const string StatusRolledBack = "statusRolledBack";
        public const string StatusCleaningSource = "statusCleaningSource";

        public const string ValueNotSet = "valueNotSet";
        public const string PollIntervalRange = "pollIntervalRange";
        public const string RetentionRange = "retentionRange";
        public const string TransmissionUrlInvalid = "transmissionUrlInvalid";
        public const string TransmissionUrlCredentials = "transmissionUrlCredentials";
        public const string PasswordWithoutUser = "passwordWithoutUser";
        public const string DownloadDirNotAbsolute = "downloadDirNotAbsolute";
        public const string SeedDaysInvalid = "seedDaysInvalid";
        public const string RatioInvalid = "ratioInvalid";
        public const string ThresholdRequired = "thresholdRequired";
        public const string CategoryIdNotUnique = "categoryIdNotUnique";
        public const string CategoryNameRequired = "categoryNameRequired";
        public const string MinFileSizeNegative = "minFileSizeNegative";
        public const string DestinationInsideDownloads = "destinationInsideDownloads";
        public const string DestinationContainsDownloads = "destinationContainsDownloads";
        public const string PatternNotCompiled = "patternNotCompiled";
        public const string GroupNameInvalid = "groupNameInvalid";
        public const string UnknownToken = "unknownToken";
        public const string MalformedToken = "malformedToken";
        public const string RuleIdNotUnique = "ruleIdNotUnique";
        public const string RuleNameRequired = "ruleNameRequired";
        public const string RuleCategoryMissing = "ruleCategoryMissing";
        public const string ConditionRequired = "conditionRequired";
        public const string RulePatternInvalid = "rulePatternInvalid";
        public const string ExtensionShareRange = "extensionShareRange";
        public const string MaxFilesMin = "maxFilesMin";
        public const string MaxFilesNeedsExtensions = "maxFilesNeedsExtensions";

        public const string TransmissionVersion = "transmissionVersion";
        public const string TransmissionInvalidResponse = "transmissionInvalidResponse";
        public const string TransmissionRejected = "transmissionRejected";
        public const string TransmissionUnauthorized = "transmissionUnauthorized";
        public const string TransmissionForbidden = "transmissionForbidden";
        public const string TransmissionHttpStatus = "transmissionHttpStatus";
        public const string TransmissionUnavailable = "transmissionUnavailable";
        public const string TransmissionSessionRejected = "transmissionSessionRejected";
        public const string TransmissionUrlNotSet = "transmissionUrlNotSet";

        public const string NotRegularFile = "notRegularFile";
        public const string SymbolicLink = "symbolicLink";
        public const string OutsideLibrary = "outsideLibrary";
        public const string DownloadDirNotFound = "downloadDirNotFound";
        public const string DestinationDirNotFound = "destinationDirNotFound";
        public const string DestinationNotWritable = "destinationNotWritable";
        public const string NoFilesForHardlinkCheck = "noFilesForHardlinkCheck";
        public const string CrossDevice = "crossDevice";
        public const string HardlinkCheckFailed = "hardlinkCheckFailed";
    }
}
