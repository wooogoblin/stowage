using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Stowage.Core;
using Stowage.Core.Settings;

namespace Stowage.Service.Storage {
    public class SettingsRepository(StowageDbContext context) : ISettingsRepository {
        const int SettingsId = 1;

        public async Task<StowageSettings> GetAsync(CancellationToken cancellationToken) {
            SettingsRecord? record = await context.Settings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == SettingsId, cancellationToken);
            if(record == null) {
                return DefaultSettingsBuilder.Build();
            }

            StowageSettings settings = JsonSerializer.Deserialize<StowageSettings>(record.Json, StowageJson.Options)!;
            return settings with { Revision = record.Revision };
        }

        public async Task<StowageSettings> SaveAsync(StowageSettings settings, CancellationToken cancellationToken) {
            int expected = settings.Revision;
            StowageSettings saved = settings with { Revision = expected + 1 };
            string json = JsonSerializer.Serialize(saved, StowageJson.Options);
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            int updated = await context.Settings
                .Where(s => s.Id == SettingsId && s.Revision == expected)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(s => s.Revision, saved.Revision).SetProperty(s => s.Json, json),
                    cancellationToken);
            if(updated == 0) {
                if(expected != 0 || await context.Settings.AnyAsync(s => s.Id == SettingsId, cancellationToken)) {
                    throw new SettingsConflictException();
                }

                context.Settings.Add(new SettingsRecord { Id = SettingsId, Revision = saved.Revision, Json = json });
                await context.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return saved;
        }
    }
}
