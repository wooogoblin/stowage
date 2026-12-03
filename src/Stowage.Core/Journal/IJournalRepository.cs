namespace Stowage.Core.Journal {
    public interface IJournalRepository {
        Task AddAsync(JournalEntry entry, CancellationToken cancellationToken);
        Task<IReadOnlyList<JournalEntry>> GetAsync(JournalFilter filter, CancellationToken cancellationToken);
        Task<int> DeleteBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken);
    }
}
