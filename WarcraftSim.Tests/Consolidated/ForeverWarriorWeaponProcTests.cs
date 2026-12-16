using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarriorWeaponProcTests
{
    [Theory]
    [InlineData(647, 17152, 1)]
    [InlineData(811, 18104, 1.9)]
    [InlineData(11803, 18086, 2)]
    [InlineData(13053, 18211, 0.75)]
    [InlineData(17068, 1305398, 1.95)]
    public void WeaponEffectsAreSourcedAndRestrictedToWarrior(int id, int spellId, double ppm)
    {
        var gear = new CharacterEquipmentLoadout { Items = [new() { SlotKey="main-hand", ItemId=id }] };
        var resolved = ForeverSharedEquipmentResolver.Resolve(gear, "warrior");
        var effect = Assert.Single(ForeverEquipmentEffectsCatalog.Select(resolved.Loadout));
        Assert.Equal(spellId, effect.SpellId);
        Assert.Equal((decimal)ppm, effect.ProcsPerMinute);
        Assert.Equal("melee-hit", effect.Trigger);
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(gear, "mage"));
    }

    [Fact]
    public void MainHandOnlyAndTwoHandedWeaponsRejectIllegalCombinations()
    {
        var r = new WarriorSimRequest { EquipmentMode="catalog", Level=60,
            Gear=[new(){Slot="main-hand",ItemId=17068},new(){Slot="off-hand",ItemId=811}] };
        Assert.Throws<ArgumentException>(()=>ForeverEquipmentCatalog.ResolveWarriorLoadout(r));
        r.Gear[0].ItemId=647;
        r.Gear[1].ItemId=17068;
        Assert.Throws<ArgumentException>(()=>ForeverEquipmentCatalog.ResolveWarriorLoadout(r));
    }

    [Fact]
    public void WarriorAutoAttacksRollOnlyTheirOwnWeaponProc()
    {
        var request = new WarriorSimRequest {
            Preset="fury", EquipmentMode="catalog", Iterations=1, DurationSeconds=300m,
            Seed=175905, CaptureRepresentativeTimeline=true, TargetLevel=60, TargetArmor=0m,
            TargetDodgePercent=0m, TargetParryPercent=0m, TargetBlockPercent=0m,
            MeleeHitPercent=100m, MeleeCritPercent=0m, StartingStance="battle",
            DeepWoundsRank=0, ImpaleRank=0, UseBloodrage=false, UseRend=false,
            UseExecute=true, ExecutePhaseDurationSeconds=0m, UseHeroicStrike=false, UseSlam=false,
            RotationMode="custom", CustomRotation=[new() { Action="execute" }],
            Gear=[new(){Slot="main-hand",ItemId=811}, new(){Slot="off-hand",ItemId=17068}]
        };
        var result = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun;
        var hits = result.Timeline.Where(e=>e.Type==CombatEventType.Damage).ToArray();
        void Check(string hand,string key,decimal min,decimal max)
        {
            var procs=hits.Where(e=>e.AbilityKey==$"equipment-{key}@{hand}").ToArray();
            Assert.NotEmpty(procs);
            Assert.All(procs,proc=>{
                Assert.InRange(proc.Amount!.Value,min,max);
                Assert.Contains(hits,hit=>hit.TimeSeconds==proc.TimeSeconds &&
                    hit.WeaponHandKey==hand && hit.Amount>0m && hit.TargetActorKey==proc.TargetActorKey);
            });
        }
        Check("main-hand","deep-woods-wrath",105m,147m);
        Check("off-hand","deathbringer",105m,175m);
    }
}
