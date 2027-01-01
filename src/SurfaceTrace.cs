namespace SPT.UniversalSearch;

// Correlate a recent observed input with identical query text; not proof of a
// native call stack, especially if UI operations overlap. Never log the text.
internal sealed class SurfaceTrace
{
    private readonly object _gate = new();
    private readonly HashSet<(string Surface,string Kind,string Stage)> _reported = new();
    private string? _surface, _query;
    private long _started;
    private const long WindowMs = 5000;
    public static string Kind(string query) => ShortQuery.IsTwoHan(query) ? "two-Han"
        : SearchIndex.HasHan(query) ? "other-Han" : "non-Han";

    public string? Input(string surface,string? query,long now)
    {
        lock (_gate)
        {
            _surface = null; _query = null;
            if (string.IsNullOrWhiteSpace(query) || query.Length > 128 || query.Length < 2) return null;
            _surface = surface; _query = query; _started = now;
            return Report("input");
        }
    }

    public bool Pending(string stage,long now)
    {
        lock (_gate)
            return Current(now) && !_reported.Contains((_surface!,Kind(_query!),stage));
    }

    public string? Observe(string stage,string? query,long now)
    {
        lock (_gate)
        {
            if (ShortQuery.TryDecode(query,out var original)) query = original;
            return Current(now) && string.Equals(query,_query,StringComparison.Ordinal)
                ? Report(stage) : null;
        }
    }

    private bool Current(long now) => _surface != null && _query != null &&
        now >= _started && now - _started <= WindowMs;

    private string? Report(string stage)
    {
        var kind = Kind(_query!);
        return _reported.Add((_surface!,kind,stage)) ? $"{_surface} {kind}: {stage}" : null;
    }
}
