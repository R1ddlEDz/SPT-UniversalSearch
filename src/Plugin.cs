using System.Reflection;
using System.Text.Json;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace SPT.UniversalSearch;

[BepInPlugin(Guid, "SPT Universal Search", "0.3.2")]
public sealed class Plugin : BasePlugin
{
    private const string Guid = "com.riddle.spt.universalsearch";
    private static SearchIndex? _index;
    private static ManualLogSource? _log;
    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<bool>? _diagnostic;
    private static ConfigEntry<bool>? _useServer;
    private static ConfigEntry<bool>? _shortSearch;
    private static ConfigEntry<bool>? _surfaceDiagnostics;
    private static ConfigEntry<bool>? _expandShortSearch;
    private static ConfigEntry<bool>? _stashSearch, _hideoutSearch;
    private static ConfigEntry<string>? _hideoutLocale;
    private static Harmony? _harmony;
    [ThreadStatic] private static bool _evaluatingAlias;
    private static int _successfulAliases;
    private static int _reportedError;
    private static int _observedScorer;

    public override void Load()
    {
        _log = Log;
        _enabled = Config.Bind("General","Enabled",true,"Enable additional Chinese and English item-name matching.");
        _diagnostic = Config.Bind("General","DiagnosticLogging",true,"Log the first few successful alias matches to verify the alpha.");
        _useServer = Config.Bind("General","UseConnectedServer",true,"Read English and Chinese item names from the connected SPT server; use local files as fallback.");
        _shortSearch = Config.Bind("General","AllowTwoCharacterSearch",true,"Experimental: enable two-Han-character item search in browse panel. Restart after changing.");
        _surfaceDiagnostics = Config.Bind("General","SurfaceDiagnostics",true,"Alpha: correlate search input with the native query/scorer; restart to install probes. Logs contain no query or item names.");
        _expandShortSearch = Config.Bind("General","ExpandShortSearch",true,"Experimental: allow two-Han substring fallback for indexed candidates when the native scorer receives an unpadded query outside browse. Does not bypass other UI thresholds.");
        _stashSearch = Config.Bind("General","StashSearch",true,"Extend the native stash template search list (experimental).");
        _hideoutSearch = Config.Bind("General","HideoutSearch",true,"Adapt unambiguous hideout production queries (experimental).");
        _hideoutLocale = Config.Bind("General","HideoutNativeLocale","ch","Native game language for hideout query adapter: ch or en. Match this to the display language.");
        try
        {
            var folder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location)
                         ?? Path.Combine(Paths.PluginPath,"UniversalSearch");
            var customPath = Path.Combine(folder,"aliases.json");
            var custom = File.Exists(customPath) ? JsonSerializer.Deserialize<Dictionary<string,string[]>>(File.ReadAllText(customPath)) : null;
            if (ChineseConverter.Traditional("弹匣") != "彈匣")
                throw new InvalidDataException("Embedded Traditional Chinese conversion probe failed.");

            // Install the known scorer patch on the plugin loading thread.
            // A complete immutable index is published atomically later.
            var locales = LocaleLocator.Find(Paths.GameRootPath);
            if (locales != null)
            {
                try
                {
                    var local = SearchIndex.Build(SearchIndex.ReadLocale(Path.Combine(locales,"en.json")),
                        SearchIndex.ReadLocale(Path.Combine(locales,"ch.json")),ChineseConverter.Traditional,custom);
                    if (local.ItemCount > 0)
                    {
                        Volatile.Write(ref _index,local);
                        Log.LogInfo($"Universal Search: local index ready ({local.ItemCount} IDs).");
                    }
                }
                catch (Exception ex) { Log.LogWarning("Universal Search: local index unavailable: " + ex.GetType().Name); }
            }
            var method = AccessTools.Method(typeof(global::SearchQuery),"MatchScore",new[]{typeof(string)});
            if (method == null || method.IsStatic || method.ReturnType != typeof(int))
            {
                Log.LogWarning("Universal Search not patched: MatchScore signature changed.");
                return;
            }
            _harmony = new Harmony(Guid);
            var postfix = typeof(Plugin).GetMethod(nameof(ScorePostfix),BindingFlags.Static|BindingFlags.NonPublic)
                          ?? throw new MissingMethodException(nameof(ScorePostfix));
            _harmony.Patch(method,postfix:new HarmonyMethod(postfix));
            Log.LogInfo("Universal Search 0.3.2: MatchScore patch installed.");
            ShortSearch.Install(_harmony,Log,_enabled,_shortSearch,()=>Volatile.Read(ref _index)!=null);
            try { SurfaceDiagnostics.Install(_harmony,Log,_surfaceDiagnostics); }
            catch(Exception ex) { Log.LogWarning("Universal Search surface: probes unavailable ("+ex.GetBaseException().GetType().Name+")."); }
            try { IndependentSearch.Install(_harmony,Log,()=>Volatile.Read(ref _index),_enabled,_stashSearch,_hideoutSearch,_hideoutLocale); }
            catch(Exception ex) { Log.LogWarning("Universal Search: independent adapters unavailable ("+ex.GetBaseException().GetType().Name+")."); }
            if (_useServer.Value && _enabled.Value)
                _ = Task.Run(() => LoadConnectedServerAsync(custom));
            else if (Volatile.Read(ref _index) == null)
                Log.LogWarning("Universal Search: server source disabled and no local locale pair; vanilla search preserved.");
            Log.LogInfo("Universal Search: embedded OpenCC dictionary conversion ready.");
        }
        catch(Exception ex)
        {
            Log.LogWarning("Universal Search initialization failed; leaving vanilla search active: " + ex);
        }
    }

    private static async Task LoadConnectedServerAsync(IReadOnlyDictionary<string,string[]>? custom)
    {
        // Resolve the public method confirmed in SPT 5.0.1 SPTushonka.Common.dll.
        // Do not load arbitrary files or perform independent HTTP requests.
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var handler = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("SPTushonka.Common.Http.RequestHandler",false))
                    .FirstOrDefault(t => t != null)
                    ?? Type.GetType("SPTushonka.Common.Http.RequestHandler, SPTushonka.Common",false);
                var method = handler?.GetMethod("GetJsonAsync",BindingFlags.Public|BindingFlags.Static,
                    null,new[]{typeof(string)},null);
                if (method == null || method.ReturnType != typeof(Task<string>))
                    throw new MissingMethodException("SPT RequestHandler.GetJsonAsync(string)");
                Task<string> Request(string route) =>
                    (Task<string>)(method.Invoke(null,new object[]{route})
                        ?? throw new InvalidOperationException("SPT transport returned no task."));
                var request = ServerLocales.LoadAsync(Request,ChineseConverter.Traditional,custom);
                // The underlying SPT transport owns its own timeout and retries.
                // Never launch overlapping fetches or change HTTP/TLS policy.
                var index = await request.ConfigureAwait(false);
                Volatile.Write(ref _index,index);
                _log?.LogInfo($"Universal Search: connected server index ready ({index.ItemCount} IDs, {index.KeyCount} keys).");
                return;
            }
            catch(Exception ex)
            {
                _log?.LogWarning($"Universal Search: server locale attempt {attempt}/3 failed ({ex.GetBaseException().GetType().Name}).");
                if(attempt < 3) await Task.Delay(TimeSpan.FromSeconds(attempt * 5)).ConfigureAwait(false);
            }
        }
        _log?.LogWarning(Volatile.Read(ref _index) != null
            ? "Universal Search: retaining local search index."
            : "Universal Search: no locale index available; vanilla search preserved.");
    }

    // MatchScore is present in SPT 5.0.1 CommonExtensions.dll. Keep the game's
    // result and only raise it when a synonym matches the very same native scorer.
    // The candidate string is never replaced in game data or displayed in UI.
    private static void ScorePostfix(global::SearchQuery __instance, string __0, ref int __result)
    {
        var index = Volatile.Read(ref _index);
        if (_evaluatingAlias || _enabled?.Value != true || index == null ||
            __instance == null || string.IsNullOrWhiteSpace(__0)) return;
        if (_diagnostic?.Value == true && Interlocked.Exchange(ref _observedScorer,1)==0)
            _log?.LogInfo("Universal Search: native search scorer observed.");
        SurfaceDiagnostics.ObserveScore(__instance,"scorer-reached");
        bool shortQuery = ShortSearch.TryGetActiveQuery(__instance,out string query,out bool encoded);
        // Preserve original native positive scores, except if a marker reached native scoring.
        if (__result > 0 && !encoded) return;
        var original = __result;
        try
        {
            _evaluatingAlias = true;
            if (!shortQuery && _expandShortSearch?.Value == true && _shortSearch?.Value == true &&
                index.IsIndexedCandidate(__0) && ShortSearch.TryGetPlainTwoHan(__instance,out var plain))
            {
                query = plain;
                shortQuery = true;
            }
            // When Create was bypassed, construct the original native query and
            // reuse its scoring; the recursion guard leaves its native result intact.
            var scorer = encoded ? global::SearchQuery.Create(query) : __instance;
            if (encoded) __result = scorer.MatchScore(__0);
            bool substringMatch = shortQuery && __0.Contains(query,StringComparison.Ordinal);
            foreach (var alias in index.Alternatives(__0))
            {
                if (string.Equals(alias,__0,StringComparison.OrdinalIgnoreCase)) continue;
                int score = scorer.MatchScore(alias);
                if (shortQuery && alias.Contains(query,StringComparison.Ordinal)) substringMatch = true;
                if (score > __result) __result = score;
            }
            // Native score is preferred; if the native scorer itself rejects two
            // Han characters, a literal substring of the same item is a minimal hit.
            if (__result <= 0 && substringMatch)
            {
                __result = 1;
                ShortSearch.ReportFallback();
            }
            if (__result > original)
            {
                SurfaceDiagnostics.ObserveScore(__instance,"improved-score");
                if (_diagnostic?.Value == true && Interlocked.Increment(ref _successfulAliases) <= 8)
                    _log?.LogInfo("Universal Search: alias matched an indexed candidate.");
            }
        }
        catch(Exception ex)
        {
            __result = original;
            if (Interlocked.Exchange(ref _reportedError,1)==0)
                _log?.LogWarning("Universal Search alias match failed; original score preserved: "+ex.Message);
        }
        finally { _evaluatingAlias = false; }
    }
}
