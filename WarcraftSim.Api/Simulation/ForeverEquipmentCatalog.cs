using System.Text.Json;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Versioned, class-neutral Forever item/enchantment definitions. Items are
/// resolved SERVER-SIDE by numeric game ID; clients cannot supply combat stats.
/// The curated starter catalog is embedded to keep test runs deterministic.
/// </summary>
public static class ForeverEquipmentCatalog
{
    private static readonly Lazy<ForeverEquipmentCatalogDocument> Catalog = new(Load);

    public static ForeverEquipmentCatalogDocument GetCatalog() => Catalog.Value;

    private static readonly Lazy<Dictionary<int, ForeverEquipmentItem>> ById = new(
        () => Catalog.Value.Items.ToDictionary(x => x.Id));

    public static ForeverEquipmentItem FindItem(int id) =>
        ById.Value.GetValueOrDefault(id) ??
        throw new ArgumentException($"Unknown Forever catalog item ID {id}. The curated catalog is not complete.");

    public static ForeverEquipmentEnchant FindEnchant(int spellId) =>
        Catalog.Value.Enchants.FirstOrDefault(x => x.SpellId == spellId) ??
        throw new ArgumentException($"Unknown Forever enchant spell ID {spellId}.");

    /// <summary>Distinguish an off-hand weapon from other off-hand equipment.
    /// Slot alone cannot authorize a weapon enchant on a shield or held item.</summary>
    public static void ValidateEnchantTarget(ForeverEquipmentItem item,
        ForeverEquipmentEnchant enchant,string slot)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(enchant);
        if((enchant.RequiresWeapon || enchant.RequiresTwoHandedWeapon) &&
            item.Weapon is null)
            throw new ArgumentException(
                $"Enchant {enchant.SpellId} requires a weapon, but item {item.Id} in '{slot}' is not a weapon.");
        if(enchant.RequiresTwoHandedWeapon && item.Weapon?.Hand!="two-hand")
            throw new ArgumentException(
                $"Enchant {enchant.SpellId} requires a two-handed weapon, but item {item.Id} is not two-handed.");
        var shield=item.ShieldBlockValue>0m ||
            string.Equals(item.ItemSubclass,"shield",StringComparison.OrdinalIgnoreCase);
        if(enchant.RequiresShield && (slot!="off-hand" || !shield))
            throw new ArgumentException($"Enchant {enchant.SpellId} requires an equipped shield.");
        if(enchant.RequiresHeldInOffHand && (slot!="off-hand" || shield || item.Weapon is not null))
            throw new ArgumentException($"Enchant {enchant.SpellId} requires a held-in-off-hand item, not a shield or weapon.");

    }

    /// <summary>Resolves the curated item IDs into the already tested shared
    /// equipment-stat pipeline and sets actual weapon speed/damage. The original
    /// incoming request is never mutated, so imported setups remain repeatable.</summary>
    public static WarriorSimRequest ResolveWarriorLoadout(WarriorSimRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.EquipmentMode != "catalog")
            throw new ArgumentException("Catalog resolution requires EquipmentMode='catalog'.");
        if (request.Gear is null || request.Gear.Count > 17)
            throw new ArgumentException("A catalog loadout supports at most 17 equipment slots.");

        var resolved = request.ShallowCopy();
        resolved.EquipmentMode = "gear-bonuses";
        resolved.Gear = [];
        var slots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var uniqueIds = new HashSet<int>();
        var equippedSets = new Dictionary<string, List<WarriorGearEntry>>(StringComparer.OrdinalIgnoreCase);
        ForeverEquipmentItem? main = null;
        ForeverEquipmentItem? off = null;
        decimal mainDamageEnchant = 0m, offDamageEnchant = 0m;

        foreach (var selection in request.Gear)
        {
            if (selection is null || string.IsNullOrWhiteSpace(selection.Slot) ||
                !slots.Add(selection.Slot))
                throw new ArgumentException("Catalog equipment must have a unique, nonempty slot.");
            // Deliberate Custom option in the catalog picker: a non-weapon
            // item may carry locally supplied static stats. Catalog items, by
            // contrast, must always use the server-owned item data.
            if (selection.ItemId is null &&
                string.Equals(selection.ItemKey, "custom-" + selection.Slot,
                    StringComparison.OrdinalIgnoreCase))
            {
                if (selection.Slot is "main-hand" or "off-hand" ||
                    selection.EnchantSpellId is not null ||
                    (selection.SetBonusStats?.Count ?? 0) != 0 ||
                    string.IsNullOrWhiteSpace(selection.Name))
                    throw new ArgumentException("Custom equipment requires a name, is not a weapon, and cannot fake a catalog enchant or set bonus.");
                resolved.Gear.Add(new WarriorGearEntry
                {
                    Slot = selection.Slot, ItemKey = selection.ItemKey,
                    Name = selection.Name,
                    Stats = new Dictionary<string, decimal>(selection.Stats ?? new(),
                        StringComparer.OrdinalIgnoreCase),
                    EnchantName = selection.EnchantName,
                    EnchantStats = new Dictionary<string, decimal>(
                        selection.EnchantStats ?? new(), StringComparer.OrdinalIgnoreCase)
                });
                continue;
            }
            if (selection.ItemId is not int itemId || itemId <= 0)
                throw new ArgumentException($"Catalog slot '{selection.Slot}' requires a real item ID.");
            if ((selection.Stats?.Count ?? 0) != 0 || (selection.EnchantStats?.Count ?? 0) != 0 ||
                (selection.SetBonusStats?.Count ?? 0) != 0)
                throw new ArgumentException("Catalog selections cannot override server-owned item, enchant, or set-bonus stats.");
            var item = FindItem(itemId);
            ForeverPaladinEquipmentCatalog.ValidateReviewedExecutionScope(item,"warrior");
            if (!item.AllowedSlots.Contains(selection.Slot, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"{item.Name} cannot be equipped in '{selection.Slot}'.");
            if (item.RequiredLevel > request.Level)
                throw new ArgumentException($"{item.Name} requires level {item.RequiredLevel}.");
            if (item.AllowedClasses.Count > 0 &&
                !item.AllowedClasses.Contains("warrior", StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"{item.Name} cannot be used by warrior.");
            if (item.AllowedFactions.Count > 0)
            {
                var faction = ForeverRaceFactions.GetFaction(request.Race);
                if (faction is null || !item.AllowedFactions.Contains(faction, StringComparer.OrdinalIgnoreCase))
                    throw new ArgumentException($"{item.Name} is available only to {string.Join(" / ", item.AllowedFactions)} characters; race '{request.Race}' does not qualify.");
            }
            if (item.UniqueEquipped && !uniqueIds.Add(item.Id))
                throw new ArgumentException($"{item.Name} is unique-equipped and cannot be used twice.");

            var gear = new WarriorGearEntry
            {
                Slot = selection.Slot,
                ItemKey = $"forever-item-{item.Id}",
                ItemId = item.Id,
                Name = item.Name,
                Stats = new Dictionary<string, decimal>(item.Stats, StringComparer.OrdinalIgnoreCase)
            };
            if (selection.EnchantSpellId is int enchantId)
            {
                var enchant = FindEnchant(enchantId);
                if (!enchant.Modeled || enchant.IsTemporary || enchant.SpellId==CasterRevelation.EnchantId)
                    throw new ArgumentException($"{enchant.Name} is not executable as a permanent enchant; temporary enhancements require their separate shared selection.");
                if (!enchant.AllowedSlots.Contains(selection.Slot, StringComparer.OrdinalIgnoreCase))
                    throw new ArgumentException($"{enchant.Name} cannot enchant '{selection.Slot}'.");
                ValidateEnchantTarget(item,enchant,selection.Slot);
                gear.EnchantSpellId = enchantId;
                gear.EnchantName = enchant.Name;
                gear.EnchantStats = new Dictionary<string, decimal>(enchant.Stats, StringComparer.OrdinalIgnoreCase);
                if (selection.Slot.Equals("main-hand", StringComparison.OrdinalIgnoreCase))
                    mainDamageEnchant = enchant.WeaponDamageBonus;
                if (selection.Slot.Equals("off-hand", StringComparison.OrdinalIgnoreCase))
                    offDamageEnchant = enchant.WeaponDamageBonus;
            }
            if (!string.IsNullOrWhiteSpace(item.SetKey))
            {
                if (!equippedSets.TryGetValue(item.SetKey, out var members))
                    equippedSets.Add(item.SetKey, members = []);
                members.Add(gear);
            }
            if (selection.Slot.Equals("main-hand", StringComparison.OrdinalIgnoreCase)) main = item;
            if (selection.Slot.Equals("off-hand", StringComparison.OrdinalIgnoreCase)) off = item;
            resolved.Gear.Add(gear);
        }

        var mainWeapon = main?.Weapon ??
            throw new ArgumentException("A catalog Warrior loadout requires an equipped main-hand weapon.");
        if (off is not null && (mainWeapon.Hand == "two-hand" ||
            (off.Weapon?.Hand != "one-hand" && off.ShieldBlockValue <= 0m)))
            throw new ArgumentException("Two-handed weapons cannot be paired with an off-hand; only one-handed weapons or shields are valid off-hands.");

        foreach (var set in GetCatalog().Sets)
        {
            if (set.Modeled && equippedSets.TryGetValue(set.Key, out var members) && members.Count >= set.RequiredPieces)
            {
                members[0].SetBonusName = $"{set.Name} ({set.RequiredPieces})";
                members[0].SetBonusStats = new Dictionary<string, decimal>(set.Stats, StringComparer.OrdinalIgnoreCase);
            }
        }

        resolved.MainHandWeaponType = mainWeapon.Type;
        resolved.OffHandWeaponType = off?.Weapon?.Type ?? "";
        resolved.MainHandMinimumDamage = mainWeapon.MinimumDamage + mainDamageEnchant;
        resolved.MainHandMaximumDamage = mainWeapon.MaximumDamage + mainDamageEnchant;
        resolved.MainHandSpeedSeconds = mainWeapon.SpeedSeconds;
        resolved.IsTwoHanded = mainWeapon.Hand == "two-hand";
        resolved.ShieldEquipped = off?.ShieldBlockValue > 0m;
        if (resolved.ShieldEquipped)
        {
            resolved.ShieldIntrinsicBlockValue = off!.ShieldBlockValue;
            resolved.PlayerBlockValue = request.TankStatMode == "derived"
                ? off!.ShieldBlockValue : request.PlayerBlockValue + off!.ShieldBlockValue;
        }
        resolved.DualWield = off?.Weapon is not null;
        if (off?.Weapon is { } offWeapon)
        {
            resolved.OffHandMinimumDamage = offWeapon.MinimumDamage + offDamageEnchant;
            resolved.OffHandMaximumDamage = offWeapon.MaximumDamage + offDamageEnchant;
            resolved.OffHandSpeedSeconds = offWeapon.SpeedSeconds;
        }
        return resolved;
    }

    /// <summary>
    /// Opt-in, fail-closed reviewed catalog overlay; caller must pin exact bytes.
    /// File is read only at startup; shared stat resolver stays authoritative.
    /// </summary>
    public static ForeverEquipmentCatalogDocument LoadApprovedLocalManifest(
        ForeverEquipmentCatalogDocument baseline,string path,string expectedSha256)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        if(string.IsNullOrWhiteSpace(path) ||
           string.IsNullOrWhiteSpace(expectedSha256) ||
           expectedSha256.Length!=64 ||
           !expectedSha256.All(Uri.IsHexDigit))
            throw new InvalidOperationException("Approved equipment manifest requires an absolute path and 64-digit SHA-256.");
        if(!Path.IsPathFullyQualified(path) || !File.Exists(path))
            throw new InvalidOperationException("Approved equipment manifest must exist at a fully qualified local file path.");
        var data=File.ReadAllBytes(path);
        var actual=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
        if(!actual.Equals(expectedSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Approved equipment manifest SHA-256 does not match the pinned bytes.");
        var result=ForeverEquipmentSnapshotPipeline.Import(
            System.Text.Encoding.UTF8.GetString(data),baseline);
        return result.Catalog;
    }

    /// <summary>
    /// Fail closed on catalog identifier collisions before any additive source is merged.
    /// Item IDs and enchant application SpellIds are distinct namespaces. CP171
    /// approved item overrides are already reconciled by SnapshotPipeline.Import.
    /// </summary>
    public static void ValidateAdditiveIdentifiers(
        ForeverEquipmentCatalogDocument baseline,ForeverEquipmentEffectsDocument overlay)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(overlay);
        var itemIds=new HashSet<int>();
        foreach(var item in baseline.Items)
            if(item is null || item.Id<=0 || !itemIds.Add(item.Id))
                throw new InvalidOperationException(
                    $"Baseline catalog contains duplicate or invalid item ID {item?.Id}.");
        foreach(var item in overlay.Items)
            if(item is null || item.Id<=0 || !itemIds.Add(item.Id))
                throw new InvalidOperationException(
                    $"CP172 item ID {item?.Id} duplicates an existing registered item.");
        var enchantSpellIds=new HashSet<int>();
        foreach(var enchant in baseline.Enchants)
            if(enchant is null || enchant.SpellId<=0 || !enchantSpellIds.Add(enchant.SpellId))
                throw new InvalidOperationException(
                    $"Baseline catalog contains duplicate or invalid enchant spell ID {enchant?.SpellId}.");
        foreach(var enchant in overlay.Enchants)
            if(enchant is null || enchant.SpellId<=0 || !enchantSpellIds.Add(enchant.SpellId))
                throw new InvalidOperationException(
                    $"CP172 enchant spell ID {enchant?.SpellId} duplicates an existing registered enchant.");
    }

    private static ForeverEquipmentCatalogDocument Load()
    {
        var assembly = typeof(ForeverEquipmentCatalog).Assembly;
        var name = assembly.GetManifestResourceNames().Single(x =>
            x.EndsWith("forever-equipment-v1.json", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(name) ??
            throw new InvalidOperationException("Embedded Forever equipment catalog not found.");
        var document = JsonSerializer.Deserialize<ForeverEquipmentCatalogDocument>(stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ??
            throw new InvalidOperationException("Forever equipment catalog is empty.");
        var reviewName = assembly.GetManifestResourceNames().SingleOrDefault(x =>
            x.EndsWith("forever-equipment-cp171-reviewed.json", StringComparison.OrdinalIgnoreCase));
        if (reviewName is not null)
        {
            using var reviewStream = assembly.GetManifestResourceStream(reviewName) ??
                throw new InvalidOperationException("Embedded approved CP171 equipment snapshot missing.");
            using var reader = new StreamReader(reviewStream);
            document = ForeverEquipmentSnapshotPipeline.ImportEmbeddedLegacySnapshot(reader.ReadToEnd(), document).Catalog;
        }
        // The CP172 source document extends (rather than replaces) CP171.
        // All IDs remain server-owned and all imported client fields remain
        // checked by the existing resolver.
        var cp172=ForeverEquipmentEffectsCatalog.GetCatalog();
        ValidateAdditiveIdentifiers(document,cp172);
        document.Items.AddRange(cp172.Items);
        document.Enchants.AddRange(cp172.Enchants);
        document.CatalogVersion=cp172.CatalogVersion;
        // A separate, small published-client evidence route. Its exact records
        // are pinned independently; it never relabels legacy unknown masks or
        // weakens the public ItemSparse manifest/review gate.
        var published=ForeverPublishedEquipmentCatalog.CreateCatalog();
        ValidateAdditiveIdentifiers(document,new(){Items=published.Items});
        document.Items.AddRange(published.Items);
        document.Sets.AddRange(published.Sets);
        document.CatalogVersion=published.CatalogVersion;
        var paladin=ForeverPaladinEquipmentCatalog.CreateCatalog();
        ValidateAdditiveIdentifiers(document,new(){Items=paladin.Items});
        document.Items.AddRange(paladin.Items);
        document.Sets.AddRange(paladin.Sets);
        // CP174 display-only, pinned beta references. This never changes stats,
        // equip eligibility, or combat mechanics. Exact ID and name required.
        var iconName=assembly.GetManifestResourceNames().Single(x=>
            x.EndsWith("forever-equipment-icons-cp174-provisional.json",StringComparison.OrdinalIgnoreCase));
        using(var iconStream=assembly.GetManifestResourceStream(iconName) ??
            throw new InvalidOperationException("Pinned CP174 icon reference missing."))
        {
            using var iconDocument=JsonDocument.Parse(iconStream);
            var rows=iconDocument.RootElement.GetProperty("candidates").EnumerateArray();
            foreach(var row in rows)
            {
                var id=row.GetProperty("itemId").GetInt32();
                var nameText=row.GetProperty("itemName").GetString();
                var key=row.GetProperty("iconKey").GetString();
                var item=document.Items.SingleOrDefault(x=>x.Id==id &&
                    string.Equals(x.Name,nameText,StringComparison.OrdinalIgnoreCase));
                if(item is null || string.IsNullOrWhiteSpace(key) ||
                   !System.Text.RegularExpressions.Regex.IsMatch(key,@"^[a-z0-9_]+$"))
                    continue;
                item.IconKey=key;
                item.IconSourceStatus="pinned-forever-beta-provisional";
            }
        }
        ForeverEquipmentIconCatalog.ApplyEmbedded(document);
        // Optional LOCAL approved manifest for later client builds. Exact input
        // hash is required; no network access or per-class gear databases.
        var approvedPath = Environment.GetEnvironmentVariable("WARCRAFTSIM_FOREVER_APPROVED_MANIFEST");
        if (!string.IsNullOrWhiteSpace(approvedPath))
        {
            var approvedDigest = Environment.GetEnvironmentVariable("WARCRAFTSIM_FOREVER_APPROVED_SHA256");
            document = LoadApprovedLocalManifest(document, approvedPath, approvedDigest ?? "");
        }
        using (var enchantStream = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames()
            .Single(x => x.EndsWith("forever-enchants-71427.json", StringComparison.Ordinal)))!)
        using (var json = JsonDocument.Parse(enchantStream))
        {
            var root = json.RootElement;
            foreach (var enchant in root.GetProperty("enchants").Deserialize<List<ForeverEquipmentEnchant>>(JsonSerializerOptions.Web)!)
            {
                enchant.SourceBuild = root.GetProperty("build").GetString()!;
                enchant.SourceUrl = root.GetProperty("sourceUrl").GetString()!;
                enchant.DataConfidence = "provisional";
                enchant.SourceStatus = "published-profession-tooltip";
                enchant.VerificationStatus = "published-profession-tooltip";
                enchant.ImplementationStatus = enchant.SpellId==CasterRevelation.EnchantId
                    ? "partially-implemented" : enchant.Modeled ? "static" : "not-modeled";
                document.Enchants.Add(enchant);
            }
        }
        ForeverMageCatalog.Register(document);
        ForeverWarlockCatalog.Register(document);
        foreach(var sourceEffect in cp172.Effects.Where(x=>x.ItemId is not null))
        {
            var sourceItem=document.Items.FirstOrDefault(x=>x.Id==sourceEffect.ItemId);
            if(sourceItem is null)
                throw new InvalidOperationException($"Equipment effect {sourceEffect.Key} references unknown item {sourceEffect.ItemId}.");
            // The earlier accessory snapshot lacked a linked spell and used
            // a historical passive amount. Keep the phase 2 review isolated.
            if (sourceEffect.ItemId == 23046 && sourceEffect.SpellId == 28779 &&
                sourceItem.SourceBuild == "1.60.1.70425")
            {
                sourceItem.Stats["spell-power"] = 40m;
                sourceItem.SourceUrl = sourceEffect.SourceUrl;
                sourceItem.SourceBuild = sourceEffect.SourceBuild;
                sourceItem.VerificationStatus = "client";
                sourceItem.SourceStatus = "published-forever-item";
                sourceItem.SnapshotDate = "";
                sourceItem.DataConfidence = "provisional";
                sourceItem.ImplementationStatus = "dynamic";
                sourceItem.Notes = ["Phase 2 values. Current acquisition unverified."];
                sourceItem.Effects = [new() {
                    Kind=sourceEffect.Kind, SpellId=sourceEffect.SpellId, Notes=sourceEffect.Description
                }];
            }
            // Mage snapshot rows carry tooltip text, without spell IDs. Only
            // bind reviewed single-effect items from an executable snapshot.
            if(sourceItem.MageSnapshot && sourceItem.VerificationStatus is "observed" or "client" &&
               sourceItem.Effects.Count==1 && sourceEffect.Modeled && sourceEffect.SpellId.HasValue)
            {
                var reference=sourceItem.Effects.Single();
                reference.SpellId=sourceEffect.SpellId;
                reference.Kind=sourceEffect.Kind;
                sourceItem.ImplementationStatus="dynamic";
                sourceItem.UniqueEquipped=true;
                if(sourceItem.Id==13968) sourceItem.Acquisition="quest";
                sourceItem.Notes.Add(sourceEffect.Description);
            }
            foreach(var linked in sourceItem.Effects.Where(x=>x.SpellId==sourceEffect.SpellId &&
                sourceEffect.SpellId.HasValue))
                linked.ExecutionStatus=sourceEffect.Modeled?"modeled":"not-modeled";
        }
        if (document.Items.Select(x => x.Id).Distinct().Count() != document.Items.Count ||
            document.Enchants.Select(x => x.SpellId).Distinct().Count() != document.Enchants.Count)
            throw new InvalidOperationException("The equipment catalog contains duplicate item or enchant IDs.");
        if (document.Items.Any(x => x.AllowedFactions.Any(y => y is not ("horde" or "alliance"))) ||
            document.Items.Any(x => !string.IsNullOrEmpty(x.SetKey) &&
                document.Sets.All(set => !set.Key.Equals(x.SetKey, StringComparison.OrdinalIgnoreCase))))
            throw new InvalidOperationException("Equipment catalog contains an unknown faction or set definition.");
        return document;
    }
}

public sealed class ForeverEquipmentCatalogDocument
{
    public string CatalogVersion { get; set; } = "";
    public string Scope { get; set; } = "";
    public List<ForeverEquipmentItem> Items { get; set; } = [];
    public List<ForeverEquipmentEnchant> Enchants { get; set; } = [];
    public List<ForeverEquipmentSetBonus> Sets { get; set; } = [];
}

public sealed class ForeverEquipmentItem
{
    public string Acquisition { get; set; } = "unknown";
    [System.Text.Json.Serialization.JsonIgnore]
    internal bool MageSnapshot { get; set; }
    internal bool MageExecutable => ImplementationStatus is "static" or "dynamic" &&
        Effects.All(e=>e.ExecutionStatus=="modeled");
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int RequiredLevel { get; set; }
    public List<string> AllowedSlots { get; set; } = [];
    public bool UniqueEquipped { get; set; }
    public string UniqueEquippedGroup { get; set; } = "";
    public List<string> AllowedClasses { get; set; } = [];
    // Historical proficiency-derived lists are not restriction evidence.
    // Null is unknown/pending evidence, not a permanent class prohibition.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ForeverEquipmentClassRestrictionEvidence? ClassRestrictionEvidence { get; set; }
    public string Quality { get; set; } = "";
    public string ItemClass { get; set; } = "";
    public string ItemSubclass { get; set; } = "";
    public string BindType { get; set; } = "";
    public string SourceBuild { get; set; } = "";
    public string VerificationStatus { get; set; } = "";
    public string DataConfidence { get; set; } = "";
    public string ImplementationStatus { get; set; } = "";
    // Optional only when a pinned client ItemAppearance join or in-game read
    // identifies the exact icon. Null is an intentional, safe fallback.
    public int? IconFileDataId { get; set; }
    public string? IconKey { get; set; }
    public string IconSourceStatus { get; set; } = "";
    public string SnapshotDate { get; set; } = "";
    // Empty = any faction. A restriction is checked against the selected race,
    // including when race-base stat mode is not enabled.
    public List<string> AllowedFactions { get; set; } = [];
    public string? SetKey { get; set; }
    public Dictionary<string, decimal> Stats { get; set; } = new();
    public ForeverEquipmentWeapon? Weapon { get; set; }
    public decimal ShieldBlockValue { get; set; }

    public string SourceUrl { get; set; } = "";
    public string SourceStatus { get; set; } = "";
    public List<string> Notes { get; set; } = [];
    // Linked spell/equip/proc metadata, not automatically executable combat bonuses.
    public List<ForeverEquipmentEffectReference> Effects { get; set; } = [];

    internal ForeverEquipmentItem WithSlots(List<string> slots)
    {
        var result=(ForeverEquipmentItem)MemberwiseClone();
        result.AllowedSlots=slots;
        return result;
    }
}

/// <summary>Pinned ItemSparse restriction evidence, not independent in-game
/// certification. Sentinel semantics remain unknown in new intake.</summary>
public sealed class ForeverEquipmentClassRestrictionEvidence
{
    public int ItemId { get; set; }
    public string SourceKind { get; set; } = "";
    public long? RawMask { get; set; }
    public string Status { get; set; } = "unknown";
    public string DataConfidence { get; set; } = "unknown";
    public List<string> SourceAllowedClasses { get; set; } = [];
    public string SourceBuild { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string SourceSha256 { get; set; } = "";

    private static readonly IReadOnlyDictionary<string,long> ClassBits =
        new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase) {
            ["warrior"]=1L<<0,["paladin"]=1L<<1,["hunter"]=1L<<2,
            ["rogue"]=1L<<3,["priest"]=1L<<4,["shaman"]=1L<<6,
            ["mage"]=1L<<7,["warlock"]=1L<<8,["druid"]=1L<<10
        };

    internal static bool IsSha256(string? value)=>value is {Length:64} &&
        value.All(Uri.IsHexDigit);

    // This checks consistency only. Public intake additionally requires the
    // existing reviewed manifest's source pins; a hash string is not authority.
    internal bool IsConsistentWith(ForeverEquipmentItem item)
    {
        // A second narrow review route admits exact positive class-bit records.
        // It does not relax the original ItemSparse or four-record manifest.
        if(SourceKind==ForeverPaladinEquipmentCatalog.EvidenceKind)
            return ForeverPaladinEquipmentCatalog.MatchesReviewedItem(item,this);
        if(ItemId!=item.Id || SourceKind is not ("client-item-sparse" or ForeverPublishedEquipmentCatalog.EvidenceKind) || Status!="restricted" ||
           DataConfidence!="provisional" || RawMask is not >0 ||
           (RawMask.Value & ~ClassBits.Values.Sum())!=0 ||
           SourceBuild!=item.SourceBuild || string.IsNullOrWhiteSpace(SourceBuild) ||
           !Uri.TryCreate(SourceUrl,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps ||
           string.IsNullOrWhiteSpace(uri.Host) || !IsSha256(SourceSha256) ||
           SourceAllowedClasses is null || item.AllowedClasses is null || item.AllowedClasses.Count==0)
            return false;
        if(SourceKind==ForeverPublishedEquipmentCatalog.EvidenceKind &&
           !ForeverPublishedEquipmentCatalog.MatchesReviewedItem(item,this))return false;
        if((item.SourceStatus=="reviewed-published-forever-client-record" ||
            item.VerificationStatus=="published-client-record") &&
           SourceKind!=ForeverPublishedEquipmentCatalog.EvidenceKind)return false;
        var decoded=ClassBits.Where(x=>(RawMask.Value&x.Value)!=0)
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(SourceAllowedClasses.Count!=decoded.Count || !decoded.SetEquals(SourceAllowedClasses))return false;
        // Source restrictions and class proficiency are separate. Effective
        // classes must be exactly their intersection, never an invented list.
        var effective=decoded.Where(x=>
            !string.Equals(item.ItemClass,"armor",StringComparison.OrdinalIgnoreCase) ||
            ForeverSharedEquipmentResolver.CanEquipArmorClass(x,item.ItemSubclass))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return item.AllowedClasses.Count==effective.Count && effective.SetEquals(item.AllowedClasses);
    }
}

public sealed class ForeverEquipmentWeapon
{
    public string Hand { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal MinimumDamage { get; set; }
    public decimal MaximumDamage { get; set; }
    public decimal SpeedSeconds { get; set; }
}

public sealed class ForeverEquipmentEnchant
{
    public int SpellId { get; set; }
    public int? ClientEnchantId { get; set; }
    public string SourceBuild { get; set; } = "";
    public string VerificationStatus { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Modeled { get; set; } = true;
    public bool IsTemporary { get; set; }
    public bool RequiresWeapon { get; set; }
    public bool RequiresTwoHandedWeapon { get; set; }
    public bool RequiresShield { get; set; }
    public bool RequiresHeldInOffHand { get; set; }
    // Independent source confidence and mechanical implementation metadata.
    public string DataConfidence { get; set; } = "";
    public string ImplementationStatus { get; set; } = "";
    public string SourceReviewedAt { get; set; } = "";
    public decimal DurationSeconds { get; set; }
    public List<string> AllowedSlots { get; set; } = [];
    public Dictionary<string, decimal> Stats { get; set; } = new();
    public decimal WeaponDamageBonus { get; set; }
    public string SourceUrl { get; set; } = "";
    public string SourceStatus { get; set; } = "";
    public List<string> Notes { get; set; } = [];
}

public sealed class ForeverEquipmentSetBonus
{
    public string DataConfidence { get; set; } = "";
    public string ImplementationStatus { get; set; } = "";
    public string SourceBuild { get; set; } = "";
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public int RequiredPieces { get; set; }
    public bool Modeled { get; set; } = true;
    public string Notes { get; set; } = "";
    public Dictionary<string, decimal> Stats { get; set; } = new();
    public string SourceUrl { get; set; } = "";
}
