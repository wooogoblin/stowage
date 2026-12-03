using Microsoft.Extensions.Options;

namespace Stowage.Service.Configuration {
    public class StowageOptionsConfigurator(IConfiguration configuration) : IConfigureOptions<StowageOptions> {
        public void Configure(StowageOptions options) {
            options.DataRoot = configuration["DATA_ROOT"] ?? options.DataRoot;
            options.StateDir = configuration["STATE_DIR"] ?? options.StateDir;
            options.AdminPassword = configuration["ADMIN_PASSWORD"] ?? options.AdminPassword;
            options.DirectoryMode = configuration["DIRECTORY_MODE"] ?? options.DirectoryMode;
            options.FileMode = configuration["FILE_MODE"] ?? options.FileMode;
        }
    }
}
