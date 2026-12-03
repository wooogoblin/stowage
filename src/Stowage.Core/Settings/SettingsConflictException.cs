namespace Stowage.Core.Settings {
    public class SettingsConflictException() : Exception("Настройки изменились в другой вкладке.") {
    }
}
