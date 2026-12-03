using System.Reflection;

namespace Stowage.Service {
    public static class AppVersion {
        public static readonly string Current = Read();

        static string Read() {
            string? version = typeof(AppVersion).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;
            return string.IsNullOrWhiteSpace(version) ? "dev" : version;
        }
    }
}
