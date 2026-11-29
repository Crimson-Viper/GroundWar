using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;
using Xunit.Abstractions;

namespace GroundWar.Sim.Tests;

/// <summary>Men hear incoming shells and drop flat; artillery frightens far more men than it hits
/// (docs/systems/support-fire.md, "Incoming!").</summary>
public class IncomingTests
{
    private readonly ITestOutputHelper _out;
    public IncomingTests(ITestOutputHelper o) { _out = o; }

    private static Battle Farm(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/farmhouse_support.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    [Fact]
    public void MenNearWhereARoundWillLandDropFlatAndStayDown()
    {
        var b = Farm();
        Run(b, 1f);
        var man = b.Soldiers.First(s => s.Side == Side.Red && s.IsActive && !s.IsTank);
        var fm = new FireMission { Side = Side.Blue, Target = man.Position, Kind = FireKind.He, Rounds = 6, RoundsLanded = 2 };
        int dropped = 0, tries = 0, farDropped = 0;
        var far = b.Soldiers.First(s => s.Side == Side.Red && s.IsActive && Vector2.Distance(s.Position, man.Position) > 60f);
        for (int i = 0; i < 40; i++)
        {
            man.FlatUntil = -999f; man.Stance = Stance.Standing;
            far.FlatUntil = -999f; far.Stance = Stance.Standing;
            b.HearIncoming(man.Position, fm, b.Time + 1f);
            tries++;
            if (man.FlatUntil > b.Time) { dropped++; Assert.Equal(Stance.Prone, man.Stance); }
            if (far.FlatUntil > b.Time) farDropped++;
        }
        Assert.True(dropped >= 28, $"most men react once shells have been landing ({dropped}/{tries})");
        Assert.Equal(0, farDropped);
        man.FlatUntil = b.Time + 1f;
        man.Path = new List<Vector2> { man.Position, man.Position + new Vector2(20, 0) };
        man.MoveMode = MoveMode.Run;
        var before = man.Position;
        b.Step();
        Assert.Equal(before, man.Position);
        Assert.Equal(Stance.Prone, man.Stance);
    }

    [Fact]
    public void TheFirstRoundsCatchMoreMenOnTheirFeet()
    {
        var b = Farm();
        Run(b, 1f);
        var man = b.Soldiers.First(s => s.Side == Side.Red && s.IsActive && !s.IsTank);
        int first = 0, later = 0;
        for (int i = 0; i < 200; i++)
        {
            foreach (var landed in new[] { 0, 3 })
            {
                man.FlatUntil = -999f; man.Stance = Stance.Standing;
                b.HearIncoming(man.Position, new FireMission { Side = Side.Blue, Target = man.Position, Kind = FireKind.He, Rounds = 6, RoundsLanded = landed }, b.Time + 1f);
                if (man.FlatUntil > b.Time) { if (landed == 0) first++; else later++; }
            }
        }
        Assert.True(first < later * 0.6f, $"first rounds {first}, later {later}");
    }

    /// <summary>Six mortar rounds on the farmhouse defenders, several seeds: how many are hit, how many pinned,
    /// with and without hearing them come in.</summary>
    private (int hit, int pinned, int men) Barrage(ulong seed, bool hear)
    {
        var b = Farm(seed);
        if (!hear) { b.Rules.Support.WarningHeedChance = 0f; b.Rules.Support.FirstRoundHeedChance = 0f; }
        var red = b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank && s.IsActive).ToList();
        var centre = new Vector2(red.Average(s => s.Position.X), red.Average(s => s.Position.Y));
        var mortars = b.Groups.Single(g => g.Name == "Mortar Section");
        b.PlayerOrder(mortars, new Order { Kind = OrderKind.FireMission, Objective = centre, Fire = FireKind.He, Rounds = 12 });
        var fm = b.FireMissions.Single(m => m.RequestedBy == null);
        var pinned = new HashSet<int>();
        var near = red.Where(s => Vector2.Distance(s.Position, centre) < 60f).ToList();
        while ((fm.Status != FireMissionStatus.Done) && b.Time < 200f)
        {
            b.Step();
            foreach (var s in near) if (s.IsActive && s.Suppression >= b.Rules.Morale.SuppressionPinned) pinned.Add(s.Id);
        }
        Run(b, 2f);
        int hit = near.Count(s => s.Status is SoldierStatus.Dead or SoldierStatus.Wounded);
        return (hit, pinned.Count, near.Count);
    }

    [Fact]
    public void ShellsPinFarMoreMenThanTheyHitAndHearingThemSavesLives()
    {
        int hitHear = 0, pinHear = 0, menHear = 0, hitDeaf = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var h = Barrage(seed, true);
            hitHear += h.hit; pinHear += h.pinned; menHear += h.men;
            hitDeaf += Barrage(seed, false).hit;
        }
        _out.WriteLine($"men near target {menHear}; hearing: hit {hitHear}, pinned {pinHear}; deaf: hit {hitDeaf}");
        Assert.True(pinHear >= 3 * Math.Max(1, hitHear), $"pinned {pinHear} vs hit {hitHear}");
        Assert.True(hitHear <= hitDeaf, $"hearing shells come in should not cost lives ({hitHear} vs {hitDeaf})");
    }
}
