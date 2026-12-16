using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using static WarcraftSim.Api.Controllers.ForeverSharedIterationsController;

namespace WarcraftSim.Api.Controllers;

[ApiController]
[Route("api/forever/character")]
public sealed class ForeverBulkUpgradesController : ControllerBase
{
    public sealed record SearchRequest(ForeverLevel60SimulationRequest Setup,
        UpgradeCandidate[] Candidates, int Iterations = 10, int MaxChanges = 3, bool Screen = false);

    [HttpPost("bulk-upgrades")]
    public async Task<IActionResult> Search([FromBody] SearchRequest request, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (request?.Setup is null)
                throw new ArgumentException("A level-60 build is required.");
            var selections = BulkUpgradeSearch.Combinations(request.Candidates, request.MaxChanges,
                request.Iterations, token, request.Screen);
            var setup = Clone(request.Setup);
            var (seed, _, _) = SetSeed(setup, null, false);
            var gear = setup.Mage?.Character?.Equipment ?? setup.Warlock?.Character?.Equipment ??
                setup.Marksmanship?.Equipment ?? setup.Survival?.Equipment ?? setup.BeastMastery?.Equipment;
            if (gear?.Items is null || gear.Items.Any(i => i?.ItemId is null ||
                !ForeverSharedEquipmentResolver.Slots.Contains(i.SlotKey)))
                throw new ArgumentException("Use catalog gear with standard slot names for the current build.");

            // Validate immutable talents, class identity and baseline once at
            // the strict shared gate. Reuse that first seed's actual result.
            // Subsequent runs only change the seed and equipped catalog IDs.
            var first = await One(setup, seed, false, token);
            var baseline = Measure(setup, seed, request.Iterations, token, first.GetProperty("sim").GetProperty("dps").GetDecimal());
            var current = gear.Items;
            var before = BulkUpgradeSearch.ActiveBonuses(current);
            var search = new BulkUpgradeSearch(request.Candidates, baseline);
            int screened = 0, screenRejected = 0;
            if (request.Screen)
            {
                var scores = new Dictionary<uint, decimal>();
                // Reserve the user's original sequence for confirmation so
                // results can be reproduced with a smaller exact search.
                foreach (var changes in selections.Where(c => c.Length > 1))
                {
                    token.ThrowIfCancellationRequested();
                    screened++;
                    try
                    {
                        gear.Items = BulkUpgradeSearch.Equip(current, request.Candidates, changes, out _);
                        scores[BulkUpgradeSearch.Mask(changes)] =
                            Measure(setup, unchecked(seed + request.Iterations), 1, token)[0];
                    }
                    catch (Exception error) when (error is ArgumentException or InvalidOperationException or SimulationEventLimitExceededException)
                    {
                        screenRejected++;
                    }
                }
                var budget = (10000 - screened) / request.Iterations - 1;
                selections = BulkUpgradeSearch.Shortlist(selections, scores, budget, token);
            }
            foreach (var changes in selections)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    gear.Items = BulkUpgradeSearch.Equip(current, request.Candidates, changes, out var removed);
                    search.Record(changes, removed, Measure(setup, seed, request.Iterations, token), before, BulkUpgradeSearch.ActiveBonuses(gear.Items));
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException or SimulationEventLimitExceededException)
                {
                    // E.g. a unique ring may need its old slot replaced at
                    // the same time. Never prune supersets of an invalid swap.
                    search.Reject(changes, error.Message);
                }
            }
            return Ok(search.Report() with { Screened = screened, ScreenRejected = screenRejected });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return StatusCode(499, new { error = "Upgrade search cancelled." });
        }
        catch (SimulationEventLimitExceededException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return BadRequest(new { error = ex.Message }); }
    }

    public sealed record BestInSlotRequest(ForeverLevel60SimulationRequest Setup, int Iterations = 5,
        bool ExcludeRaid = false, bool ExcludeClientOnly = false);

    [HttpPost("best-in-slot")]
    public async Task<IActionResult> BestInSlot([FromBody] BestInSlotRequest request, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (request?.Setup is null || request.Iterations is < 1 or > 20)
                throw new ArgumentException("Provide a level-60 build and 1–20 iterations.");
            var setup = Clone(request.Setup);
            var (seed, cls, _) = SetSeed(setup, null, false);
            var gear = setup.Mage?.Character?.Equipment ?? setup.Warlock?.Character?.Equipment ??
                setup.Marksmanship?.Equipment ?? setup.Survival?.Equipment ?? setup.BeastMastery?.Equipment;
            var race = setup.Mage?.Character?.Race ?? setup.Warlock?.Character?.Race ??
                setup.Marksmanship?.Race ?? setup.Survival?.Race ?? setup.BeastMastery?.Race;
            if (gear?.Items is null || gear.Items.Any(i => i?.ItemId is null ||
                !ForeverSharedEquipmentResolver.Slots.Contains(i.SlotKey)) || string.IsNullOrWhiteSpace(race))
                throw new ArgumentException("Choose a race and use catalog items in standard slots.");

            var equipped = gear.Items;
            var first = await One(setup, seed, false, token);
            var baseline = Measure(setup, seed, request.Iterations, token,
                first.GetProperty("sim").GetProperty("dps").GetDecimal());
            var pool = ForeverEquipmentController.Available(cls, race, 60)
                .Where(i => (!request.ExcludeRaid || i.Acquisition != "raid") &&
                            (!request.ExcludeClientOnly || i.VerificationStatus != "client"));
            decimal[] Evaluate(List<CharacterEquipmentItem> items, int runs)
            {
                if (items.SequenceEqual(equipped) && runs == baseline.Length) return baseline;
                gear.Items = items;
                return Measure(setup, seed, runs, token);
            }
            var result = BestInSlotSearch.Run(cls, equipped, pool, Evaluate, request.Iterations, token);
            var before = BulkUpgradeSearch.ActiveBonuses(equipped);
            var after = BulkUpgradeSearch.ActiveBonuses(result.Items);
            return Ok(new {
                result.BaselineDps, BestDps = result.Dps, result.StandardError, result.EligibleItems,
                Tested = result.LoadoutsTested, Invalid = result.InvalidLoadouts, result.Iterations,
                result.BudgetReached,
                Items = result.Items.Select(i => new { i.SlotKey, i.ItemId, i.EnchantSpellId, i.TemporaryEnchantSpellId }),
                LostBonuses = before.Except(after), GainedBonuses = after.Except(before)
            });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return StatusCode(499, new { error = "Best-in-slot search cancelled." });
        }
        catch (SimulationEventLimitExceededException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return BadRequest(new { error = ex.Message }); }
    }

    public sealed record ScalingRequest(ForeverLevel60SimulationRequest Setup, int Iterations = 20);
    public sealed record StatChange(string Stat, int Amount, decimal Dps, decimal Delta, decimal? StandardError);
    public sealed record ScalingReport(decimal BaselineDps, int Iterations, List<StatChange> Results);

    [HttpPost("mage-scaling")]
    public async Task<IActionResult> MageScaling([FromBody] ScalingRequest request, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            if (request?.Setup?.Mage?.Character?.Buffs?.Selections is null ||
                request.Iterations is < 1 or > 100)
                throw new ArgumentException("Provide a Mage build and 1–100 iterations.");
            var setup = Clone(request.Setup);
            var (seed, _, _) = SetSeed(setup, null, false);
            var first = await One(setup, seed, false, token);
            var baseline = Measure(setup, seed, request.Iterations, token,
                first.GetProperty("sim").GetProperty("dps").GetDecimal());
            var mean = baseline.Average();
            var rows = new List<StatChange>();
            (string Stat, int Amount)[] increments = [
                ("spell-power", 10), ("intellect", 10), ("spirit", 10), ("mp5", 10),
                ("spell-hit-chance-percent", 1), ("spell-critical-chance-percent", 1)
            ];
            foreach (var (stat, amount) in increments)
            {
                // Use a separate raw stat contribution so baseline generation
                // preserves it and normal derived stats, caps and racials apply.
                var variant = Clone(setup);
                variant.Mage!.Character.Buffs.Selections.Add(new()
                {
                    BuffKey = $"scaling-{stat}", Name = $"Scaling +{amount} {stat}",
                    Stats = new() { Values = new() { [stat] = amount } }
                });
                var samples = Measure(variant, seed, request.Iterations, token);
                var dps = samples.Average();
                rows.Add(new(stat, amount, dps, dps - mean,
                    BulkUpgradeSearch.PairedError(baseline, samples, dps - mean)));
            }
            return Ok(new ScalingReport(mean, request.Iterations, rows));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return StatusCode(499, new { error = "Stat scaling cancelled." });
        }
        catch (SimulationEventLimitExceededException ex) { return UnprocessableEntity(new { error = ex.Message }); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return BadRequest(new { error = ex.Message }); }
    }

    private static decimal[] Measure(ForeverLevel60SimulationRequest setup, int seed, int iterations,
        CancellationToken token, decimal? firstSample = null)
    {
        var samples = new decimal[iterations];
        if (firstSample.HasValue) samples[0] = firstSample.Value;
        for (int i = firstSample.HasValue ? 1 : 0; i < samples.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var run = Clone(setup);
            SetSeed(run, unchecked(seed + i), false);
            // Each runner resolves the full loadout from scratch, checking
            // slot eligibility and enchant compatibility before combat.
            samples[i] = run switch
            {
                { Mage: { } m } => new MageSimRunner().Run(m, token).Dps,
                { Warlock: { } w } => new WarlockSimRunner().Run(w, token).Dps,
                { Marksmanship: { } mm } => new MarksmanshipHunterSimRunner().Run(mm, token).Dps,
                { Survival: { } sv } => new SurvivalHunterSimRunner().Run(sv, token).Dps,
                { BeastMastery: { } bm } => new BeastMasteryHunterSimRunner().Run(bm, token).Dps,
                _ => throw new ArgumentException("Unsupported class for bulk upgrades.")
            };
        }
        return samples;
    }
}
