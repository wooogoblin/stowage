using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Stowage.Core.Torrents;
using Stowage.Service.Tests.Support;
using Stowage.Service.Workers;

namespace Stowage.Service.Tests.Api {
    public class StowageFactory(bool keepWorker = false) : WebApplicationFactory<Program> {
        readonly TempDirectory directory = new();

        public const string AdminPassword = "correct horse";

        public Mock<ITransmissionClient> Transmission { get; } = new();
        public string DataRoot => directory.Combine("data");
        public string StateDir => directory.Combine("state");
        string WebRoot => directory.Combine("wwwroot");

        protected override void ConfigureWebHost(IWebHostBuilder builder) {
            Directory.CreateDirectory(DataRoot);
            Directory.CreateDirectory(WebRoot);
            File.WriteAllText(Path.Combine(WebRoot, "index.html"), "<html><body>stowage-ui</body></html>");
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
            builder.UseWebRoot(WebRoot);
            builder.UseSetting("ADMIN_PASSWORD", AdminPassword);
            builder.UseSetting("DATA_ROOT", DataRoot);
            builder.UseSetting("STATE_DIR", StateDir);
            builder.ConfigureTestServices(services => {
                if(!keepWorker) {
                    services.RemoveImplementation<IHostedService>(typeof(StowageWorker));
                }

                services.RemoveAll<ITransmissionClient>();
                services.AddSingleton(Transmission.Object);
            });
        }

        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if(disposing) {
                directory.Dispose();
            }
        }

        public HttpClient CreateStowageClient(bool withCsrfHeader = true) {
            HttpClient client = CreateClient(new WebApplicationFactoryClientOptions {
                HandleCookies = true,
                AllowAutoRedirect = false
            });
            if(withCsrfHeader) {
                client.DefaultRequestHeaders.Add("X-Stowage-Request", "1");
            }

            return client;
        }
    }
}
