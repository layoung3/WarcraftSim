namespace WarcraftSim.Api.Simulation;

/// <summary>Single-effect items from the Mage snapshot, checked against the
/// Forever item database. Utility-only bonuses stay visible in the tooltip.</summary>
internal static class ForeverMageCasterEquipment
{
    public const string PotionBonus = "mage-potion-bonus-percent";

    public static void Register(ForeverEquipmentItem item)
    {
        // The original snapshot omitted Sageblade's weapon spell damage.
        // WoWSims Forever 7f10bcf scalingOptions[0].stats[5] is the damage
        // component. Index 4 is healing and must not be added a second time.
        if (item.Id == 22383) item.Stats["spell-power"] = 94m;
        if (item.Effects is not [var effect] || effect.Kind != "unsupported") return;
        var spell = item.Id switch {
            13503 => 17619, 278501 => 1306900,
            // Resistance to crowd control, falling, bleeds or drowning.
            3748 => 1292150, 18345 => 19786, 21517 => 26208, 22257 => 1300755,
            270095 => 1324578, 273089 => 1291758, 278236 => 1306362,
            280081 => 1301126, 280213 => 1306680, 286998 => 1324752,
            // Utility casts unavailable in the solo DPS rotation.
            7720 => 1293540, 11625 => 1300754, 12532 => 16470, 19601 => 24429,
            // Debuffs on enemy attack power or cast time.
            18396 => 1302342, 275630 => 1297082,
            _ => 0
        };
        if (spell == 0) return;

        if (item.Id is 13503 or 18345 or 19601 or 22257 or 280213)
            item.UniqueEquipped = true;
        if (item.Id == 13503) item.Stats[PotionBonus] = 20m;
        if (item.Id == 278501) item.Stats["mage-execute-crit-percent"] = 6m;
        // Weapons omit their spell damage in the original snapshot. WoWSims
        // scalingOptions[0].stats[5] is the damage component.
        if (item.Id == 18396) item.Stats["spell-power"] = 72m;
        if (item.Id == 12532) item.Stats["spell-power"] = 64m;

        effect.SpellId = spell;
        effect.ExecutionStatus = "modeled";
        item.ImplementationStatus = "static";
        effect.Kind = item.Id is 13503 or 278501 ? "static" : "inactive-in-mage-dps";
        if (effect.Kind == "inactive-in-mage-dps")
            effect.Notes += " Solo Mage DPS uses the passive stats only. This utility effect is inactive.";
        if (item.Id == 13503)
            effect.Notes += " Assumes profession eligibility. Only prepared mana and healing potions benefit.";
        item.Notes.Add("Mage review from https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json");
    }
}
