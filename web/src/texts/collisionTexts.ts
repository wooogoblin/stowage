import type { CollisionPolicy } from "@/api/types";

export const collisionTexts: Record<CollisionPolicy, string> = {
    Fail: "Остановиться с ошибкой",
    Skip: "Пропустить файл",
    AddSuffix: "Добавить номер к имени",
};
