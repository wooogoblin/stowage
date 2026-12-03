namespace Stowage.Core.Placements {
    public static class PlacementTexts {
        public static readonly IReadOnlyDictionary<PlacementCommandKind, string> CommandLabels =
            new Dictionary<PlacementCommandKind, string> {
                [PlacementCommandKind.Approve] = "Разложить",
                [PlacementCommandKind.AssignCategory] = "Выбрать категорию",
                [PlacementCommandKind.Retry] = "Повторить",
                [PlacementCommandKind.Ignore] = "Игнорировать",
                [PlacementCommandKind.Rollback] = "Откатить"
            };

        public static readonly IReadOnlyDictionary<PlacementStatus, string> StatusLabels =
            new Dictionary<PlacementStatus, string> {
                [PlacementStatus.Unclassified] = "Нужен разбор",
                [PlacementStatus.Planned] = "Ждёт подтверждения",
                [PlacementStatus.Applying] = "Раскладывается",
                [PlacementStatus.Done] = "Разложено",
                [PlacementStatus.Failed] = "Ошибка",
                [PlacementStatus.Ignored] = "Пропущено",
                [PlacementStatus.RollingBack] = "Откатывается",
                [PlacementStatus.RolledBack] = "Откачено",
                [PlacementStatus.CleaningSource] = "Удаляется раздача"
            };
    }
}
