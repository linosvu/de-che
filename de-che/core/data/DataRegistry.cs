using System.Text.Json;
using DeChe.Core.Models;

namespace DeChe.Core.Data;

public record UnitDefinition
{
    public string UnitType { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public Age Age { get; init; }
    public ArmorClass ArmorClass { get; init; }
    public int MaxHp { get; init; }
    public int Damage { get; init; }
    public int Armor { get; init; }
    public float AttackRange { get; init; }
    public float Speed { get; init; }
    public float Cooldown { get; init; }
    public float LineOfSight { get; init; }
    public Dictionary<ArmorClass, int> DamageBonus { get; init; } = new();
    public ResourceCost Cost { get; init; } = new();
    public float TrainTime { get; init; }
    public int Population { get; init; }
    public int CarryCapacity { get; init; }
    public bool CanAttack { get; init; }
    public bool IsGatherer { get; init; }
    public float CollisionRadius { get; init; }
}

public record BuildingDefinition
{
    public string BuildingType { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public Age Age { get; init; }
    public int MaxHp { get; init; }
    public int Armor { get; init; }
    public float LineOfSight { get; init; }
    public ResourceCost Cost { get; init; } = new();
    public float BuildTime { get; init; }
    public float FootprintX { get; init; }
    public float FootprintZ { get; init; }
    public float InteractionRadius { get; init; }
    public int PopulationCap { get; init; }
    public ResourceType[] DropOff { get; init; } = Array.Empty<ResourceType>();
    public string[] Trains { get; init; } = Array.Empty<string>();
    public string[] Researches { get; init; } = Array.Empty<string>();
    public SimVec3 ExitOffset { get; init; }
}

// Đọc schema hợp nhất ở interface-contract mục 6. File sai bị bỏ qua và ghi vào Errors, không throw.
public class DataRegistry
{
    public const float DefaultLineOfSight = 6.0f;
    public const float DefaultInteractionRadius = 2.0f;

    private static readonly string[] RequiredUnitFields =
    {
        "unit_type", "display_name", "age", "armor_class", "max_hp", "damage", "armor", "attack_range",
        "speed", "cooldown", "damage_bonus", "cost", "train_time", "population", "carry_capacity",
        "can_attack", "is_gatherer", "collision_radius", "collision_height", "icon", "glb_paths",
        "scene_path", "animations",
    };

    private static readonly string[] RequiredBuildingFields =
    {
        "building_type", "display_name", "age", "max_hp", "armor", "cost", "build_time", "size_class",
        "footprint", "collision_size", "population_cap", "drop_off", "trains", "researches", "icon",
        "glb_path", "scene_path", "exit_offset",
    };

    private readonly Dictionary<string, UnitDefinition> _units = new();
    private readonly Dictionary<string, BuildingDefinition> _buildings = new();

    public IReadOnlyDictionary<string, UnitDefinition> Units => _units;
    public IReadOnlyDictionary<string, BuildingDefinition> Buildings => _buildings;
    public List<string> Errors { get; } = new();

    public bool TryGetUnit(string unitType, out UnitDefinition definition) =>
        _units.TryGetValue(unitType, out definition!);

    public bool TryGetBuilding(string buildingType, out BuildingDefinition definition) =>
        _buildings.TryGetValue(buildingType, out definition!);

    public void LoadUnit(string source, string json)
    {
        if (!TryParse(source, json, RequiredUnitFields, out var root))
            return;
        try
        {
            var def = new UnitDefinition
            {
                UnitType = root.GetProperty("unit_type").GetString()!,
                DisplayName = root.GetProperty("display_name").GetString()!,
                Age = ParseEnum<Age>(root.GetProperty("age")),
                ArmorClass = ParseEnum<ArmorClass>(root.GetProperty("armor_class")),
                MaxHp = root.GetProperty("max_hp").GetInt32(),
                Damage = root.GetProperty("damage").GetInt32(),
                Armor = root.GetProperty("armor").GetInt32(),
                AttackRange = root.GetProperty("attack_range").GetSingle(),
                Speed = root.GetProperty("speed").GetSingle(),
                Cooldown = root.GetProperty("cooldown").GetSingle(),
                LineOfSight = root.TryGetProperty("line_of_sight", out var los) ? los.GetSingle() : DefaultLineOfSight,
                DamageBonus = root.GetProperty("damage_bonus").EnumerateObject()
                    .ToDictionary(p => ParseEnum<ArmorClass>(p.Name), p => p.Value.GetInt32()),
                Cost = ParseCost(root.GetProperty("cost")),
                TrainTime = root.GetProperty("train_time").GetSingle(),
                Population = root.GetProperty("population").GetInt32(),
                CarryCapacity = root.GetProperty("carry_capacity").GetInt32(),
                CanAttack = root.GetProperty("can_attack").GetBoolean(),
                IsGatherer = root.GetProperty("is_gatherer").GetBoolean(),
                CollisionRadius = root.GetProperty("collision_radius").GetSingle(),
            };
            _units[def.UnitType] = def;
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        {
            Errors.Add($"{source}: {e.Message}");
        }
    }

    public void LoadBuilding(string source, string json)
    {
        if (!TryParse(source, json, RequiredBuildingFields, out var root))
            return;
        try
        {
            var footprint = root.GetProperty("footprint");
            var exit = root.GetProperty("exit_offset");
            var def = new BuildingDefinition
            {
                BuildingType = root.GetProperty("building_type").GetString()!,
                DisplayName = root.GetProperty("display_name").GetString()!,
                Age = ParseEnum<Age>(root.GetProperty("age")),
                MaxHp = root.GetProperty("max_hp").GetInt32(),
                Armor = root.GetProperty("armor").GetInt32(),
                LineOfSight = root.TryGetProperty("line_of_sight", out var los) ? los.GetSingle() : DefaultLineOfSight,
                Cost = ParseCost(root.GetProperty("cost")),
                BuildTime = root.GetProperty("build_time").GetSingle(),
                FootprintX = footprint.GetProperty("x").GetSingle(),
                FootprintZ = footprint.GetProperty("z").GetSingle(),
                InteractionRadius = root.TryGetProperty("interaction_radius", out var ir) ? ir.GetSingle() : DefaultInteractionRadius,
                PopulationCap = root.GetProperty("population_cap").GetInt32(),
                DropOff = root.GetProperty("drop_off").EnumerateArray().Select(ParseEnum<ResourceType>).ToArray(),
                Trains = root.GetProperty("trains").EnumerateArray().Select(e => e.GetString()!).ToArray(),
                Researches = root.GetProperty("researches").EnumerateArray().Select(e => e.GetString()!).ToArray(),
                ExitOffset = new SimVec3(exit.GetProperty("x").GetSingle(), exit.GetProperty("y").GetSingle(), exit.GetProperty("z").GetSingle()),
            };
            _buildings[def.BuildingType] = def;
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        {
            Errors.Add($"{source}: {e.Message}");
        }
    }

    public UnitState CreateUnitState(string unitType, int playerId, SimVec3 position)
    {
        var def = _units[unitType];
        return new UnitState
        {
            PlayerId = playerId,
            UnitType = def.UnitType,
            Position = position,
            MaxHp = def.MaxHp,
            CurrentHp = def.MaxHp,
            Damage = def.Damage,
            Armor = def.Armor,
            AttackRange = def.AttackRange,
            Speed = def.Speed,
            Cooldown = def.Cooldown,
            LineOfSight = def.LineOfSight,
            AgentRadius = def.CollisionRadius,
            ArmorClass = def.ArmorClass,
            DamageBonus = new Dictionary<ArmorClass, int>(def.DamageBonus),
        };
    }

    private bool TryParse(string source, string json, string[] required, out JsonElement root)
    {
        root = default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                Errors.Add($"{source}: gốc JSON phải là object");
                return false;
            }
            root = doc.RootElement.Clone();
        }
        catch (JsonException e)
        {
            Errors.Add($"{source}: JSON lỗi: {e.Message}");
            return false;
        }

        var element = root;
        var missing = required.Where(f => !element.TryGetProperty(f, out _)).ToArray();
        if (missing.Length > 0)
        {
            Errors.Add($"{source}: thiếu trường {string.Join(", ", missing)}");
            return false;
        }
        return true;
    }

    private static TEnum ParseEnum<TEnum>(JsonElement element) where TEnum : struct, Enum =>
        ParseEnum<TEnum>(element.GetString() ?? "");

    private static TEnum ParseEnum<TEnum>(string value) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, ignoreCase: true, out var result)
            ? result
            : throw new FormatException($"'{value}' không phải {typeof(TEnum).Name} hợp lệ");

    private static ResourceCost ParseCost(JsonElement cost)
    {
        int Get(string name) => cost.TryGetProperty(name, out var v) ? v.GetInt32() : 0;
        return new ResourceCost(Get("food"), Get("wood"), Get("gold"), Get("stone"));
    }
}
