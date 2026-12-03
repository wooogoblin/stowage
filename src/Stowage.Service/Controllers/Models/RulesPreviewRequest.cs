using Stowage.Core.Settings;

namespace Stowage.Service.Controllers.Models {
    public record RulesPreviewRequest(IReadOnlyList<ClassificationRule> Rules);
}
