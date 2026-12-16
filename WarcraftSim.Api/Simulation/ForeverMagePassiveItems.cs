namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Reviewed weapon contributions in the spell-only solo Mage rotation.
/// No weapon swings, wand shots or party members are generated here.
/// </summary>
internal static class ForeverMagePassiveItems
{
    private const string Source =
        "https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/assets/database/db.json";
    private const string Melee = "Only weapon attacks can trigger this effect. Mage casts never roll it.";
    private const string Wand = "Requires a wand shot. Mage spell hits grant no mana or discount.";
    private const string Utility = "No damage, mana or cast-time benefit in the solo Mage encounter.";

    public static void Register(ForeverEquipmentItem item)
    {
        if (item.VerificationStatus is not ("observed" or "client") || item.Weapon is null)
            return;

        if (item.Id == 22589 && item.Effects is [var aura, var portal] &&
            aura.Notes.Contains("spell critical chance") && portal.Notes.Contains("Karazhan"))
        {
            // The 71346 snapshot includes +2 hit but omits the wearer's own
            // party aura. Its 2 crit points apply to spells only.
            item.Stats["spell-critical-chance-percent"] = 2m;
            aura.Kind = "static";
            aura.SpellId = 28142;
            aura.ExecutionStatus = "modeled";
            aura.Notes = "Wearer's own aura grants 2% spell crit once. Phase 2 quest 9270. Current availability unverified.";
            Inactive(portal, 28148, Utility);
        }
        else if (item.Effects is [var effect] && effect.Kind == "unsupported")
        {
            // Stat 5 in the pinned database is spell damage. Never infer it
            // from healing (stat 4) or add it to a snapshot total twice.
            (int? spell, int power, string note) = item.Id switch
            {
                276632 => (1300141, 74, Melee),
                276631 => (1300128, 32, Melee),
                2163 => (18138, 0, Melee),
                278224 => (1306933, 0, Melee),
                278461 => (1307696, 0, Melee),
                18483 => (1302348, 0, Wand),
                274425 => (1294055, 6, Wand),
                1155 => (1292652, 32, Utility),
                2042 => (1292011, 16, Utility),
                2280 => (1292546, 32, Utility),
                9452 => (11789, 36, Utility),
                228166 => ((int?)null, 98, Utility),
                251534 => (1309369, 26, Utility),
                275647 => (1297370, 32, Utility),
                287025 => (1324981, 62, Utility),
                _ => ((int?)null, 0, "")
            };
            if (note.Length == 0) return;
            if (power > 0) item.Stats["spell-power"] = power;
            if (item.Id == 2163) item.UniqueEquipped = true;
            if (item.Id is 2042 or 251534 or 275647) item.Acquisition = "quest";
            if (item.Id == 18483)
                effect.Notes = "EV-0136 reports 28 mana on a wand proc, despite the 65 mana tooltip.";
            if (item.Id == 274425) item.Acquisition = "dungeon";
            Inactive(effect, spell, note);
        }
        else return;

        if (item.Id is 22589 or 276631 or 276632)
        {
            item.Notes.Remove("Mage compatibility assumed from item type. Published class mask absent.");
            item.Notes.Add("WoWSims Forever lists Mage as the only allowed class.");
        }
        item.ImplementationStatus = "static";
        item.Notes.Add($"Solo Mage weapon review and static stats from {Source} (item {item.Id}).");
    }

    private static void Inactive(ForeverEquipmentEffectReference effect, int? spell, string note)
    {
        effect.Kind = "inactive-in-mage-dps";
        effect.SpellId = spell;
        effect.ExecutionStatus = "modeled";
        effect.Notes += " " + note;
    }
}
