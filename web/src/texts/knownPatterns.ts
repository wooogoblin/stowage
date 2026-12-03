import type { MessageSchema } from "../i18n/en";

export const episodePattern =
    String.raw`(?i)(?<title>.*?)[ ._\-]*(?<![\p{L}\p{N}])(?:S(?<season>[0-9]{1,3})(?:[ ._\-]*E[0-9]{1,4})*` +
    String.raw`|(?:Season|Сезон)[ ._\-]+(?<season>[0-9]{1,3})|(?<season>[0-9]{1,2})x[0-9]{2,3})(?![\p{L}\p{N}])`;

export const bluRayPattern = String.raw`(^|/)BDMV/STREAM/`;

export const knownPatternKeys: Record<string, keyof MessageSchema["knownPattern"]> = {
    [episodePattern]: "episode",
    [bluRayPattern]: "bluRay",
};
