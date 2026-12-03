namespace Stowage.Core.Torrents {
    public record TorrentSnapshot(IReadOnlyList<TorrentDto> Torrents, IReadOnlyList<int> UnreadableIds);
}
