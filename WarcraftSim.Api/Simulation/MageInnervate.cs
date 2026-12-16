using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Api.Simulation;

internal sealed class MageInnervate : ICombatEventProcessor
{
    private static readonly decimal Duration = ForeverDruidSharedCooldowns.CreateInnervate()
        .Effects.Single().DurationSeconds!.Value;
    private readonly decimal[] _starts;
    private readonly AuraManager _auras;
    private readonly SimulationActorState _mage;
    private readonly FiveSecondManaRegenerationProcessor _regen;

    public MageInnervate(MageSimRequest request, AuraManager auras, SimulationActorState mage,
        FiveSecondManaRegenerationProcessor regen)
    {
        if (request.InnervateAtSeconds is null or { Count: > 20 } ||
            request.InnervateAtSeconds.Any(t => t < 0 || t >= request.DurationSeconds))
            throw new ArgumentException("Enter up to 20 Innervate times within the fight.");
        _starts = request.InnervateAtSeconds.Order().ToArray();
        _auras = auras;
        _mage = mage;
        _regen = regen;
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_starts.Length == 0) return;
        if (ev.Type == CombatEventType.SimulationStarted)
        {
            for (var i = 0; i < _starts.Length; i++)
                context.ScheduleEvent(new CombatEvent {
                    TimeSeconds = _starts[i], Type = CombatEventType.RotationDecision,
                    SourceActorKey = $"external-druid-{i}", TargetActorKey = _mage.Key,
                    EffectKey = "external-innervate", IsInternal = true
                });
        }
        if (ev.Type == CombatEventType.RotationDecision && ev.EffectKey == "external-innervate")
            _auras.ApplyAura(context, _mage, new AuraDefinition {
                Key = "druid-innervate", Name = "Innervate", DurationSeconds = Duration
            }, ev.SourceActorKey!, "innervate", "innervate-regen");
    }

    // Forecast the union of supported intervals. Two overlapping auras
    // extend coverage without multiplying Spirit regeneration twice.
    public decimal Forecast(decimal from, decimal to)
    {
        if (_starts.Length == 0) return _mage.Resources["mana"].RegenerationPerSecond * (to - from);
        decimal covered = 0, cursor = from;
        foreach (var start in _starts)
        {
            if (start >= to) break;
            var end = Math.Min(to, start + Duration);
            covered += Math.Max(0m, end - Math.Max(cursor, start));
            cursor = Math.Max(cursor, end);
        }
        return _regen.NormalRate * (to - from - covered) + _regen.InnervatedRate * covered;
    }
}
