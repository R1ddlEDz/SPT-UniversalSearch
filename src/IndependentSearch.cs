using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SPT.UniversalSearch;

// Two separate native paths observed in 0.3.0; do not patch CheckItem,
// item properties, inventory operations, or production eligibility.
internal static class IndependentSearch
{
    private static Func<SearchIndex?>? _getIndex;
    private static ConfigEntry<bool>? _enabled, _stashEnabled, _hideoutEnabled;
    private static ConfigEntry<string>? _locale;
    private static ManualLogSource? _log;
    private static MethodInfo? _stashText, _stashTemplates, _stashDirty, _stashAdd, _stashContains;
    private static ConstructorInfo? _idConstructor;
    private static int _stashObserved, _stashMerged, _stashError, _stashStateMismatch, _stashSetMissing, _stashNoIds, _stashAlreadyMatched, _hideoutObserved, _hideoutTranslated, _hideoutNoMapping, _hideoutError;
    private static readonly HashSet<string> HideoutReports = new();

    public static void Install(Harmony harmony,ManualLogSource log,Func<SearchIndex?> getIndex,
        ConfigEntry<bool> enabled,ConfigEntry<bool> stashEnabled,ConfigEntry<bool> hideoutEnabled,ConfigEntry<string> locale)
    {
        _log=log; _getIndex=getIndex; _enabled=enabled; _stashEnabled=stashEnabled; _hideoutEnabled=hideoutEnabled; _locale=locale;
        const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        const BindingFlags hooks=BindingFlags.Static|BindingFlags.NonPublic;
        if(stashEnabled.Value)
        try
        {
            var t=Type.GetType("EFT.UI.StashSearchWindow, Assembly-CSharp",false) ?? AccessTools.TypeByName("EFT.UI.StashSearchWindow");
            if(t==null) throw new MissingMemberException("StashSearchWindow");
            _stashText=t.GetMethod("get__textSearch",flags,null,Type.EmptyTypes,null);
            _stashTemplates=t.GetMethod("get__textSearchTemplates",flags,null,Type.EmptyTypes,null);
            _stashDirty=t.GetMethod("set__filterUpdateRequired",flags,null,new[]{typeof(bool)},null);
            var setType=_stashTemplates?.ReturnType;
            var idType=setType?.IsGenericType==true ? setType.GetGenericArguments().SingleOrDefault() : null;
            if(_stashText?.ReturnType!=typeof(string) || setType==null || idType?.FullName!="EFT.MongoID" ||
                _stashDirty?.ReturnType!=typeof(void))
                throw new MissingMemberException("stash text / template set / dirty setter");
            _idConstructor=idType.GetConstructor(new[]{typeof(string)});
            _stashAdd=setType.GetMethod("Add",flags,null,new[]{idType},null);
            _stashContains=setType.GetMethod("Contains",flags,null,new[]{idType},null);
            // Metadata proves this is Il2CppSystem.Collections.Generic.List<MongoID>,
            // not HashSet<MongoID>. List.Add returns void.
            if(_idConstructor==null) throw new MissingMethodException("MongoID(string)");
            if(setType.GetGenericTypeDefinition().FullName!="Il2CppSystem.Collections.Generic.List`1" ||
                _stashAdd?.ReturnType!=typeof(void) || _stashContains?.ReturnType!=typeof(bool))
                throw new MissingMethodException("List<MongoID>.Add(void) / Contains(bool)");
            log.LogInfo("Universal Search stash: verified List<MongoID>.Add(void) and Contains(bool).");
            var input=t.GetMethod("SearchTextChangeHandler",flags,null,new[]{typeof(string)},null);
            if(input?.ReturnType!=typeof(void)) throw new MissingMethodException("SearchTextChangeHandler");
            harmony.Patch(input,postfix:new HarmonyMethod(typeof(IndependentSearch).GetMethod(nameof(AfterStashInput),hooks)!));
            log.LogInfo("Universal Search stash: template-list extension installed.");
        }
        catch(Exception ex) { log.LogWarning("Universal Search stash: extension unavailable ("+ex.GetBaseException().GetType().Name+"): "+ex.GetBaseException().Message); }
        if(hideoutEnabled.Value)
        try
        {
            var t=Type.GetType("EFT.Hideout.ProductionPanel, Assembly-CSharp",false) ?? AccessTools.TypeByName("EFT.Hideout.ProductionPanel");
            var method=t?.GetMethod("Search",flags,null,new[]{typeof(string)},null);
            if(method?.ReturnType!=typeof(void)) throw new MissingMethodException("ProductionPanel.Search");
            RecipeScope.Initialize(t!);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(IndependentSearch).GetMethod(nameof(BeforeHideoutSearch),hooks)!));
            log.LogInfo("Universal Search hideout: production search query adapter installed.");
        }
        catch(Exception ex) { log.LogWarning("Universal Search hideout: adapter unavailable ("+ex.GetBaseException().GetType().Name+")."); }
    }

    private static void AfterStashInput(object __instance,string __0)
    {
        if(_enabled?.Value!=true || _stashEnabled?.Value!=true) return;
        try
        {
            if(Interlocked.Exchange(ref _stashObserved,1)==0) _log?.LogInfo("Universal Search stash: input postfix reached.");
            var index=_getIndex?.Invoke();
            if(index==null || !SearchIndex.IsUsefulQuery(__0)) return;
            // Only extend the native template list when native state confirms this exact input.
            var current=_stashText!.Invoke(__instance,null) as string;
            if(!string.Equals(current?.Trim(),__0.Trim(),StringComparison.OrdinalIgnoreCase))
            {
                if(Interlocked.Exchange(ref _stashStateMismatch,1)==0)
                    _log?.LogInfo("Universal Search stash: native query state differs; merge skipped.");
                return;
            }
            var set=_stashTemplates!.Invoke(__instance,null);
            if(set==null)
            {
                if(Interlocked.Exchange(ref _stashSetMissing,1)==0)
                    _log?.LogInfo("Universal Search stash: native template list unavailable after input.");
                return;
            }
            var ids=index.MatchIds(__0);
            if(ids.Length==0 || ids.Length>1500)
            {
                if(Interlocked.Exchange(ref _stashNoIds,1)==0)
                    _log?.LogInfo("Universal Search stash: no bounded multilingual ID match.");
                return;
            }
            // Construct all native IDs before mutating the set.
            var native=ids.Select(id => _idConstructor!.Invoke(new object[]{id})).ToArray();
            int added=0;
            try
            {
                foreach(var id in native)
                {
                    if(_stashContains!.Invoke(set,new[]{id}) is true) continue;
                    _stashAdd!.Invoke(set,new[]{id});
                    added++;
                }
            }
            finally { if(added>0) _stashDirty!.Invoke(__instance,new object[]{true}); }
            if(added>0)
            {
                if(Interlocked.Exchange(ref _stashMerged,1)==0)
                    _log?.LogInfo($"Universal Search stash: multilingual template IDs merged ({added}).");
            }
            else if(Interlocked.Exchange(ref _stashAlreadyMatched,1)==0)
                _log?.LogInfo("Universal Search stash: all matched IDs already in native list.");
        }
        catch(Exception ex)
        {
            if(Interlocked.Exchange(ref _stashError,1)==0)
                _log?.LogWarning("Universal Search stash: extension failed ("+ex.GetBaseException().GetType().Name+").");
        }
    }

    private static void BeforeHideoutSearch(object __instance,ref string __0)
    {
        if(_enabled?.Value!=true || _hideoutEnabled?.Value!=true) return;
        try
        {
            if(Interlocked.Exchange(ref _hideoutObserved,1)==0)
                _log?.LogInfo("Universal Search hideout: Search reached.");
            var index=_getIndex?.Invoke();
            if(index==null || !SearchIndex.IsUsefulQuery(__0)) return;
            var scope=RecipeScope.TryRead(__instance);
            var shape=SurfaceTrace.Kind(__0);
            var translated=index.NativeQuery(__0,_locale?.Value ?? "ch",scope);
            var status=translated!=null ? "adapted" : "unchanged";
            // Once per query shape and outcome, versus a single ambiguous message.
            if(HideoutReports.Add(shape+":"+status))
                _log?.LogInfo($"Universal Search hideout: {shape} {status}; recipe scope {(scope==null?"unavailable (catalog fallback)":scope.Count+" IDs")}; catalog matches {index.MatchIds(__0).Length}.");
            if(translated==null)
            {
                if(Interlocked.Exchange(ref _hideoutNoMapping,1)==0)
                    _log?.LogInfo("Universal Search hideout: no distinct unambiguous native query; original preserved.");
                return;
            }
            __0=translated;
            if(Interlocked.Exchange(ref _hideoutTranslated,1)==0)
                _log?.LogInfo("Universal Search hideout: multilingual query adapted.");
        }
        catch(Exception ex)
        {
            if(Interlocked.Exchange(ref _hideoutError,1)==0)
                _log?.LogWarning("Universal Search hideout: adapter failed ("+ex.GetBaseException().GetType().Name+").");
        }
    }
}
