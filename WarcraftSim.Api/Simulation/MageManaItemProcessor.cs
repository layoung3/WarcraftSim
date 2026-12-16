using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>Periodic equipment mana restores. Instant restores such as Celestial
/// Orb stay in ForeverEquipmentEffectProcessor. Per-run state only.</summary>
public sealed class MageManaItemProcessor : ICombatEventProcessor
{
    private sealed class Item(ForeverExecutableEquipmentEffect effect, string slot, decimal multiplier)
    {
        public readonly ForeverExecutableEquipmentEffect Effect = effect;
        public readonly string Id = effect.Key + "@" + slot;
        public readonly decimal Tick = effect.ResourceMaximum * multiplier;
        public decimal ReadyAt;
        public decimal Restored;
        public int Uses;
        public decimal IntellectLost;
        public decimal ManaCapLost;
        public decimal? WakeAt;
    }

    private readonly List<Item> _items = [];
    private readonly decimal _mindMultiplier;

    private readonly decimal _tappedMindLoss;

    public MageManaItemProcessor(MageSimRequest request, decimal? scaledTappedMindLoss = null)
    {
        _tappedMindLoss = scaledTappedMindLoss ?? 60m;
        _mindMultiplier = scaledTappedMindLoss.HasValue ? 1m : 1m + .02m * request.Talents.Rank("arcane-mind");
        var gear = request.Character.Equipment;
        var mountains = gear.Biome?.Trim().ToLowerInvariant() is "mountain" or "mountainous";
        foreach (var slot in gear.Items.OrderBy(i => i.SlotKey, StringComparer.OrdinalIgnoreCase))
        {
            if (slot.ItemId is not (11819 or 18371 or 20525)) continue;
            var effect = ForeverEquipmentEffectsCatalog.GetCatalog().Effects.Single(e =>
                e.ItemId == slot.ItemId && e.Modeled && !e.AutoUse && e.ResourceKey == "mana");
            _items.Add(new Item(effect,slot.SlotKey,slot.ItemId == 11819 && mountains ? 2m : 1m));
        }
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_items.Count == 0 || context.GetActor("mage") is not { IsAlive: true } mage) return;
        var now = context.CurrentTimeSeconds;
        var mana = mage.Resources["mana"];
        if (ev.Type == CombatEventType.EquipmentEffectActivation && ev.SourceActorKey == mage.Key)
        {
            var item = _items.Find(i => ev.AbilityKey == "equipment-" + i.Id);
            if (item == null) return;
            if (ev.EffectKey == "mana-tick")
            {
                var gained = mana.Gain(item.Tick);
                item.Restored += gained;
                if (gained > 0m)
                    context.EmitEvent(new CombatEvent {
                        TimeSeconds = now, Type = CombatEventType.ResourceChanged,
                        SourceActorKey = mage.Key, TargetActorKey = mage.Key,
                        AbilityKey = ev.AbilityKey, EffectKey = item.Id,
                        EffectDeliveryType = CombatEffectDeliveryType.Periodic,
                        Amount = gained, ResourceKey = "mana", ResourceTotalAfter = mana.Current,
                        Description = $"{item.Effect.Key} restored {gained:0.##} mana."
                    });
                return;
            }
            if (ev.EffectKey == "tapped-mind-expiry")
            {
                mage.Stats.Add("intellect", item.IntellectLost);
                mana.Maximum += item.ManaCapLost;
                return;
            }
            if (ev.EffectKey != "mana-ready") return;
            item.WakeAt = null;
        }
        else if (ev.Type != CombatEventType.SimulationStarted &&
            !(ev.Type == CombatEventType.ResourceChanged && ev.ResourceKey == "mana" &&
                ev.TargetActorKey == mage.Key && ev.Amount < 0m) &&
            !(ev.Type == CombatEventType.RotationDecision && ev.SourceActorKey == mage.Key))
            return;

        foreach (var item in _items)
        {
            var e = item.Effect;
            if (item.ReadyAt > now) continue;
            var mindtap = e.ItemId == 18371;
            var intellect = Math.Max(0m, mage.Stats.Get("intellect"));
            var loss = mindtap ? Math.Min(_tappedMindLoss, intellect) : 0m;
            // Match the level-60 Mage mana formula. Require enough headroom
            // after Tapped Mind to avoid immediately discarding restored mana.
            var capLoss = Math.Min(mana.Maximum,
                MageSimRunner.MageManaFromIntellect(intellect * _mindMultiplier) -
                MageSimRunner.MageManaFromIntellect((intellect-loss) * _mindMultiplier));
            if (mana.Maximum - mana.Current - capLoss < item.Tick * e.DurationSeconds) continue;

            var ready = mage.GetSharedCooldownReadyAt(e.SharedCooldownGroup, now);
            if (ready > now)
            {
                if (item.WakeAt is null)
                {
                    item.WakeAt = ready;
                    Schedule(context,item,ready,"mana-ready");
                }
                continue;
            }
            mage.StartSharedCooldown(e.SharedCooldownGroup,now,e.SharedCooldownSeconds);
            item.Uses++;
            item.ReadyAt = now + e.CooldownSeconds;
            Schedule(context,item,item.ReadyAt,"mana-ready");
            if (mindtap)
            {
                item.IntellectLost = loss;
                item.ManaCapLost = capLoss;
                mage.Stats.Add("intellect", -loss);
                mana.Maximum -= capLoss;
                Schedule(context,item,now + 120m,"tapped-mind-expiry");
            }
            for (var second = 1; second <= e.DurationSeconds; second++)
                Schedule(context,item,now + second,"mana-tick");
        }
    }

    private static void Schedule(SimulationContext context, Item item, decimal at, string key) =>
        context.ScheduleEvent(new CombatEvent {
            Type = CombatEventType.EquipmentEffectActivation, TimeSeconds = at,
            SourceActorKey = "mage", TargetActorKey = "mage", IsInternal = true,
            AbilityKey = "equipment-" + item.Id, EffectKey = key
        });

    public void WriteMetrics(SimulationRunResult run)
    {
        foreach (var item in _items)
        {
            var key = "equipment-" + item.Id;
            run.CustomMetrics[key + "-activations"] = item.Uses;
            run.CustomMetrics[key + "-resource"] = item.Restored;
        }
    }
}
