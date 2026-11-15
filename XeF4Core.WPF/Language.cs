using System.Text.Json.Serialization;

namespace XeF4Core.WPF;

public class Language
{
    public TranslateNode Root { get; set; } = null!;
    private static readonly string rootn = "PCL";
    [JsonIgnore]
    public virtual string RootNamespace => rootn;

    public string GetTranslate(string Key)
    {
        var keys = Key.Split('.');
        int Index = 0;
        if (keys[0] == RootNamespace) Index++;
        TranslateNode node = Root;
        while (Index < keys.Length)
        {
            if (node.Children is null || !node.Children.TryGetValue(keys[Index], out var next)) return Key;
            node = next;
        }
        return node.Translate ?? Key;
    }
}