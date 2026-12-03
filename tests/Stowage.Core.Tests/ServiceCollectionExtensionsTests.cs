using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Stowage.Core.Execution;
using Stowage.Core.Facades;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests {
    [TestFixture]
    public class ServiceCollectionExtensionsTests {
        static ServiceProvider BuildProvider() {
            ServiceCollection services = new();
            services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
            services.AddSingleton<TimeProvider>(new FakeTimeProvider());
            services.AddSingleton(new Mock<ITransmissionClient>().Object);
            services.AddSingleton<ILibraryFileSystem>(new InMemoryLibraryFileSystem());
            services.AddSingleton<IPlacementRepository>(new InMemoryPlacementRepository());
            services.AddSingleton<IJournalRepository>(new InMemoryJournalRepository());
            services.AddSingleton<ISettingsRepository>(new InMemorySettingsRepository(DefaultSettingsBuilder.Build()));
            services.AddStowageCore();
            return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        }

        [TestCase(typeof(PlacementFacade))]
        [TestCase(typeof(SettingsFacade))]
        [TestCase(typeof(PreviewFacade))]
        [TestCase(typeof(DiagnosticsFacade))]
        [TestCase(typeof(JournalFacade))]
        [TestCase(typeof(StatusFacade))]
        [TestCase(typeof(ScanProcessor))]
        [TestCase(typeof(PlacementProcessor))]
        [TestCase(typeof(PlacementCommandProcessor))]
        [TestCase(typeof(PlacementExecutor))]
        public void AddStowageCore_ScopedService_IsResolvable_Test(Type serviceType) {
            using ServiceProvider provider = BuildProvider();
            using IServiceScope scope = provider.CreateScope();

            Assert.That(scope.ServiceProvider.GetRequiredService(serviceType), Is.InstanceOf(serviceType));
        }

        [Test]
        public void AddStowageCore_QueueAndScanState_AreSingletons_Test() {
            using ServiceProvider provider = BuildProvider();
            using IServiceScope first = provider.CreateScope();
            using IServiceScope second = provider.CreateScope();

            Assert.That(
                first.ServiceProvider.GetRequiredService<PlacementCommandQueue>(),
                Is.SameAs(second.ServiceProvider.GetRequiredService<PlacementCommandQueue>()));
            Assert.That(
                first.ServiceProvider.GetRequiredService<ScanState>(),
                Is.SameAs(second.ServiceProvider.GetRequiredService<ScanState>()));
        }

        [Test]
        public void AddStowageCore_Facades_AreScoped_Test() {
            using ServiceProvider provider = BuildProvider();
            using IServiceScope first = provider.CreateScope();
            using IServiceScope second = provider.CreateScope();

            Assert.That(
                first.ServiceProvider.GetRequiredService<ScanProcessor>(),
                Is.Not.SameAs(second.ServiceProvider.GetRequiredService<ScanProcessor>()));
            Assert.That(
                first.ServiceProvider.GetRequiredService<PlacementFacade>(),
                Is.SameAs(first.ServiceProvider.GetRequiredService<PlacementFacade>()));
        }
    }
}
