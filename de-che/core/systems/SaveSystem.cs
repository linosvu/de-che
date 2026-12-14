using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeChe.Core.Models;
using DeChe.Core.Simulation;

namespace DeChe.Core.Systems;

// JSON có checksum SHA-256. Số thực ghi đủ 4 chữ số thập phân, kể cả giá trị 0.
public static class SaveSystem
{
    private static readonly string[] Required =
    {
        "TickNumber", "GameSpeedMultiplier", "NextEntityId", "IsFinished", "MatchPlayers", "Opponents",
        "Units", "Buildings", "Resources", "Stockpiles", "TechTrees", "FogStates", "WinConfig", "Checksum",
    };

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters =
        {
            new JsonStringEnumConverter(),
            new Float4Converter(),
            new SortedStringSetConverter(),
            new ArmorBonusConverter(),
        },
    };

    public static string ComputeChecksum(WorldSnapshot snapshot) => Hash(SerializeBody(snapshot));

    public static string ToJson(WorldSnapshot snapshot)
    {
        string body = SerializeBody(snapshot);
        return "{\"checksum\":\"" + Hash(body) + "\",\"snapshot\":" + body + "}";
    }

    public static WorldSnapshot FromJson(string json)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw new SaveLoadException("JSON không hợp lệ");
        }
        using (doc)
        {
            var root = doc.RootElement;
            if (!root.TryGetProperty("checksum", out var checksum) || checksum.ValueKind != JsonValueKind.String)
                throw new SaveLoadException("thiếu trường checksum");
            if (!root.TryGetProperty("snapshot", out var body) || body.ValueKind != JsonValueKind.Object)
                throw new SaveLoadException("thiếu trường snapshot");
            foreach (string name in Required)
            {
                if (!body.TryGetProperty(name, out _))
                    throw new SaveLoadException("thiếu trường " + name);
            }
            WorldSnapshot snapshot;
            try
            {
                snapshot = body.Deserialize<WorldSnapshot>(Options) ?? throw new SaveLoadException("thiếu trường snapshot");
            }
            catch (SaveLoadException)
            {
                throw;
            }
            catch (JsonException ex)
            {
                throw new SaveLoadException("JSON không hợp lệ: " + ex.Message);
            }
            string again = SerializeBody(snapshot);
            if (!string.Equals(Hash(again), checksum.GetString(), StringComparison.OrdinalIgnoreCase))
                throw new SaveLoadException("checksum không khớp");
            return snapshot with { Checksum = checksum.GetString() ?? "" };
        }
    }

    public static void Save(WorldSnapshot snapshot, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new SaveLoadException("đường dẫn sai");
        try
        {
            string? folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllText(path, ToJson(snapshot));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new SaveLoadException("không ghi được file: " + ex.Message);
        }
    }

    public static WorldSnapshot Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new SaveLoadException("đường dẫn sai");
        try
        {
            return FromJson(File.ReadAllText(path));
        }
        catch (SaveLoadException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new SaveLoadException("không đọc được file: " + ex.Message);
        }
    }

    private static string SerializeBody(WorldSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot with { Checksum = "" }, Options);

    private static string Hash(string body)
    {
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    private sealed class Float4Converter : JsonConverter<float>
    {
        public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetSingle();

        public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
        {
            float shown = float.IsFinite(value) ? value : 0f;
            writer.WriteRawValue(shown.ToString("0.0000", CultureInfo.InvariantCulture));
        }
    }

    private sealed class SortedStringSetConverter : JsonConverter<HashSet<string>>
    {
        public override HashSet<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var items = JsonSerializer.Deserialize<List<string>>(ref reader, options) ?? new List<string>();
            return new HashSet<string>(items);
        }

        public override void Write(Utf8JsonWriter writer, HashSet<string> value, JsonSerializerOptions options)
        {
            var sorted = value.OrderBy(item => item, StringComparer.Ordinal).ToList();
            JsonSerializer.Serialize(writer, sorted, options);
        }
    }

    private sealed class ArmorBonusConverter : JsonConverter<Dictionary<ArmorClass, int>>
    {
        public override Dictionary<ArmorClass, int> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, int>>(ref reader, options) ?? new Dictionary<string, int>();
            return raw.ToDictionary(pair => Enum.Parse<ArmorClass>(pair.Key), pair => pair.Value);
        }

        public override void Write(Utf8JsonWriter writer, Dictionary<ArmorClass, int> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var pair in value.OrderBy(pair => pair.Key.ToString(), StringComparer.Ordinal))
            {
                writer.WritePropertyName(pair.Key.ToString());
                writer.WriteNumberValue(pair.Value);
            }
            writer.WriteEndObject();
        }
    }
}
