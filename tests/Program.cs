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
