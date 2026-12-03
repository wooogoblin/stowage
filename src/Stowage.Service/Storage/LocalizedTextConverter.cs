using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Stowage.Core.Texts;

namespace Stowage.Service.Storage {
    public class LocalizedTextConverter() : ValueConverter<LocalizedText, string>(
        text => LocalizedTextJson.Serialize(text),
        value => LocalizedTextJson.Parse(value)) {
    }
}
