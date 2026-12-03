using Microsoft.Extensions.Configuration;
using Stowage.Service.Configuration;

namespace Stowage.Service.Tests.Configuration {
    [TestFixture]
    public class StowageOptionsConfiguratorTests {
        [Test]
        public void Configure_EnvironmentVariablesWithPrefix_FillsAllOptions_Test() {
            Dictionary<string, string> variables = new() {
                ["STOWAGE_DATA_ROOT"] = "/srv/shared",
                ["STOWAGE_STATE_DIR"] = "/srv/state",
                ["STOWAGE_ADMIN_PASSWORD"] = "correct horse",
                ["STOWAGE_DIRECTORY_MODE"] = "755",
                ["STOWAGE_FILE_MODE"] = "644"
            };
            foreach((string name, string value) in variables) {
                Environment.SetEnvironmentVariable(name, value);
            }

            try {
                IConfiguration configuration = new ConfigurationBuilder().AddEnvironmentVariables("STOWAGE_").Build();
                StowageOptions options = new();

                new StowageOptionsConfigurator(configuration).Configure(options);

                Assert.That(options.DataRoot, Is.EqualTo("/srv/shared"));
                Assert.That(options.StateDir, Is.EqualTo("/srv/state"));
                Assert.That(options.AdminPassword, Is.EqualTo("correct horse"));
                Assert.That(options.DirectoryMode, Is.EqualTo("755"));
                Assert.That(options.FileMode, Is.EqualTo("644"));
            } finally {
                foreach(string name in variables.Keys) {
                    Environment.SetEnvironmentVariable(name, null);
                }
            }
        }

        [Test]
        public void Configure_NothingSet_KeepsDefaults_Test() {
            IConfiguration configuration = new ConfigurationBuilder().Build();
            StowageOptions options = new();

            new StowageOptionsConfigurator(configuration).Configure(options);

            Assert.That(options.DataRoot, Is.EqualTo("/data"));
            Assert.That(options.StateDir, Is.EqualTo("/state"));
            Assert.That(options.DirectoryMode, Is.EqualTo("775"));
            Assert.That(options.FileMode, Is.EqualTo("664"));
        }
    }
}
