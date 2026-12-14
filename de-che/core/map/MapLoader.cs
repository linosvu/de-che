using System.Text.Json;
using DeChe.Core.Data;
using DeChe.Core.Models;

namespace DeChe.Core.Map;

// Đọc file bản đồ thành dữ liệu thuần. Không spawn và không gọi Godot.
public static class MapLoader
{
    public static bool TryLoad(string json, DataRegistry data, out MapDocument map, out IReadOnlyList<string> errors)
    {
        var found = new List<string>();
        map = MapDocument.Empty;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                errors = new[] { "Gốc JSON phải là object" };
                return false;
            }
            map = Read(doc.RootElement, data, found);
        }
        catch (JsonException e)
        {
            found.Add($"JSON không đọc được: {e.Message}");
        }
        errors = found;
        return found.Count == 0;
    }

    public static string ToJson(MapDocument map)
    {
        var dto = new
        {
            format = map.Format,
            id = map.Id,
            size = new { x = map.SizeX, z = map.SizeZ },
            terrain = TerrainDto(map.Terrain),
            players = map.Players.Select(p => new
            {
                slot = p.Slot,
                start = Vec(p.Start),
                villagers = p.Villagers,
                stockpile = new { food = p.Food, wood = p.Wood, gold = p.Gold, stone = p.Stone },
            }),
            buildings = map.Buildings.Select(b => new
            {
                type = b.Type,
                player = b.Player,
                x = b.Position.X,
                y = b.Position.Y,
                z = b.Position.Z,
            }),
            resources = map.Resources.Select(r => new
            {
                type = r.Type,
                x = r.Position.X,
                y = r.Position.Y,
                z = r.Position.Z,
                amount = r.Amount,
                worksite_id = r.WorksiteId,
                footprint = new[] { r.FootprintX, r.FootprintZ },
            }),
        };
        return JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
    }

    private static object Vec(SimVec3 v) => new { x = v.X, y = v.Y, z = v.Z };

    public static object? TerrainDto(MapTerrain? terrain) => terrain is null ? null : new
    {
        style = terrain.Style, seed = terrain.Seed,
        rivers = terrain.Rivers?.Select(r => new { shallow = r.Shallow, protect_bases = r.ProtectBases,
            points = r.Points.Select(p => new { x = p.X, z = p.Z, width = p.Width }) }),
    };

    public static MapTerrain? ReadTerrain(JsonElement entry, int sizeX, int sizeZ, SimVec3[] bases, List<string> errors)
    {
        string style = Str(entry, "style", errors);
        int seed = Int(entry, "seed", errors);
        if (style is not ("flat" or "hills" or "rivers")) errors.Add("Địa hình không hợp lệ");
        MapRiver[]? rivers = null;
        if (entry.TryGetProperty("rivers", out var paths) && paths.ValueKind != JsonValueKind.Null)
        {
            var list = new List<MapRiver>();
            int pointCount = 0;
            if (paths.ValueKind != JsonValueKind.Array) errors.Add("rivers phải là danh sách");
            else foreach (var path in paths.EnumerateArray())
            {
                var points = new List<RiverPoint>();
                if (path.ValueKind != JsonValueKind.Object || !path.TryGetProperty("points", out var pointEl) || pointEl.ValueKind != JsonValueKind.Array)
                { errors.Add("Sông thiếu danh sách điểm"); continue; }
                foreach (var p in pointEl.EnumerateArray())
                {
                    float x = Num(p, "x", errors), z = Num(p, "z", errors), width = Num(p, "width", errors);
                    if (!float.IsFinite(x) || !float.IsFinite(z) || !float.IsFinite(width) || width < 4 || width > 240
                        || Math.Abs(x) > sizeX * 1.5f || Math.Abs(z) > sizeZ * 1.5f) errors.Add("Điểm sông hoặc độ rộng không hợp lệ (4–240)");
                    points.Add(new RiverPoint(x, z, width));
                }
                if (points.Count < 2 || points.Count > 512) errors.Add("Sông cần từ 2 đến 512 điểm");
                pointCount += points.Count;
                list.Add(new MapRiver { Points = points.ToArray(), Shallow = path.TryGetProperty("shallow", out var shallow) && shallow.ValueKind == JsonValueKind.True,
                    ProtectBases = path.TryGetProperty("protect_bases", out var protect) && protect.ValueKind == JsonValueKind.True });
            }
            if (list.Count > 64 || pointCount > 2048) errors.Add("Tối đa 64 nét sông và 2048 điểm trên bản đồ");
            rivers = list.ToArray();
        }
        return style == "flat" && rivers is null ? null : new MapTerrain { Style = style, Seed = seed, SizeX = sizeX, SizeZ = sizeZ, Bases = bases, Rivers = rivers };
    }

    private static MapDocument Read(JsonElement root, DataRegistry data, List<string> errors)
    {
        int format = Int(root, "format", errors);
        if (format != MapDocument.CurrentFormat)
            errors.Add($"format {format} không được hỗ trợ");
        string id = Str(root, "id", errors);
        if (string.IsNullOrWhiteSpace(id))
            errors.Add("Thiếu id bản đồ");
        if (!root.TryGetProperty("size", out var sizeEl))
        {
            errors.Add("Thiếu size");
            return MapDocument.Empty;
        }
        int sizeX = Int(sizeEl, "x", errors);
        int sizeZ = Int(sizeEl, "z", errors);
        if (sizeX <= 0 || sizeZ <= 0)
            errors.Add("size phải dương");

        var players = new List<MapPlayer>();
        if (root.TryGetProperty("players", out var playerEl) && playerEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in playerEl.EnumerateArray())
            {
                if (!entry.TryGetProperty("start", out var startEl))
                {
                    errors.Add("Phe thiếu start");
                    continue;
                }
                var stock = entry.TryGetProperty("stockpile", out var stockEl) ? stockEl : default;
                players.Add(new MapPlayer(
                    Int(entry, "slot", errors),
                    new SimVec3(Num(startEl, "x", errors), Num(startEl, "y", errors), Num(startEl, "z", errors)),
                    Int(entry, "villagers", errors),
                    stock.ValueKind == JsonValueKind.Object ? Int(stock, "food", errors) : 0,
                    stock.ValueKind == JsonValueKind.Object ? Int(stock, "wood", errors) : 0,
                    stock.ValueKind == JsonValueKind.Object ? Int(stock, "gold", errors) : 0,
                    stock.ValueKind == JsonValueKind.Object ? Int(stock, "stone", errors) : 0));
            }
        }
        else
            errors.Add("Thiếu players");

        var buildings = new List<MapBuilding>();
        if (root.TryGetProperty("buildings", out var buildingEl) && buildingEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in buildingEl.EnumerateArray())
            {
                string type = Str(entry, "type", errors);
                if (!string.IsNullOrEmpty(type) && !data.TryGetBuilding(type, out _))
                    errors.Add($"Không có công trình '{type}'");
                buildings.Add(new MapBuilding(type, Int(entry, "player", errors), Point(entry, errors)));
            }
        }

        var resources = new List<MapResource>();
        if (root.TryGetProperty("resources", out var resourceEl) && resourceEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in resourceEl.EnumerateArray())
            {
                string type = Str(entry, "type", errors);
                if (!Enum.TryParse<ResourceType>(type, true, out _))
                    errors.Add($"Không có tài nguyên '{type}'");
                float fx = 1f, fz = 1f;
                if (entry.TryGetProperty("footprint", out var foot) && foot.ValueKind == JsonValueKind.Array && foot.GetArrayLength() >= 2)
                {
                    fx = NumAt(foot[0], errors);
                    fz = NumAt(foot[1], errors);
                }
                if (fx <= 0f || fz <= 0f)
                    errors.Add("footprint tài nguyên phải dương");
                int site = entry.TryGetProperty("worksite_id", out _) ? Int(entry, "worksite_id", errors) : 0;
                if (site < 0) errors.Add("worksite_id phải không âm");
                resources.Add(new MapResource(type, Point(entry, errors), Int(entry, "amount", errors), fx, fz) { WorksiteId = site });
            }
        }

        if (errors.Count > 0)
            return MapDocument.Empty;

        MapTerrain? terrain = null;
        if (root.TryGetProperty("terrain", out var terrainEl) && terrainEl.ValueKind != JsonValueKind.Null)
        {
            terrain = ReadTerrain(terrainEl, sizeX, sizeZ, buildings.Where(b => b.Type == "town_center").Select(b => b.Position).ToArray(), errors);
        }
        var map = new MapDocument(format, id, sizeX, sizeZ, players, buildings, resources) { Terrain = terrain };
        Validate(map, data, errors);
        return errors.Count == 0 ? map : MapDocument.Empty;
    }

    private static void Validate(MapDocument map, DataRegistry data, List<string> errors)
    {
        var boxes = new List<(string Label, float X, float Z, float SX, float SZ)>();
        foreach (var building in map.Buildings)
        {
            if (!data.TryGetBuilding(building.Type, out var def))
                continue;
            if (!Inside(map, building.Position, def.FootprintX, def.FootprintZ))
                errors.Add($"Công trình {building.Type} của phe {building.Player} nằm ngoài bản đồ");
            if (map.Terrain?.IsWater(building.Position.X, building.Position.Z) == true)
                errors.Add($"Sông đi qua công trình {building.Type} của phe {building.Player}");
            boxes.Add(($"nhà {building.Type}/{building.Player}", building.Position.X, building.Position.Z, def.FootprintX, def.FootprintZ));
        }
        foreach (var resource in map.Resources)
        {
            if (!Inside(map, resource.Position, resource.FootprintX, resource.FootprintZ))
                errors.Add($"Tài nguyên {resource.Type} nằm ngoài bản đồ");
            if (map.Terrain is { } terrain && !terrain.ResourceSafe(resource.Position, resource.FootprintX, resource.FootprintZ))
                errors.Add($"Tài nguyên {resource.Type} nằm trên sông hoặc chắn lối qua sông");
            boxes.Add(($"mỏ {resource.Type}", resource.Position.X, resource.Position.Z, resource.FootprintX, resource.FootprintZ));
        }
        for (int i = 0; i < boxes.Count; i++)
        {
            for (int j = i + 1; j < boxes.Count; j++)
            {
                if (Overlaps(boxes[i], boxes[j]))
                    errors.Add($"{boxes[i].Label} chồng {boxes[j].Label}");
            }
        }

        foreach (var player in map.Players)
        {
            int centers = map.Buildings.Count(b => b.Player == player.Slot && b.Type == "town_center");
            if (centers != 1)
                errors.Add($"Phe {player.Slot} phải có đúng một nhà chính, nhận {centers}");
            if (player.Villagers < 0)
                errors.Add($"Phe {player.Slot} có số dân âm");
            var home = map.Buildings.FirstOrDefault(b => b.Player == player.Slot && b.Type == "town_center");
            foreach (var spot in MapSpawner.VillagerSpots(player, home))
            {
                if (!Inside(map, spot, 0.8f, 0.8f))
                    errors.Add($"Dân phe {player.Slot} đứng ngoài bản đồ");
                if (map.Terrain?.IsWater(spot.X, spot.Z) == true)
                    errors.Add($"Dân phe {player.Slot} đứng trên sông");
                foreach (var box in boxes)
                {
                    if (Overlaps(("dân", spot.X, spot.Z, 0.8f, 0.8f), box))
                        errors.Add($"Dân phe {player.Slot} đứng trong {box.Label}");
                }
            }
        }
        foreach (var building in map.Buildings)
        {
            if (map.Players.All(p => p.Slot != building.Player))
                errors.Add($"Công trình của phe {building.Player} không có trong players");
        }

        int cap = ResourceNodePlacer.MaxNodesFor(Math.Max(map.SizeX, map.SizeZ), Math.Max(1, map.Players.Count));
        if (map.Resources.Count > cap)
            errors.Add($"Quá nhiều tài nguyên ({map.Resources.Count}/{cap})");
    }

    private static bool Inside(MapDocument map, SimVec3 point, float sizeX, float sizeZ)
    {
        float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
        return point.X - hx >= -map.SizeX * 0.5f && point.X + hx <= map.SizeX * 0.5f
            && point.Z - hz >= -map.SizeZ * 0.5f && point.Z + hz <= map.SizeZ * 0.5f
            && MathF.Abs(point.Y) <= 0.05f;
    }

    private static bool Overlaps(
        (string Label, float X, float Z, float SX, float SZ) a,
        (string Label, float X, float Z, float SX, float SZ) b) =>
        MathF.Abs(a.X - b.X) < (a.SX + b.SX) * 0.5f && MathF.Abs(a.Z - b.Z) < (a.SZ + b.SZ) * 0.5f;

    private static SimVec3 Point(JsonElement entry, List<string> errors) =>
        new(Num(entry, "x", errors), Num(entry, "y", errors), Num(entry, "z", errors));

    private static string Str(JsonElement entry, string name, List<string> errors)
    {
        if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            return value.GetString() ?? "";
        errors.Add($"Thiếu {name}");
        return "";
    }

    private static int Int(JsonElement entry, string name, List<string> errors)
    {
        // Godot JSON.stringify / parse hay ghi số nguyên thành 1.0 — TryGetInt32 từ chối số thực.
        if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number)
        {
            if (value.TryGetInt32(out int number))
                return number;
            double raw = value.GetDouble();
            if (double.IsFinite(raw) && Math.Abs(raw - Math.Round(raw)) < 1e-6
                && raw >= int.MinValue && raw <= int.MaxValue)
                return (int)Math.Round(raw);
        }
        errors.Add($"Thiếu {name}");
        return 0;
    }

    private static float Num(JsonElement entry, string name, List<string> errors)
    {
        if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty(name, out var value))
            return NumAt(value, errors);
        errors.Add($"Thiếu {name}");
        return 0f;
    }

    private static float NumAt(JsonElement value, List<string> errors)
    {
        if (value.ValueKind == JsonValueKind.Number)
            return value.GetSingle();
        errors.Add($"Số không hợp lệ: {value.ToString()}");
        return 0f;
    }
}
