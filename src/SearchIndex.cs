using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SPT.UniversalSearch;

public sealed class SearchIndex
{
    private readonly Dictionary<string, string[]> _terms;
    private readonly Func<string,string> _toTraditional;
    private readonly Dictionary<string,string[]> _byId;
    private readonly Dictionary<string,string[]> _chById;
    private readonly Dictionary<string,string[]> _enById;
    public int KeyCount => _terms.Count;
    public int ItemCount { get; }

    private SearchIndex(Dictionary<string,string[]> terms, Func<string,string> convert, int itemCount,
        Dictionary<string,string[]> byId, Dictionary<string,string[]> chById, Dictionary<string,string[]> enById)
    {
        _terms = terms;
        _toTraditional = convert;
        ItemCount = itemCount;
        _byId = byId; _chById = chById; _enById = enById;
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
        var byId = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        var chById = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        var enById = new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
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
            byId[id] = values.Select(Key).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            chById[id] = NativeNames(ch,id);
            enById[id] = NativeNames(en,id);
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
        return new SearchIndex(distinct,convert,count,byId,chById,enById);
    }

    private static string[] NativeNames(IReadOnlyDictionary<string,string> source,string id) =>
        new[]{id+" ShortName", id+" Name"}.Select(k => source.TryGetValue(k,out var v) ? v.Trim() : "")
            .Where(v => v.Length > 0).Select(Key).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static bool IsUsefulQuery(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return false;
        var q = query.Trim();
        return q.Length <= 128 && (q.Length >= 3 || ShortQuery.IsTwoHan(q));
    }

    // ID-based matching keeps unrelated items that share a display name separate.
    // Existing browse scorer is deliberately unchanged.
    public string[] MatchIds(string? query)
    {
        if (!IsUsefulQuery(query)) return Array.Empty<string>();
        var q = Key(query!);
        return _byId.Where(x => x.Value.Any(v => v.Contains(q,StringComparison.OrdinalIgnoreCase)))
            .Select(x => x.Key).ToArray();
    }

    // A single native query can be safely forwarded only if a common local
    // name fragment exists. Exact aliases are preferred for this adapter;
    // otherwise require an identical ID set under literal matching.
    public string? NativeQuery(string? query,string locale,IReadOnlySet<string>? scope = null)
    {
        if (!IsUsefulQuery(query)) return null;
        var q = Key(query!);
        var native = locale == "en" ? _enById : locale == "ch" ? _chById : null;
        if (native == null) return null;
        // A complete recipe scope is much smaller than the full item catalog.
        bool InScope(string id) => scope == null || scope.Contains(id);
        var eligible = _byId.Where(x => InScope(x.Key)).ToArray();
        var exact = eligible.Where(x => x.Value.Any(v => string.Equals(v,q,StringComparison.OrdinalIgnoreCase)))
            .Select(x => x.Key).ToArray();
        var expected = exact.Length > 0 ? exact : eligible.Where(x => x.Value.Any(v => v.Contains(q,StringComparison.OrdinalIgnoreCase)))
            .Select(x => x.Key).ToArray();
        if (expected.Length == 0 || expected.Length > 200) return null;
        var expectedSet = expected.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (expected.Any(id => !native.TryGetValue(id,out var names) || names.Length==0)) return null;
        bool SameIds(string term) => native.Where(x => InScope(x.Key) && x.Value.Any(v => v.Contains(term,StringComparison.OrdinalIgnoreCase)))
            .Select(x => x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(expectedSet);
        // A native query that already matches the intended IDs needs no change.
        if (SameIds(q)) return null;
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var value in native[expected[0]])
        {
            var name = value;
            if(name.Length>64) continue;
            candidates.Add(name);
            // Include common short fragments, but never scan arbitrary one-letter strings.
            for(int len=2; len<=name.Length; len++)
                for(int i=0;i+len<=name.Length;i++)
                {
                    var term=name.Substring(i,len);
                    if(IsUsefulQuery(term) && term==term.Trim()) candidates.Add(term);
                }
        }
        // Full names/short names and longer common fragments are safer than short guesses.
        int checkedTerms=0;
        foreach(var term in candidates.Where(IsUsefulQuery).OrderByDescending(t => t.Length).ThenBy(t => t,StringComparer.Ordinal))
        {
            if(!expected.All(id => native[id].Any(v => v.Contains(term,StringComparison.OrdinalIgnoreCase)))) continue;
            if(++checkedTerms>32) break;
            if(SameIds(term)) return term;
        }
        return null;
    }

    public bool IsIndexedCandidate(string candidate) => !string.IsNullOrWhiteSpace(candidate) && _terms.ContainsKey(Key(candidate));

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
