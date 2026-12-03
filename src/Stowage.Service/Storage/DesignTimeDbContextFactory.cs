using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Stowage.Service.Storage {
    public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<StowageDbContext> {
        public StowageDbContext CreateDbContext(string[] args) {
            DbContextOptions<StowageDbContext> options = new DbContextOptionsBuilder<StowageDbContext>()
                .UseSqlite("Data Source=design.db")
                .Options;
            return new StowageDbContext(options);
        }
    }
}
