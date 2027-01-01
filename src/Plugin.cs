using System.Reflection;
using System.Text.Json;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace SPT.UniversalSearch;

[BepInPlugin(Guid, "SPT Universal Search", "0.2.0")]
public sealed class Plugin : BasePlugin
{
    private const string Guid = "com.riddle.spt.universalsearch";
    private static SearchIndex? _index;
    private static ManualLogSource? _log;
    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<bool>? _diagnostic;
    private static ConfigEntry<bool>? _useServer;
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
            Log.LogInfo("Universal Search 0.2.0: MatchScore patch installed.");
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
        // Native positive matches already work; do not perturb their ranking.
        if (__result > 0) return;
        var original = __result;
        try
        {
            _evaluatingAlias = true;
            foreach (var alias in index.Alternatives(__0))
            {
                if (string.Equals(alias,__0,StringComparison.OrdinalIgnoreCase)) continue;
                int score = __instance.MatchScore(alias);
                if (score > __result) __result = score;
            }
            if (__result > original && _diagnostic?.Value == true && Interlocked.Increment(ref _successfulAliases) <= 8)
                _log?.LogInfo("Universal Search: alias matched an indexed candidate.");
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
