using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Stowage.Service.Storage;

namespace Stowage.Service.Tests.Support {
    public sealed class TestDatabase : IDisposable {
        readonly TempDirectory directory = new();

        public TestDatabase() {
            using StowageDbContext context = CreateContext();
            context.Database.Migrate();
        }

        public StowageDbContext CreateContext(params IInterceptor[] interceptors) {
            DbContextOptions<StowageDbContext> options = new DbContextOptionsBuilder<StowageDbContext>()
                .UseSqlite($"Data Source={directory.Combine("test.db")}")
                .AddInterceptors(interceptors)
                .Options;
            return new StowageDbContext(options);
        }

        public void Dispose() {
            directory.Dispose();
        }
    }
}
