namespace WarcraftSim.Core.Characters.Equipment;

public sealed class CharacterEquipmentLoadout
{
    public List<CharacterEquipmentItem> Items { get; set; } = [];
    public string Biome { get; set; } = "";
    public string EnemyType { get; set; } = "";
    public List<string> Modifiers { get; set; } = [];
    // Explicit scenario assumptions stay separate from server-owned item data.
    public List<ConditionalEquipmentStats> ConditionalStats { get; set; } = [];
}

public sealed class ConditionalEquipmentStats
{
    public int ItemId { get; set; }
    public string Biome { get; set; } = "";
    public string EnemyType { get; set; } = "";
    public string Modifier { get; set; } = "";
    public Dictionary<string,decimal> Stats { get; set; } = [];
}
