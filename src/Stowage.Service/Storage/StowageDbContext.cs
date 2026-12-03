using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Texts;

namespace Stowage.Service.Storage {
    public class StowageDbContext(DbContextOptions<StowageDbContext> options) : DbContext(options) {
        public DbSet<SettingsRecord> Settings => Set<SettingsRecord>();
        public DbSet<Placement> Placements => Set<Placement>();
        public DbSet<PlacementFile> PlacementFiles => Set<PlacementFile>();
        public DbSet<JournalEntry> Journal => Set<JournalEntry>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) {
            configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
            configurationBuilder.Properties<DateTime>().HaveConversion<DateTimeToBinaryConverter>();
            configurationBuilder.Properties<Enum>().HaveConversion<string>();
            configurationBuilder.Properties<LocalizedText>().HaveConversion<LocalizedTextConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder) {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(StowageDbContext).Assembly);
        }
    }
}
