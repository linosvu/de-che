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
    // Giây đứng yên trước phát đầu (Trebuchet). 0 = không cần triển khai.
    public float DeployTime { get; init; }
    public Dictionary<ArmorClass, int> DamageBonus { get; init; } = new();

    public Dictionary<string, int> DamageBonusVsUnitType { get; init; } = new();
    public ResourceCost Cost { get; init; } = new();
    public float TrainTime { get; init; }
    public int Population { get; init; }
    public int CarryCapacity { get; init; }
    // Số tài nguyên lấy mỗi tick khi đang đứng trong tầm. Không có trong JSON thì là 1.
    public int GatherPerTick { get; init; } = 1;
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
    // Lương thực lấy mỗi tick khi dân đứng cạnh ruộng. 0 nghĩa là không phải nguồn thức ăn.
    public int FoodPerTick { get; init; }
    public int FoodCapacity { get; init; }
    public BuildingAttack? Attack { get; init; }
}

public record BuildingAttack(int Damage, float Range, float Cooldown);

public record ResearchEffect
{
    public string Op { get; init; } = "";
    public string Resource { get; init; } = "";
    public string UnitType { get; init; } = "";
    public string BuildingType { get; init; } = "";
    public string ReplaceWith { get; init; } = "";
    public float Multiplier { get; init; } = 1f;
    public float SpeedMultiplier { get; init; } = 1f;
    public float CarryMultiplier { get; init; } = 1f;
    public float DamageMultiplier { get; init; } = 1f;
    public float HpMultiplier { get; init; } = 1f;
    public float SpeedAdd { get; init; }
    public int DamageAdd { get; init; }
    public int ArmorAdd { get; init; }
    public int ArmorVsRangedAdd { get; init; }
    public int HpAdd { get; init; }
    public float RangeAdd { get; init; }
}




public record ResearchDefinition
{
    public string Id { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public Age Age { get; init; }
    public string Building { get; init; } = "";
    public ResourceCost Cost { get; init; } = new();
    public float Time { get; init; }
    public string Hotkey { get; init; } = "";
    public string[] Prerequisites { get; init; } = Array.Empty<string>();
    public ResearchEffect[] Effects { get; init; } = Array.Empty<ResearchEffect>();
}

// Đọc schema hợp nhất ở interface-contract mục 6. File sai bị bỏ qua và ghi vào Errors, không throw.
public class DataRegistry
{
    public const float DefaultLineOfSight = 6.0f;
    public const float DefaultInteractionRadius = 2.0f;
    // wu/s. File unit bỏ `speed` thì dùng giá trị này; ghi rõ trong JSON để tùy chỉnh từng loại.
    public const float DefaultSpeed = 3.5f;

    private static readonly string[] RequiredUnitFields =
    {
        "unit_type", "display_name", "age", "armor_class", "max_hp", "damage", "armor", "attack_range",
        "cooldown", "damage_bonus", "cost", "train_time", "population", "carry_capacity",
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
    private readonly Dictionary<string, ResearchDefinition> _research = new();

    public IReadOnlyDictionary<string, UnitDefinition> Units => _units;
    public IReadOnlyDictionary<string, BuildingDefinition> Buildings => _buildings;
    public IReadOnlyDictionary<string, ResearchDefinition> Researches => _research;

    public bool TryGetResearch(string researchId, out ResearchDefinition definition) =>
        _research.TryGetValue(researchId, out definition!);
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
                Speed = root.TryGetProperty("speed", out var speed) ? speed.GetSingle() : DefaultSpeed,
                Cooldown = root.GetProperty("cooldown").GetSingle(),
                LineOfSight = root.TryGetProperty("line_of_sight", out var los) ? los.GetSingle() : DefaultLineOfSight,
                DeployTime = root.TryGetProperty("deploy_time", out var deploy) ? Math.Max(0f, deploy.GetSingle()) : 0f,
                DamageBonus = root.GetProperty("damage_bonus").EnumerateObject()
                    .ToDictionary(p => ParseEnum<ArmorClass>(p.Name), p => p.Value.GetInt32()),
                DamageBonusVsUnitType = root.TryGetProperty("damage_bonus_vs_unit_type", out var versus)
                    ? versus.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32())
                    : new Dictionary<string, int>(),
                Cost = ParseCost(root.GetProperty("cost")),
                TrainTime = root.GetProperty("train_time").GetSingle(),
                Population = root.GetProperty("population").GetInt32(),
                CarryCapacity = root.GetProperty("carry_capacity").GetInt32(),
                GatherPerTick = root.TryGetProperty("gather_per_tick", out var rate) ? Math.Max(1, rate.GetInt32()) : 1,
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
                Attack = ParseAttack(root),
                FoodPerTick = ParseFoodPerTick(root),
                FoodCapacity = root.TryGetProperty("food_source", out var food) && food.ValueKind == JsonValueKind.Object
                    ? (food.TryGetProperty("amount", out var amount) ? Math.Max(1, amount.GetInt32()) : 250)
                    : 0,
            };
            _buildings[def.BuildingType] = def;
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        {
            Errors.Add($"{source}: {e.Message}");
        }
    }

    // DAG. Nút nằm trong chu trình hoặc trỏ tới tiên quyết không có thì bị bỏ và ghi lỗi.
    public void LoadTechTree(string source, string json)
    {
        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("nodes", out var nodes)
                || nodes.ValueKind != JsonValueKind.Array)
            {
                Errors.Add($"{source}: cần mảng nodes");
                return;
            }
            root = doc.RootElement.Clone();
        }
        catch (JsonException e)
        {
            Errors.Add($"{source}: JSON lỗi: {e.Message}");
            return;
        }

        var parsed = new List<ResearchDefinition>();
        foreach (var node in root.GetProperty("nodes").EnumerateArray())
        {
            try
            {
                var def = new ResearchDefinition
                {
                    Id = node.GetProperty("id").GetString() ?? "",
                    DisplayName = node.GetProperty("display_name").GetString() ?? "",
                    Age = ParseEnum<Age>(node.GetProperty("age")),
                    Building = node.GetProperty("building").GetString() ?? "",
                    Cost = ParseCost(node.GetProperty("cost")),
                    Time = node.GetProperty("time").GetSingle(),
                    Hotkey = node.TryGetProperty("hotkey", out var key) ? key.GetString() ?? "" : "",
                    Prerequisites = node.TryGetProperty("prerequisites", out var pre)
                        ? pre.EnumerateArray().Select(e => e.GetString() ?? "").ToArray()
                        : Array.Empty<string>(),
                    Effects = ParseEffects(node),
                };
                if (def.Id == "" || parsed.Any(p => p.Id == def.Id) || _research.ContainsKey(def.Id))
                {
                    Errors.Add($"{source}: id nghiên cứu trùng hoặc rỗng");
                    continue;
                }
                parsed.Add(def);
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
            {
                Errors.Add($"{source}: {e.Message}");
            }
        }

        var ids = parsed.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var pending = parsed.Where(p => p.Prerequisites.All(ids.Contains)).ToList();
        foreach (var broken in parsed.Where(p => p.Prerequisites.Any(id => !ids.Contains(id))))
            Errors.Add($"{source}: {broken.Id} thiếu tiên quyết");

        var done = new HashSet<string>(StringComparer.Ordinal);
        bool moved = true;
        while (moved)
        {
            moved = false;
            foreach (var def in pending.Where(p => !done.Contains(p.Id) && p.Prerequisites.All(done.Contains)).ToList())
            {
                done.Add(def.Id);
                moved = true;
            }
        }
        foreach (var def in pending)
        {
            if (!done.Contains(def.Id))
            {
                Errors.Add($"{source}: {def.Id} nằm trong chu trình");
                continue;
            }
            _research[def.Id] = def;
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
            DeployTime = def.DeployTime,
            AgentRadius = def.CollisionRadius,
            ArmorClass = def.ArmorClass,
            DamageBonus = new Dictionary<ArmorClass, int>(def.DamageBonus),
            DamageBonusVsUnitType = new Dictionary<string, int>(def.DamageBonusVsUnitType),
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

    private static int ParseFoodPerTick(JsonElement root)
    {
        if (!root.TryGetProperty("food_source", out var food) || food.ValueKind != JsonValueKind.Object)
            return 0;
        return Math.Max(1, food.GetProperty("per_tick").GetInt32());
    }

    private static BuildingAttack? ParseAttack(JsonElement root)
    {
        if (!root.TryGetProperty("attack", out var attack) || attack.ValueKind == JsonValueKind.Null)
            return null;
        return new BuildingAttack(
            attack.GetProperty("damage").GetInt32(),
            attack.GetProperty("range").GetSingle(),
            attack.GetProperty("cooldown").GetSingle());
    }

    private static ResearchEffect[] ParseEffects(JsonElement node)
    {
        if (!node.TryGetProperty("effects", out var list) || list.ValueKind != JsonValueKind.Array)
            return Array.Empty<ResearchEffect>();
        var effects = new List<ResearchEffect>();
        foreach (var effect in list.EnumerateArray())
        {
            string Text(string name) => effect.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";
            float Number(string name, float fallback) => effect.TryGetProperty(name, out var value) ? value.GetSingle() : fallback;
            int Whole(string name) => effect.TryGetProperty(name, out var value) ? value.GetInt32() : 0;
            effects.Add(new ResearchEffect
            {
                Op = Text("op"),
                Resource = Text("resource"),
                UnitType = Text("unit_type"),
                BuildingType = Text("building_type"),
                ReplaceWith = Text("replace_with"),
                Multiplier = Number("multiplier", 1f),
                SpeedMultiplier = Number("speed_multiplier", 1f),
                CarryMultiplier = Number("carry_multiplier", 1f),
                DamageMultiplier = Number("damage_multiplier", 1f),
                HpMultiplier = Number("hp_multiplier", 1f),
                SpeedAdd = Number("speed_add", 0f),
                DamageAdd = Whole("damage_add"),
                ArmorAdd = Whole("armor_add"),
                ArmorVsRangedAdd = Whole("armor_vs_ranged_add"),
                HpAdd = Whole("hp_add"),
                RangeAdd = Number("range_add", 0f),
            });


        }
        return effects.ToArray();
    }

    private static ResourceCost ParseCost(JsonElement cost)
    {
        int Get(string name) => cost.TryGetProperty(name, out var v) ? v.GetInt32() : 0;
        return new ResourceCost(Get("food"), Get("wood"), Get("gold"), Get("stone"));
    }
}
