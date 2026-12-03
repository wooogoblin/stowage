using Stowage.Core.Settings;

namespace Stowage.Core.Tests.Fakes {
    public class InMemorySettingsRepository(StowageSettings initial) : ISettingsRepository {
        public StowageSettings Current { get; private set; } = initial;

        public Task<StowageSettings> GetAsync(CancellationToken cancellationToken) {
            return Task.FromResult(Current);
        }

        public Task<StowageSettings> SaveAsync(StowageSettings settings, CancellationToken cancellationToken) {
            if(settings.Revision != Current.Revision) {
                throw new SettingsConflictException();
            }

            Current = settings with { Revision = settings.Revision + 1 };
            return Task.FromResult(Current);
        }
    }
}
