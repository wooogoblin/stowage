export interface ExtensionGroup {
    name: string;
    extensions: string[];
}

export const extensionGroups: ExtensionGroup[] = [
    {
        name: "видео",
        extensions: ["mkv", "mp4", "avi", "mov", "m4v", "webm", "m2ts", "ts", "mpg", "mpeg", "wmv"],
    },
    {
        name: "музыка",
        extensions: ["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"],
    },
    { name: "книги", extensions: ["epub", "fb2", "mobi", "azw3", "djvu", "pdf"] },
    {
        name: "установщики",
        extensions: ["exe", "msi", "msix", "dmg", "pkg", "deb", "rpm", "appimage"],
    },
    { name: "образы Switch", extensions: ["nsp", "nsz", "xci", "xcz"] },
];
