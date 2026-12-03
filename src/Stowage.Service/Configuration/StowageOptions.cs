namespace Stowage.Service.Configuration {
    public class StowageOptions {
        public string DataRoot { get; set; } = "/data";
        public string StateDir { get; set; } = "/state";
        public string AdminPassword { get; set; } = "";
        public string DirectoryMode { get; set; } = "775";
        public string FileMode { get; set; } = "664";
    }
}
