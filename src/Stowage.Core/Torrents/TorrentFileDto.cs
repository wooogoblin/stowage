namespace Stowage.Core.Torrents {
    public record TorrentFileDto(string Path, long Length, long BytesCompleted, bool Wanted);
}
