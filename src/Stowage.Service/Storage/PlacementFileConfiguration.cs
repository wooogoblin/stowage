using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Stowage.Core.Placements;

namespace Stowage.Service.Storage {
    public class PlacementFileConfiguration : IEntityTypeConfiguration<PlacementFile> {
        public void Configure(EntityTypeBuilder<PlacementFile> builder) {
            builder.ToTable("PlacementFiles");
            builder.HasKey(f => f.Id);
            builder.Property(f => f.Id).ValueGeneratedNever();
            builder.HasIndex(f => f.PlacementId);
            builder.OwnsOne(f => f.SourceFingerprint);
            builder.OwnsOne(f => f.ResultFingerprint);
        }
    }
}
