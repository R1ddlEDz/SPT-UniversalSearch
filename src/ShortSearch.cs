using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SPT.UniversalSearch;

// Only adapt two-Han-character queries inside BrowseCategoriesPanel.Filter.
// Do not change the game's global search threshold or the visible input box.
internal static class ShortSearch
{
    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<bool>? _shortEnabled;
    private static ManualLogSource? _log;
    private static Func<bool>? _indexReady;
    private static MethodInfo? _textGetter;
    private static string? _activeQuery;
    private static int _forwardReported, _decodeReported, _scoreReported, _fallbackReported, _errorReported;

    private static bool Enabled => _enabled?.Value == true && _shortEnabled?.Value == true;

    public static void Install(Harmony harmony, ManualLogSource log,
        ConfigEntry<bool> enabled, ConfigEntry<bool> shortEnabled, Func<bool> indexReady)
    {
        _log = log;
        _enabled = enabled;
        _shortEnabled = shortEnabled;
        _indexReady = indexReady;
        if (!Enabled) { log.LogInfo("Universal Search: two-character search disabled."); return; }
        try
        {
            _textGetter = AccessTools.Method(typeof(global::SearchQuery),"get__text",Type.EmptyTypes);
            if (_textGetter == null || _textGetter.IsStatic || _textGetter.ReturnType != typeof(string))
                throw new MissingMethodException("SearchQuery text getter");
            var panel = Type.GetType("EFT.UI.BrowseCategoriesPanel, Assembly-CSharp",false)
                        ?? AccessTools.TypeByName("EFT.UI.BrowseCategoriesPanel");
            if (panel == null) throw new MissingMemberException("BrowseCategoriesPanel");
            var filter = AccessTools.Method(panel,"Filter",new[]{typeof(string)});
            var create = AccessTools.Method(typeof(global::SearchQuery),"Create",new[]{typeof(string)});
            if (filter == null || filter.IsStatic ||
                create == null || !create.IsStatic || create.ReturnType != typeof(global::SearchQuery))
                throw new MissingMethodException("Browse Filter / SearchQuery.Create / text getter");
            const BindingFlags hooks = BindingFlags.Static|BindingFlags.NonPublic;
            // Install decoder first: if it cannot be hooked, never adapt Filter.
            harmony.Patch(create,prefix:new HarmonyMethod(typeof(ShortSearch).GetMethod(nameof(BeforeCreate),hooks)!));
            harmony.Patch(filter,prefix:new HarmonyMethod(typeof(ShortSearch).GetMethod(nameof(BeforeFilter),hooks)!));
            log.LogInfo("Universal Search: two-Han-character Filter and Create hooks installed.");
        }
        catch(Exception ex)
        {
            log.LogWarning("Universal Search: short search unavailable ("+ex.GetBaseException().GetType().Name+"); existing multilingual search stays active.");
        }
    }

    private static void BeforeFilter(ref string __0)
    {
        Volatile.Write(ref _activeQuery,null);
        if (!Enabled || _indexReady?.Invoke()!=true || !ShortQuery.IsTwoHan(__0)) return;
        Volatile.Write(ref _activeQuery,__0);
        __0 = ShortQuery.Forward(__0);
        if (Interlocked.Exchange(ref _forwardReported,1)==0)
            _log?.LogInfo("Universal Search: two-Han query forwarded through browse Filter.");
    }

    private static void BeforeCreate(ref string __0)
    {
        if (!ShortQuery.TryDecode(__0,out var original)) return;
        __0 = original;
        if (Interlocked.Exchange(ref _decodeReported,1)==0)
            _log?.LogInfo("Universal Search: short query restored at SearchQuery.Create.");
    }

    // If the native Create path bypasses its hook, recover the original query
    // when the native scorer receives the marker. Also observe plain short queries.
    public static bool TryGetActiveQuery(global::SearchQuery instance, out string query, out bool encoded)
    {
        query = ""; encoded = false;
        var active = Volatile.Read(ref _activeQuery);
        if (!Enabled || active == null || _textGetter == null) return false;
        try
        {
            var text = _textGetter.Invoke(instance,null) as string;
            encoded = ShortQuery.TryDecode(text,out var decoded);
            var original = encoded ? decoded : text;
            if (!string.Equals(original,active,StringComparison.Ordinal)) { encoded = false; return false; }
            query = active;
            if (Interlocked.Exchange(ref _scoreReported,1)==0)
                _log?.LogInfo("Universal Search: two-Han query reached MatchScore.");
            return true;
        }
        catch(Exception ex)
        {
            encoded = false;
            if (Interlocked.Exchange(ref _errorReported,1)==0)
                _log?.LogWarning("Universal Search: short query inspection failed ("+ex.GetBaseException().GetType().Name+").");
            return false;
        }
    }

    public static bool TryGetPlainTwoHan(global::SearchQuery instance,out string query)
    {
        query = "";
        if (!Enabled || _textGetter == null) return false;
        try
        {
            var text = _textGetter.Invoke(instance,null) as string;
            if (!ShortQuery.IsTwoHan(text)) return false;
            query = text!;
            return true;
        }
        catch { return false; }
    }

    public static void ReportFallback()
    {
        if (Interlocked.Exchange(ref _fallbackReported,1)==0)
            _log?.LogInfo("Universal Search: two-Han substring fallback matched.");
    }
}
