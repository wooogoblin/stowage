using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Stowage.Core.Journal;

namespace Stowage.Service.Storage {
    public class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry> {
        public void Configure(EntityTypeBuilder<JournalEntry> builder) {
            builder.ToTable("Journal");
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();
            builder.HasIndex(e => e.Time);
            builder.HasIndex(e => e.PlacementId);
        }
    }
}
