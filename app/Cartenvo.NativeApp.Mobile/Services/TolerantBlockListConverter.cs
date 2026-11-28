using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cartenvo.Plugin.Misc.NativeApp.Screens;

namespace Cartenvo.NativeApp.Mobile.Services;

/// <summary>
/// Reads a screen's "blocks" one by one and drops any block this app version can't read (a "type" added to the
/// plugin later, or a block with an action type it doesn't know), instead of failing the whole screen. This is what
/// lets new block types ship from the plugin without an app update.
/// </summary>
public sealed class TolerantBlockListConverter : JsonConverter<IReadOnlyList<Block>>
{
    public override IReadOnlyList<Block> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var blocks = new List<Block>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            try
            {
                if (element.Deserialize<Block>(options) is { } block)
                    blocks.Add(block);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                var type = element.TryGetProperty("type", out var t) ? t.ToString() : "?";
                Debug.WriteLine($"Skipped block of type '{type}': {ex.Message}");
            }
        }
        return blocks;
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<Block> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var block in value)
            JsonSerializer.Serialize(writer, block, options);
        writer.WriteEndArray();
    }
}
