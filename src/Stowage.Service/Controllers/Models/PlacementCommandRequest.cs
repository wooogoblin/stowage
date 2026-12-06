using Stowage.Core.Placements;

namespace Stowage.Service.Controllers.Models {
    public record PlacementCommandRequest(PlacementCommandKind Kind, Guid? CategoryId, Guid? PlanVersion);
}
