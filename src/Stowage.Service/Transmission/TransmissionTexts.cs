namespace Stowage.Service.Transmission {
    public static class TransmissionTexts {
        public const string InvalidResponse = "Transmission вернул некорректный ответ.";
        public const string RejectedFormat = "Transmission отклонил запрос: {0}";
        public const string UnauthorizedText = "Transmission вернул HTTP 401. Проверьте логин и пароль RPC.";
        public const string ForbiddenText = "Transmission вернул HTTP 403. Проверьте rpc-whitelist.";
        public const string HttpStatusFormat = "Transmission вернул HTTP {0}.";
        public const string UnavailableFormat = "Transmission недоступен: {0}";
        public const string SessionRejectedText = "Transmission не принял идентификатор сессии.";
        public const string UrlNotSetText = "Адрес Transmission не указан. Укажите его в «Настройки → Transmission».";
    }
}
