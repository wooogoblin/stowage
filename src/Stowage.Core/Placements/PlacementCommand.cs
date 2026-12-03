namespace Stowage.Core.Placements {
    public record PlacementCommand(Guid PlacementId, PlacementCommandKind Kind, Guid? CategoryId);
}
