namespace SPT.UniversalSearch;

// Search only local SPT data. Never downloads, writes or copies language files.
public static class LocaleLocator
{
    private static readonly string[][] KnownPaths =
    [
        ["SPT_Runtime","SPT_Data","database","locales","global"],
        ["SPT_Runtime","SPT_Data","Server","database","locales","global"],
        ["SPT_Runtime","database","locales","global"],
        ["SPT_Data","Server","database","locales","global"],
        ["SPT_Data","Server","assets","database","locales","global"],
        ["SPT_Data","database","locales","global"],
        ["SPT","SPT_Data","database","locales","global"]
    ];

    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
    { "user","mods","logs","backup","backups","cache","node_modules","BepInEx","profiles" };

    public static string? Find(string gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot) || !Directory.Exists(gameRoot)) return null;
        var root = Path.GetFullPath(gameRoot);
        foreach(var relative in KnownPaths)
        {
            var directory = Path.Combine(new[]{root}.Concat(relative).ToArray());
            if(HasPair(directory)) return directory;
        }

        // Bounded fallback, not a full disk scan. Ignore user/mod/backup folders
        // so an old database is not mistaken for the currently installed version.
        var todo = new Queue<(string Path, int Depth)>();
        foreach(var sub in new[]{"SPT_Runtime","SPT_Data","SPT"})
        {
            var path=Path.Combine(root,sub);
            if(Directory.Exists(path)) todo.Enqueue((path,0));
        }
        int visited = 0;
        while(todo.Count>0 && visited++<3000)
        {
            var (path,depth)=todo.Dequeue();
            if(IsGlobalDatabase(path) && HasPair(path)) return path;
            if(depth>=6) continue;
            try
            {
                foreach(var child in Directory.EnumerateDirectories(path).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
                {
                    if(Excluded.Contains(Path.GetFileName(child))) continue;
                    try
                    {
                        if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0) continue;
                    }
                    catch(IOException) { continue; }
                    catch(UnauthorizedAccessException) { continue; }
                    todo.Enqueue((child,depth+1));
                }
            }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
        return null;
    }

    private static bool HasPair(string path) => File.Exists(Path.Combine(path,"en.json")) &&
        File.Exists(Path.Combine(path,"ch.json"));

    private static bool IsGlobalDatabase(string path)
    {
        var d = new DirectoryInfo(path);
        return d.Name.Equals("global",StringComparison.OrdinalIgnoreCase)
            && d.Parent?.Name.Equals("locales",StringComparison.OrdinalIgnoreCase)==true
            && d.Parent?.Parent?.Name.Equals("database",StringComparison.OrdinalIgnoreCase)==true;
    }
}
