using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SPT.UniversalSearch;

// Explicit allowlist from the supplied SPT 5.0.1 interop metadata.
// All these prefixes are observation-only: no input/result/game-state mutation.
internal static class SurfaceDiagnostics
{
    private static readonly SurfaceTrace Trace = new();
    private static readonly Dictionary<MethodBase,string> Targets = new();
    private static ConfigEntry<bool>? _enabled;
    private static ManualLogSource? _log;
    private static MethodInfo? _getter;
    private static int _errorReported;

    public static void Install(Harmony harmony,ManualLogSource log,ConfigEntry<bool> enabled)
    {
        _enabled = enabled; _log = log;
        if (!enabled.Value) return;
        _getter = AccessTools.Method(typeof(global::SearchQuery),"get__text",Type.EmptyTypes);
        if (_getter?.ReturnType != typeof(string) || _getter.IsStatic) _getter = null;
        var prefix = typeof(SurfaceDiagnostics).GetMethod(nameof(OnInput),BindingFlags.NonPublic|BindingFlags.Static)!;
        foreach (var (type,name,surface) in new[]{
            ("EFT.UI.BrowseCategoriesPanel","_Awake_b__53_0","browse"),
            ("EFT.HandBook.HandbookCategoriesPanel","_Awake_b__2_0","handbook"),
            ("EFT.UI.StashSearchWindow","SearchTextChangeHandler","stash"),
            ("EFT.Hideout.ProductionPanel","Search","hideout-production")
        })
        {
            try
            {
                var t = Type.GetType(type+", Assembly-CSharp",false) ?? AccessTools.TypeByName(type);
                var method = t?.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly,
                    null,new[]{typeof(string)},null);
                if (method == null || method.ReturnType != typeof(void) || method.IsGenericMethod)
                    throw new MissingMethodException(type,name);
                Targets[method] = surface;
                harmony.Patch(method,prefix:new HarmonyMethod(prefix));
                log.LogInfo($"Universal Search surface: {surface} input probe installed.");
            }
            catch(Exception ex) { log.LogWarning($"Universal Search surface: {surface} probe unavailable ({ex.GetBaseException().GetType().Name})."); }
        }
        try
        {
            var create = AccessTools.Method(typeof(global::SearchQuery),"Create",new[]{typeof(string)});
            if (create == null || !create.IsStatic || create.ReturnType != typeof(global::SearchQuery))
                throw new MissingMethodException("SearchQuery.Create");
            harmony.Patch(create,prefix:new HarmonyMethod(typeof(SurfaceDiagnostics).GetMethod(nameof(OnCreate),BindingFlags.NonPublic|BindingFlags.Static)!));
        }
        catch(Exception ex) { log.LogWarning($"Universal Search surface: Create probe unavailable ({ex.GetBaseException().GetType().Name})."); }
    }

    private static void Write(string? message)
    {
        if (message != null) _log?.LogInfo("Universal Search surface: "+message);
    }

    private static void OnInput(MethodBase __originalMethod,string __0)
    {
        try
        {
            if (_enabled?.Value == true && Targets.TryGetValue(__originalMethod,out var surface))
                Write(Trace.Input(surface,__0,Environment.TickCount64));
        }
        catch(Exception ex) { ReportError(ex); }
    }

    private static void OnCreate(string __0)
    {
        try
        {
            if (_enabled?.Value == true)
                Write(Trace.Observe("query-created",__0,Environment.TickCount64));
        }
        catch(Exception ex) { ReportError(ex); }
    }

    public static void ObserveScore(global::SearchQuery instance,string stage)
    {
        try
        {
            if (_enabled?.Value != true || _getter == null || !Trace.Pending(stage,Environment.TickCount64)) return;
            Write(Trace.Observe(stage,_getter.Invoke(instance,null) as string,Environment.TickCount64));
        }
        catch(Exception ex) { ReportError(ex); }
    }

    private static void ReportError(Exception ex)
    {
        if (Interlocked.Exchange(ref _errorReported,1)==0)
            _log?.LogWarning("Universal Search surface: observation unavailable ("+ex.GetBaseException().GetType().Name+").");
    }
}
