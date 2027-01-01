using System.Collections.Concurrent;
using System.Text;

namespace SPT.UniversalSearch;

// Managed, deterministic longest-prefix conversion using OpenCC 1.1.9
// STCharacters and STPhrases. First listed target is chosen for ambiguous entries.
internal static class ChineseConverter
{
    private sealed class Node
    {
        public readonly Dictionary<char,Node> Children = new();
        public string? Target;
    }

    private static readonly Lazy<Node> DictionaryRoot = new(Load);
    private static readonly ConcurrentDictionary<string,string> Cache = new(StringComparer.Ordinal);

    private static Node Load()
    {
        var root = new Node();
        foreach (var file in new[]{"STCharacters.txt","STPhrases.txt"})
        {
            using var stream = typeof(ChineseConverter).Assembly.GetManifestResourceStream(
                "UniversalSearch.Dictionary." + file)
                ?? throw new InvalidDataException("Embedded conversion dictionary missing: " + file);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            int entries = 0;
            while (reader.ReadLine() is string line)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#",StringComparison.Ordinal)) continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab == line.Length-1)
                    throw new InvalidDataException("Invalid dictionary entry in " + file);
                var target = line[(tab+1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
                Node node = root;
                foreach (char c in line[..tab])
                {
                    if (!node.Children.TryGetValue(c,out var next))
                    {
                        next = new Node();
                        node.Children.Add(c,next);
                    }
                    node = next;
                }
                node.Target = target;
                entries++;
            }
            if (entries < 1000) throw new InvalidDataException("Incomplete conversion dictionary: " + file);
        }
        return root;
    }

    public static string Traditional(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        if (Cache.TryGetValue(value,out var cached)) return cached;
        var root = DictionaryRoot.Value;
        var output = new StringBuilder(value.Length);
        for (int i=0; i<value.Length;)
        {
            Node node = root;
            string? target = null;
            int end = i;
            for (int j=i; j<value.Length; j++)
            {
                if (!node.Children.TryGetValue(value[j], out var next)) break;
                node = next;
                if (node.Target != null)
                {
                    target = node.Target;
                    end = j+1;
                }
            }
            if (target == null) output.Append(value[i++]);
            else { output.Append(target); i=end; }
        }
        string result = output.ToString();
        if (Cache.Count < 50000) Cache.TryAdd(value,result);
        return result;
    }
}
