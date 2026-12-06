using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Stowage.Core;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;

namespace Stowage.Service.Storage {
    public class PlacementConfiguration : IEntityTypeConfiguration<Placement> {
        public void Configure(EntityTypeBuilder<Placement> builder) {
            builder.ToTable("Placements");
            builder.HasKey(p => p.Id);
            builder.Property(p => p.Id).ValueGeneratedNever();
            builder.HasIndex(p => new { p.TorrentHash, p.TorrentAddedAt }).IsUnique();
            builder.Property(p => p.TorrentPresent).HasDefaultValue(true).HasSentinel(true);
            builder.Property(p => p.PlannedCleanup)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, StowageJson.Options),
                    v => JsonSerializer.Deserialize<CleanupPolicy>(v, StowageJson.Options));
            builder.Property(p => p.SkippedFiles)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, StowageJson.Options),
                    v => JsonSerializer.Deserialize<List<SkippedFile>>(v, StowageJson.Options) ?? new List<SkippedFile>(),
                    new ValueComparer<List<SkippedFile>>(
                        (a, b) => a!.SequenceEqual(b!),
                        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
                        v => v.ToList()));
            builder.HasMany(p => p.Files)
                .WithOne()
                .HasForeignKey(f => f.PlacementId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
