using System.Text.Json;
using Stowage.Core.Torrents;

namespace Stowage.Service.Transmission {
    public static class TorrentDtoBuilder {
        public static TorrentDto Build(JsonElement element, TorrentFieldNames names) {
            long doneDate = element.GetProperty(names.DoneDate).GetInt64();
            TorrentStatus status = (TorrentStatus)element.GetProperty(names.Status).GetInt32();
            if(!Enum.IsDefined(status)) {
                throw new FormatException($"Неизвестный статус {status:D}");
            }

            JsonElement files = element.GetProperty(names.Files);
            JsonElement stats = element.GetProperty(names.FileStats);
            if(files.GetArrayLength() != stats.GetArrayLength()) {
                throw new FormatException("Число файлов и их состояний не совпадает");
            }

            List<TorrentFileDto> fileList = [];
            for(int index = 0; index < files.GetArrayLength(); index++) {
                JsonElement file = files[index];
                fileList.Add(new TorrentFileDto(
                    file.GetProperty("name").GetString() ?? throw new FormatException("Пустое имя файла"),
                    file.GetProperty("length").GetInt64(),
                    file.GetProperty(names.BytesCompleted).GetInt64(),
                    stats[index].GetProperty("wanted").GetBoolean()));
            }

            return new TorrentDto(
                element.GetProperty(names.Id).GetInt32(),
                element.GetProperty(names.HashString).GetString() ?? throw new FormatException("Пустой хеш"),
                element.GetProperty(names.Name).GetString() ?? throw new FormatException("Пустое имя"),
                element.GetProperty(names.DownloadDir).GetString() ?? throw new FormatException("Пустой каталог"),
                status,
                element.GetProperty(names.PercentDone).GetDouble(),
                element.GetProperty(names.MetadataPercentComplete).GetDouble(),
                DateTimeOffset.FromUnixTimeSeconds(element.GetProperty(names.AddedDate).GetInt64()),
                doneDate > 0 ? DateTimeOffset.FromUnixTimeSeconds(doneDate) : null,
                element.GetProperty(names.UploadRatio).GetDouble(),
                element.GetProperty(names.Labels).EnumerateArray().Select(l => l.GetString()!).ToList(),
                element.GetProperty(names.Trackers)
                    .EnumerateArray()
                    .Select(t => new Uri(t.GetProperty("announce").GetString()!).Host)
                    .ToList(),
                fileList);
        }
    }
}
