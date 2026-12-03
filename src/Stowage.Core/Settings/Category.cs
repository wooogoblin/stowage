namespace Stowage.Core.Settings {
    public record Category(
        Guid Id,
        string Name,
        string Destination,
        CategoryLayout Layout,
        string Template,
        string NamePattern,
        bool MatchEachFile,
        bool KeepSubfolders,
        NameMismatchPolicy NameMismatchPolicy,
        FileAction Action,
        CollisionPolicy CollisionPolicy,
        IReadOnlyList<string> IncludeExtensions,
        bool SkipExtras,
        int MinFileSizeMiB,
        CleanupPolicy? Cleanup);
}
