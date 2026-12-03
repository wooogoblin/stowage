namespace Stowage.Core.Settings {
    public interface ISettingsRepository {
        Task<StowageSettings> GetAsync(CancellationToken cancellationToken);
        Task<StowageSettings> SaveAsync(StowageSettings settings, CancellationToken cancellationToken);
    }
}
