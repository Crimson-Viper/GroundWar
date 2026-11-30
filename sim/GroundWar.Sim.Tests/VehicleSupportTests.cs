using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Tanks and infantry together. See docs/systems/vehicle-support.md.</summary>
public class VehicleSupportTests
{
    private static Battle Platoons(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/tank_platoons.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    [Fact]
    public void AttachedTanksWaitForTheirInfantryInsteadOfRacingAhead()
    {
        var b = Platoons();
        var a = b.Companies.Single(c => c.Name == "A Company");
        var platoon = b.Groups.Single(g => g.Name == "1st Tank Platoon");
        while (b.Time < 200f && platoon.Company != a) b.Step();
        Assert.Same(a, platoon.Company);

        var lead = platoon.Members.First(m => m.IsActive);
        var dir = Geo.SafeNormalize(platoon.Objective - lead.Position, platoon.Facing);
        platoon.Order = GroupOrder.Attack;
        platoon.Objective = b.Map.Clamp(lead.Position + dir * 300f, 10f);
        // A Company's infantry is advancing the same way, and the tanks have got 150 m ahead of it.
        foreach (var sq in a.Squads.Where(g => !g.IsVehicles && !g.IsCompanyHq)) sq.Order = GroupOrder.Advance;
        var infantry = a.Squads.Where(g => !g.IsVehicles).SelectMany(g => g.Members).Where(m => m.IsEffective).ToList();
        float front = infantry.Max(m => Vector2.Dot(m.Position, dir));
        foreach (var t in platoon.Members.Where(m => m.IsActive))
        {
            float ahead = front + 150f - Vector2.Dot(t.Position, dir);
            t.Position = b.Map.TankNav.NearestWalkable(b.Map.Clamp(t.Position + dir * ahead, 8f), 15f);
            b.StopMoving(t);
        }
        Run(b, 1f);
        Assert.True(platoon.Members.Any(t => t.WaitingForInfantry), platoon.Status + " / " + platoon.Order);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("waiting for them to come up"));
    }

    [Fact]
    public void OurOwnTankNearbyHalvesTheFearOfAnEnemyTank()
    {
        var b = Platoons();
        var man = b.Soldiers.First(s => s.Side == Side.Blue && !s.IsTank && s.CrewOf == null && !s.Weapon.CanHurtArmour);
        man.FriendlyTankNear = false;
        float alone = b.DangerOf(man, false, tankFear: true) - b.DangerOf(man, false, tankFear: false);
        man.FriendlyTankNear = true;
        float withTank = b.DangerOf(man, false, tankFear: true) - b.DangerOf(man, false, tankFear: false);
        Assert.True(alone > 0f);
        Assert.Equal(alone * b.Rules.Risk.FriendlyTankEase, withTank, 3);
    }
}
