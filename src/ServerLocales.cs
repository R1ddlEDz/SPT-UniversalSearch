using System.Text.Json;

namespace SPT.UniversalSearch;

// Read-only requests; the caller supplies SPT's existing authenticated transport.
// No separate HttpClient, endpoint setting, profile access or credential handling.
public static class ServerLocales
{
    public const string EnglishRoute = "/client/locale/en";
    public const string ChineseRoute = "/client/locale/ch";
    public static async Task<SearchIndex> LoadAsync(
        Func<string,Task<string>> request,
        Func<string,string> convert,
        IReadOnlyDictionary<string,string[]>? custom = null)
    {
        // Sequential to avoid racing startup and the native transport.
        var en = Parse(await request(EnglishRoute).ConfigureAwait(false));
        var ch = Parse(await request(ChineseRoute).ConfigureAwait(false));
        var result = SearchIndex.Build(en,ch,convert,custom);
        if(result.ItemCount == 0) throw new InvalidDataException("Server locale index empty.");
        return result;
    }

    public static Dictionary<string,string> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if(root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Locale response is not an object.");
        // SPT can wrap the map in { err, errmsg, data }.
        if(root.TryGetProperty("err",out var err) &&
           (err.ValueKind != JsonValueKind.Number || !err.TryGetInt32(out var code) || code != 0))
            throw new InvalidDataException("Server locale response reported an error.");
        if(root.TryGetProperty("data",out var data)) root = data;
        if(root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Locale response contains no map.");
        var map = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var p in root.EnumerateObject())
        {
            // Only the fields needed for the item search index are kept.
            if(p.Value.ValueKind == JsonValueKind.String &&
               (p.Name.EndsWith(" Name",StringComparison.Ordinal) ||
                p.Name.EndsWith(" ShortName",StringComparison.Ordinal)))
                map[p.Name] = p.Value.GetString() ?? "";
        }
        if(map.Count == 0) throw new InvalidDataException("No item-name fields in server locale response.");
        return map;
    }
}
