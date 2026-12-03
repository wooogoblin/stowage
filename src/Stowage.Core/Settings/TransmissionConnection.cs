namespace Stowage.Core.Settings {
    public record TransmissionConnection(string Url, string User, string? Password) {
        public TransmissionConnection Resolve(string? savedPassword) {
            return this with {
                Url = Url == null ? Url! : TransmissionUrlNormalizer.Normalize(Url),
                Password = Password ?? savedPassword
            };
        }
    }
}
