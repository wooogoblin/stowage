using Stowage.Core.Journal;

namespace Stowage.Core.Facades {
    public class JournalFacade(IJournalRepository journalRepository) {
        public Task<IReadOnlyList<JournalEntry>> GetAsync(JournalFilter filter, CancellationToken cancellationToken) {
            return journalRepository.GetAsync(filter, cancellationToken);
        }
    }
}
