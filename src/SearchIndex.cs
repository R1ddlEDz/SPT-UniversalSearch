using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SPT.UniversalSearch;

public sealed class SearchIndex
{
    private readonly Dictionary<string, string[]> _terms;
    private readonly Func<string,string> _toTraditional;
    public int KeyCount => _terms.Count;
    public int ItemCount { get; }

    private SearchIndex(Dictionary<string,string[]> terms, Func<string,string> convert, int itemCount)
    {
        _terms = terms;
        _toTraditional = convert;
        ItemCount = itemCount;
    }

    public static Dictionary<string,string> ReadLocale(string file)
    {
        // Ignore non-string entries instead of interpreting server data.
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions
        {
            AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip
        });
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Locale must be a JSON object: " + file);
        var d = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.String)
                d[p.Name] = p.Value.GetString() ?? "";
        return d;
    }

    public static SearchIndex Build(
        IReadOnlyDictionary<string,string> en,
        IReadOnlyDictionary<string,string> ch,
        Func<string,string> convert,
        IReadOnlyDictionary<string,string[]>? custom = null)
    {
        var intermediate = new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var ids = en.Keys.Concat(ch.Keys)
            .Where(k => k.EndsWith(" Name", StringComparison.Ordinal) || k.EndsWith(" ShortName", StringComparison.Ordinal))
            .Select(k => k[..k.LastIndexOf(' ')])
            .Where(IsObjectId).Distinct(StringComparer.Ordinal);
        int count = 0;
        foreach (var id in ids)
        {
            var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in new[] {id + " Name", id + " ShortName"})
            {
                if (en.TryGetValue(k, out var e)) Add(values,e);
                if (ch.TryGetValue(k, out var c))
                {
                    Add(values,c);
                    Add(values,convert(c));
                }
            }
            if (custom != null && custom.TryGetValue(id,out var extra))
                foreach (var val in extra) Add(values,val);
            if (values.Count == 0) continue;
            count++;
            // A shared display name may refer to several objects. Keep only common
            // aliases for ambiguous names to avoid leaking aliases between items.
            foreach (var candidate in values)
            {
                var key = Key(candidate);
                if (intermediate.TryGetValue(key,out var aliases)) aliases.IntersectWith(values);
                else intermediate[key] = new HashSet<string>(values,StringComparer.OrdinalIgnoreCase);
            }
        }
        var distinct = intermediate.ToDictionary(
            k => k.Key,
            k => k.Value.Where(v => !StringComparer.OrdinalIgnoreCase.Equals(Key(v),k.Key))
                .OrderBy(v => v,StringComparer.Ordinal).ToArray(),
            StringComparer.OrdinalIgnoreCase);
        return new SearchIndex(distinct,convert,count);
    }

    public IEnumerable<string> Alternatives(string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)) yield break;
        var key = Key(candidate);
        if (_terms.TryGetValue(key,out var values))
        {
            foreach (var val in values) yield return val;
            yield break;
        }
        // Non-indexed Chinese item names from third-party mods can still match
        // their standard traditional characters. No fabricated English labels.
        if (HasHan(candidate))
        {
            var translated = _toTraditional(candidate);
            if (!StringComparer.Ordinal.Equals(candidate,translated))
                yield return translated;
        }
    }

    public static bool HasHan(string s) => s.Any(c => c >= '\u3400' && c <= '\u9fff');

    private static bool IsObjectId(string s) => s.Length == 24 && s.All(Uri.IsHexDigit);
    private static void Add(HashSet<string> values,string? s)
    {
        if (!string.IsNullOrWhiteSpace(s)) values.Add(s.Trim());
    }
    private static string Key(string s)
    {
        // Do not strip significant punctuation from index keys. Native search
        // scoring decides whether punctuation and spacing may be ignored.
        return s.Trim().Normalize(NormalizationForm.FormKC);
    }
}
