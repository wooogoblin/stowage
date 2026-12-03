using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Stowage.Service.Storage {
    public class SettingsRecordConfiguration : IEntityTypeConfiguration<SettingsRecord> {
        public void Configure(EntityTypeBuilder<SettingsRecord> builder) {
            builder.ToTable("Settings");
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Id).ValueGeneratedNever();
        }
    }
}
