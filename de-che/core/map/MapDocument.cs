using DeChe.Core.Models;

namespace DeChe.Core.Map;

public sealed record MapPlayer(int Slot, SimVec3 Start, int Villagers, int Food, int Wood, int Gold, int Stone);

public sealed record MapBuilding(string Type, int Player, SimVec3 Position);

public sealed record MapResource(string Type, SimVec3 Position, int Amount, float FootprintX, float FootprintZ)
{
    public int WorksiteId { get; init; }
}

public sealed record MapDocument(
    int Format,
    string Id,
    int SizeX,
    int SizeZ,
    IReadOnlyList<MapPlayer> Players,
    IReadOnlyList<MapBuilding> Buildings,
    IReadOnlyList<MapResource> Resources)
{
    public MapTerrain? Terrain { get; init; }
    public const int CurrentFormat = 1;

    public static MapDocument Empty { get; } = new(CurrentFormat, "", 0, 0, [], [], []);
}
