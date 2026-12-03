namespace Stowage.Core.Journal {
    public record JournalFilter(Guid? PlacementId, JournalLevel? MinLevel, string? Search, int Limit);
}
