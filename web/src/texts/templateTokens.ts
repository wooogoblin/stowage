export const templateTokens: { token: string; description: string }[] = [
    { token: "{name}", description: "имя раздачи" },
    { token: "{title}", description: "название из имени (до номера сезона)" },
    { token: "{season}", description: "номер сезона" },
];

export const customTokensNote =
    "Свои токены — из групп разбора имени; формат :00 дополняет число нулём.";
