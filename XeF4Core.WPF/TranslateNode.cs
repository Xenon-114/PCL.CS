using System.Text.Json;
using System.Text.Json.Serialization;

namespace XeF4Core.WPF;

[JsonConverter(typeof(TranslateNodeConvertor))]
public class TranslateNode
{
    public string? Translate { get; }
    public IReadOnlyDictionary<string, TranslateNode>? Children { get; }
    public TranslateNode(string? translate, IReadOnlyDictionary<string, TranslateNode>? children)
    {
        if (translate is null && children is null) throw new InvalidOperationException("不允许空翻译节点");
        Translate = translate;
        Children = children;
        
    }
}
internal class TranslateNodeConvertor : JsonConverter<TranslateNode>
{
    public override TranslateNode? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new TranslateNode(reader.GetString(), null);
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException();
        string? Translate = null;
        Dictionary<string, TranslateNode>? children = null;
        while (reader.Read() ? true : throw new JsonException())
        {
            if (reader.TokenType == JsonTokenType.EndObject) break;
            if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException();
            var Name = reader.GetString() ?? throw new JsonException();
            reader.Read();
            if (Name == "value")
            {
                Translate = reader.GetString() ?? throw new JsonException();
            }
            else
            {
                var node = JsonSerializer.Deserialize<TranslateNode>(ref reader, options) ?? throw new JsonException();
                (children ??= []).Add(Name, node);
            }
        }
        return new TranslateNode(Translate, children);
    }
    public override void Write(Utf8JsonWriter writer, TranslateNode value, JsonSerializerOptions options)
    {
        if (value.Children is null && value.Translate is null) throw new Exception("???");
        if (value.Children is null)
        {
            writer.WriteStringValue(value.Translate);
            return;
        }
        writer.WriteStartObject();
        if (value.Translate is not null)
            writer.WriteString("value", value.Translate);
        foreach (var pair in value.Children)
        {
            writer.WritePropertyName(pair.Key);
            JsonSerializer.Serialize(writer, pair.Value, options);
        }
        writer.WriteEndObject();
        return;
    }
}