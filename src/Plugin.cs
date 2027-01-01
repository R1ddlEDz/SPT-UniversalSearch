using System.Reflection;
using System.Text.Json;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace SPT.UniversalSearch;

[BepInPlugin(Guid, "SPT Universal Search", "0.1.2")]
public sealed class Plugin : BasePlugin
{
    private const string Guid = "com.riddle.spt.universalsearch";
    private static SearchIndex? _index;
    private static ManualLogSource? _log;
    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<bool>? _diagnostic;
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
        try
        {
            var folder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location)
                         ?? Path.Combine(Paths.PluginPath,"UniversalSearch");
            var locales = LocaleLocator.Find(Paths.GameRootPath);
            if (locales == null)
            {
                Log.LogWarning("Universal Search not patched: the local SPT installation contains no complete en.json/ch.json locale pair. Vanilla search remains active. No files were downloaded or copied.");
                return;
            }
            Log.LogInfo("Universal Search: reading original local SPT locales from " + locales);
            var customPath = Path.Combine(folder,"aliases.json");
            var custom = File.Exists(customPath) ? JsonSerializer.Deserialize<Dictionary<string,string[]>>(File.ReadAllText(customPath)) : null;
            if (ChineseConverter.Traditional("弹匣") != "彈匣")
                throw new InvalidDataException("Embedded Traditional Chinese conversion probe failed.");
            _index = SearchIndex.Build(SearchIndex.ReadLocale(Path.Combine(locales,"en.json")),
                SearchIndex.ReadLocale(Path.Combine(locales,"ch.json")),ChineseConverter.Traditional,custom);
            if (_index.ItemCount == 0) throw new InvalidDataException("Locale index is empty; refusing to patch.");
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
            Log.LogInfo($"Universal Search 0.1.2: index {_index.ItemCount} item/category IDs; {_index.KeyCount} display keys; MatchScore patch installed.");
            Log.LogInfo("Universal Search: embedded OpenCC dictionary conversion ready.");
        }
        catch(Exception ex)
        {
            Log.LogWarning("Universal Search initialization failed; leaving vanilla search active: " + ex);
        }
    }

    // MatchScore is present in SPT 5.0.1 CommonExtensions.dll. Keep the game's
    // result and only raise it when a synonym matches the very same native scorer.
    // The candidate string is never replaced in game data or displayed in UI.
    private static void ScorePostfix(global::SearchQuery __instance, string __0, ref int __result)
    {
        if (_evaluatingAlias || _enabled?.Value != true || _index == null ||
            __instance == null || string.IsNullOrWhiteSpace(__0)) return;
        if (_diagnostic?.Value == true && Interlocked.Exchange(ref _observedScorer,1)==0)
            _log?.LogInfo("Universal Search: native search scorer observed.");
        // Native positive matches already work; do not perturb their ranking.
        if (__result > 0) return;
        var original = __result;
        try
        {
            _evaluatingAlias = true;
            foreach (var alias in _index.Alternatives(__0))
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
