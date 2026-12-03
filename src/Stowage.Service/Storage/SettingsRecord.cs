namespace Stowage.Service.Storage {
    public class SettingsRecord {
        public int Id { get; set; }
        public int Revision { get; set; }
        public string Json { get; set; } = "";
    }
}
