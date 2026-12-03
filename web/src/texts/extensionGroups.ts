import type { MessageSchema } from "@/i18n/en";

export interface ExtensionGroup {
    key: keyof MessageSchema["extensionGroup"];
    extensions: string[];
}

export const extensionGroups: ExtensionGroup[] = [
    {
        key: "video",
        extensions: ["mkv", "mp4", "avi", "mov", "m4v", "webm", "m2ts", "ts", "mpg", "mpeg", "wmv"],
    },
    {
        key: "music",
        extensions: ["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"],
    },
    { key: "books", extensions: ["epub", "fb2", "mobi", "azw3", "djvu", "pdf"] },
    {
        key: "installers",
        extensions: ["exe", "msi", "msix", "dmg", "pkg", "deb", "rpm", "appimage"],
    },
    { key: "switchImages", extensions: ["nsp", "nsz", "xci", "xcz"] },
];
