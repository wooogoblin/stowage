using Stowage.Core.Texts;

namespace Stowage.Core.Settings {
    public class SettingsConflictException() : Exception(EnglishTexts.Format(ConflictText)) {
        public static readonly LocalizedText ConflictText = new(TextCodes.SettingsConflict);
    }
}
