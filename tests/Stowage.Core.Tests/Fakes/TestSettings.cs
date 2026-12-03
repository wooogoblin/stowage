using Stowage.Core.Settings;

namespace Stowage.Core.Tests.Fakes {
    public static class TestSettings {
        public static StowageSettings Create(ProcessingMode mode) {
            StowageSettings defaults = DefaultSettingsBuilder.Build();
            return defaults with {
                Transmission = new TransmissionConnection("http://192.168.1.47:9091/transmission/rpc", "media", "s3cret"),
                Mode = mode,
                PathMapping = new PathMapping("/downloads", "VIDEO/Downloads"),
                Categories = defaults.Categories.Select(c => c with { Destination = DestinationOf(c.Name) }).ToList()
            };
        }

        public static Category Category(StowageSettings settings, string name) {
            return settings.Categories.Single(c => c.Name == name);
        }

        public static StowageSettings WithCategory(StowageSettings settings, string name, Func<Category, Category> change) {
            return settings with {
                Categories = settings.Categories.Select(c => c.Name == name ? change(c) : c).ToList()
            };
        }

        static string DestinationOf(string name) {
            return name switch {
                "Сериалы" => "VIDEO/Series",
                "Фильмы" => "VIDEO/Movies",
                "Музыка" => "MUSIC",
                _ => "BOOKS"
            };
        }
    }
}
