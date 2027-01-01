using SPT.UniversalSearch;
var en = new Dictionary<string,string>();
var ch = new Dictionary<string,string>();
string a = "000000000000000000000001", b="000000000000000000000002";
en[a+" Name"]="Graphics card";en[a+" ShortName"]="GPU";
ch[a+" Name"]="显示卡";ch[a+" ShortName"]="显卡";
en[b+" Name"]="Gas analyzer";ch[b+" Name"]="气体分析仪";
var x=SearchIndex.Build(en,ch,ChineseConverter.Traditional,new Dictionary<string,string[]>{{a,new[]{"顯示卡","顯卡"}}});
void Check(bool p,string name){if(!p)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
Check(x.ItemCount==2,"two groups");
Check(x.Alternatives("显示卡").Contains("Graphics card"),"English full name");
Check(x.Alternatives("显示卡").Contains("GPU"),"English short name");
Check(x.Alternatives("显示卡").Contains("顯示卡"),"Traditional");
Check(x.Alternatives("气体分析仪").Contains("氣體分析儀"),"Traditional phrase");
Check(!x.Alternatives("气体分析仪").Contains("GPU"),"different items not mixed");
Check(x.Alternatives("显示卡").All(s=>s!="显示卡"),"no unchanged candidate");
Check(!x.Alternatives("unknown").Any(),"no fabricated alias");
Check(ChineseConverter.Traditional("弹匣")=="彈匣","embedded dictionary magazine");
Check(ChineseConverter.Traditional("显示卡")=="顯示卡","embedded dictionary GPU");
Check(ChineseConverter.Traditional("气体分析仪")=="氣體分析儀","embedded dictionary gas analyzer");
Check(ChineseConverter.Traditional("头发")=="頭髮","context phrase hair");
Check(ChineseConverter.Traditional("发射")=="發射","context phrase launch");
Check(ChineseConverter.Traditional("GPU 5.56x45")=="GPU 5.56x45","unchanged English");
Check(ChineseConverter.Traditional("GPU 弹匣")=="GPU 彈匣","mixed English and Han");
Check(x.Alternatives("备用弹匣").Contains("備用彈匣"),"non-indexed Traditional fallback");
// Test the actual remote parser and transport abstraction without a real server.
var routes = new List<string>();
var remoteIndex = await ServerLocales.LoadAsync(route =>
{
    routes.Add(route);
    var payload = System.Text.Json.JsonSerializer.Serialize(
        new { err = 0, data = route == ServerLocales.EnglishRoute ? en : ch });
    return Task.FromResult(payload);
},ChineseConverter.Traditional);
Check(routes.SequenceEqual(new[]{ServerLocales.EnglishRoute,ServerLocales.ChineseRoute}),"only two read-only locale requests");
Check(remoteIndex.Alternatives("显示卡").Contains("GPU"),"server English aliases");
Check(remoteIndex.Alternatives("显示卡").Contains("顯示卡"),"server Traditional aliases");
Check(ServerLocales.Parse(System.Text.Json.JsonSerializer.Serialize(en)).Count==en.Count,"unwrapped locale map");
try { ServerLocales.Parse("{\"err\":1,\"data\":{}}"); throw new Exception("accepted failed response"); }
catch(InvalidDataException) { Console.WriteLine("PASS reject server error"); }
try { ServerLocales.Parse("{\"err\":0,\"data\":null}"); throw new Exception("accepted null locale"); }
catch(InvalidDataException) { Console.WriteLine("PASS reject missing server locale"); }
// Two-Han browse-only forwarding marker: preserve normal and mixed queries.
foreach(var word in new[]{"顯卡","彈匣","显卡","弹匣"})
{
    var forwarded = ShortQuery.Forward(word);
    Check(forwarded.Length==3 && forwarded.Trim().Length==3 &&
        ShortQuery.TryDecode(forwarded,out var restored) && restored==word,"short query round trip");
}
foreach(var word in new[]{"AB","GPU","顯示卡","A卡","卡","顯 卡","顯卡 "})
    Check(ShortQuery.Forward(word)==word && !ShortQuery.TryDecode(word,out _),"normal query unchanged");
// Independent paths: ID-specific search and conservative native query adapter.
Check(x.MatchIds("GPU").SequenceEqual(new[]{a}),"stash English template ID");
Check(x.MatchIds("顯卡").SequenceEqual(new[]{a}),"stash Traditional template ID");
Check(x.MatchIds("气体分析仪").SequenceEqual(new[]{b}),"stash Simplified template ID");
Check(x.MatchIds("卡").Length==0,"stash preserve one-character threshold");
Check(x.MatchIds("unknown").Length==0,"stash unknown query");
Check(x.NativeQuery("GPU","ch") is "显示卡" or "显卡","hideout English to Simplified");
Check(x.NativeQuery("顯卡","ch") is "显示卡" or "显卡","hideout Traditional to Simplified");
Check(x.NativeQuery("显卡","ch")==null,"hideout preserve existing native query");
Check(x.NativeQuery("unknown","ch")==null,"hideout unknown preserved");
Check(x.NativeQuery("GPU","unsupported")==null,"hideout unsupported language preserved");
// The full catalog may have unrelated terms; a recipe scope can disambiguate.
string c="000000000000000000000003", d="000000000000000000000004";
var scoped=SearchIndex.Build(new Dictionary<string,string>{{c+" Name","Copper wire"},{d+" Name","Copper tube"}},
    new Dictionary<string,string>{{c+" Name","电线"},{d+" Name","铜管"}},ChineseConverter.Traditional);
Check(scoped.NativeQuery("Copper","ch")==null,"global ambiguous translation preserved");
Check(scoped.NativeQuery("Copper","ch",new HashSet<string>{c})=="电线","recipe scope resolves ambiguous query");
Check(scoped.NativeQuery("銅管","ch",new HashSet<string>{c})==null,"unavailable recipe not translated");
Check(scoped.NativeQuery("電線","ch",new HashSet<string>{c})=="电线","scoped traditional name");
Check(scoped.NativeQuery("Copper","ch",new HashSet<string>())==null,"empty scope does not leak catalog");
// Verify expected collection semantics (the native metadata matched List<T>, not HashSet<T>).
var list=new List<string>{a};
var add=typeof(List<string>).GetMethod("Add",new[]{typeof(string)});
var contains=typeof(List<string>).GetMethod("Contains",new[]{typeof(string)});
Check(add?.ReturnType==typeof(void) && contains?.ReturnType==typeof(bool),"List Add/Contains signature");
foreach(var id in new[]{a,b}) if(contains!.Invoke(list,new object[]{id}) is false) add!.Invoke(list,new object[]{id});
Check(list.SequenceEqual(new[]{a,b}),"List append skips duplicates");
// Probe correlation is bounded and never emits raw query content.
var trace = new SurfaceTrace();
Check(trace.Input("stash","顯卡",100)=="stash two-Han: input","stash input probe");
Check(trace.Observe("query-created","彈匣",101)==null,"reject unrelated query");
Check(trace.Observe("query-created",ShortQuery.Forward("顯卡"),102)=="stash two-Han: query-created","decode only correlation marker");
Check(trace.Observe("scorer-reached","顯卡",103)=="stash two-Han: scorer-reached","correlate scorer");
Check(!trace.Pending("scorer-reached",104),"bounded duplicate scorer logging");
Check(trace.Observe("improved-score","顯卡",5101)==null,"expire correlation");
Check(trace.Input("handbook","顯卡",5200)=="handbook two-Han: input","independent surface");
Check(trace.Input("handbook","",5201)==null && !trace.Pending("scorer-reached",5202),"clear invalidates correlation");
Check(trace.Input("stash","GPU",5300)=="stash non-Han: input","separate query shape");
Check(trace.Observe("scorer-reached","GPU",5301)=="stash non-Han: scorer-reached","English correlation");
Check(x.IsIndexedCandidate("显示卡") && !x.IsIndexedCandidate("unknown"),"indexed candidate guard");
// Verify automatic detection, and rejection of a stale backup directory.
var tmp=Path.Combine(Path.GetTempPath(),"universal-search-"+Guid.NewGuid().ToString("N"));
try
{
    var backup=Path.Combine(tmp,"SPT_Runtime","backup","database","locales","global");
    Directory.CreateDirectory(backup);
    File.WriteAllText(Path.Combine(backup,"en.json"),"{}");
    File.WriteAllText(Path.Combine(backup,"ch.json"),"{}");
    Check(LocaleLocator.Find(tmp)==null,"ignore backup locale pair");
    var valid=Path.Combine(tmp,"SPT_Runtime","SPT_Data","database","locales","global");
    Directory.CreateDirectory(valid);
    File.WriteAllText(Path.Combine(valid,"en.json"),"{}");
    Check(LocaleLocator.Find(tmp)==null,"reject incomplete locale pair");
    File.WriteAllText(Path.Combine(valid,"ch.json"),"{}");
    Check(LocaleLocator.Find(tmp)==valid,"discover original local locale pair");
}
finally { if(Directory.Exists(tmp))Directory.Delete(tmp,true); }

if(args.Length==2 && args[0]=="--game-path")
{
    var folder=LocaleLocator.Find(args[1]);
    if(folder==null)
    {
        Console.Error.WriteLine("No local en.json/ch.json pair was found under the SPT installation. Do not install until the local game data is complete.");
        return 2;
    }
    var i=SearchIndex.Build(SearchIndex.ReadLocale(Path.Combine(folder,"en.json")),
        SearchIndex.ReadLocale(Path.Combine(folder,"ch.json")),ChineseConverter.Traditional);
    Check(i.ItemCount>1000,"real locale IDs");
    Check(i.Alternatives("显示卡").Contains("GPU"),"real locale GPU");
    Check(i.Alternatives("显示卡").Contains("顯示卡"),"real locale Traditional GPU");
    Console.WriteLine($"Using local game locales: {folder}");
    Console.WriteLine($"Loaded {i.ItemCount} IDs; {i.KeyCount} keys");
}
return 0;
