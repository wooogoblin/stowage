const groupMatcher = /\(\?<([A-Za-z][A-Za-z0-9]*)>/g;

export function extractGroupNames(pattern: string): string[] {
    return [...new Set([...pattern.matchAll(groupMatcher)].map(match => match[1]))];
}
