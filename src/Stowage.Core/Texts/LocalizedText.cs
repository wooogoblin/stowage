using System.Text.Json;

namespace Stowage.Core.Texts {
    public sealed record LocalizedText(
        string Code,
        IReadOnlyDictionary<string, string> Args,
        IReadOnlyDictionary<string, LocalizedText> Nested) {
        static readonly IReadOnlyDictionary<string, LocalizedText> NoNested = new Dictionary<string, LocalizedText>();

        public LocalizedText(string code, IReadOnlyDictionary<string, string> args)
            : this(code, args, NoNested) {
        }

        public LocalizedText(string code, params (string Name, string Value)[] args)
            : this(code, args.ToDictionary(a => a.Name, a => a.Value), NoNested) {
        }

        public LocalizedText With(string name, LocalizedText nested) {
            return this with { Nested = new Dictionary<string, LocalizedText>(Nested) { [name] = nested } };
        }

        public bool Equals(LocalizedText? other) {
            return other is not null
                && Code == other.Code
                && Args.Count == other.Args.Count
                && Args.All(a => other.Args.TryGetValue(a.Key, out string? value) && value == a.Value)
                && Nested.Count == other.Nested.Count
                && Nested.All(n => other.Nested.TryGetValue(n.Key, out LocalizedText? text) && n.Value.Equals(text));
        }

        public override int GetHashCode() {
            return HashCode.Combine(Code, Args.Count, Nested.Count);
        }

        public override string ToString() {
            return Nested.Count == 0
                ? $"{Code} {JsonSerializer.Serialize(Args)}"
                : $"{Code} {JsonSerializer.Serialize(Args)} {{{string.Join(", ", Nested.Select(n => $"{n.Key}: {n.Value}"))}}}";
        }
    }
}
