using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The rail hub is the HQ (Jimmy, 30 Nov 2026; docs/systems/hub-is-the-hq.md).</summary>
public class HubIsTheHqTests
{
    private static readonly float[] HubAt = { 15f, 150f };

    /// <summary>The company defence drill on the farmhouse map, with the map given a main base for Blue.</summary>
    private static Battle WithBases(Action<MapDef> edit, Action<ScenarioDef>? editScenario = null)
    {
        var data = GameData.Load(TestData.Source);
        var sc = GameData.LoadScenario(TestData.Source, "scenarios/drill_defence.json");
        sc.Orders.Clear();
        editScenario?.Invoke(sc);
        var map = GameData.LoadMap(TestData.Source, sc.Map);
        edit(map);
        return new Battle(data, sc, map, 1);
    }

    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    [Fact]
    public void ASideWithAMainBaseHasItsHqAtTheHub()
    {
        // The drill puts Blue's HQ at (8, 150); its base is at (15, 150), so the HQ stands there instead.
        var b = WithBases(m => m.Bases.Add(new BaseDef { Side = "Blue", Name = "Blue main base", Position = HubAt }));
        var hq = b.Hq(Side.Blue)!;
        var hub = b.Hub(Side.Blue)!;
        Assert.Same(hub, hq.Hub);
        Assert.Equal(hub.Position, hq.Position);
        // Red has no base: its HQ stays where the scenario puts it.
        Assert.Null(b.Hq(Side.Red)!.Hub);
        Assert.Equal(new Vector2(392, 150), b.Hq(Side.Red)!.Position);
    }

    [Fact]
    public void HqStaffStandAtTheHub()
    {
        var b = WithBases(m => m.Bases.Add(new BaseDef { Side = "Blue", Position = HubAt }),
            sc => sc.Sides.First(s => s.Side == "Blue").Hq!.Staff["rifle"] = 4);
        var staff = b.Hq(Side.Blue)!.Staff!;
        Assert.Equal(4, staff.Members.Count);
        Assert.All(staff.Members, s => Assert.True(Vector2.Distance(s.Position, b.Hub(Side.Blue)!.Position) < 10f));
    }

    [Fact]
    public void TakingTheHubLosesTheBattleCutsSupplyAndStopsTrains()
    {
        // The rail hubs scenario is not a battle won by overrunning an HQ, but a hub HQ always counts.
        var b = Battle.Load(TestData.Source, "scenarios/rail_hubs.json", 1);
        Assert.False(b.HqVictory);
        var hub = b.Hub(Side.Blue)!;
        Assert.Same(hub, b.Hq(Side.Blue)!.Hub);
        float r = b.Rules.Battalion.HqCaptureRadius + 2f;
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Blue && Vector2.Distance(s.Position, hub.Position) <= r)) s.Status = SoldierStatus.Dead;
        var red = b.Groups.First(g => g.Side == Side.Red && !g.IsHqStaff && !g.IsCarriers && !g.IsCompanyHq && !g.IsVehicles && !g.OnTrain && g.Members.Count > 0);
        red.Order = GroupOrder.Hold;
        red.HoldPosition = red.Objective = hub.Position;
        foreach (var s in red.Members) { s.Position = hub.Position + new Vector2(4f, 0f); s.TaskPosition = s.Position; }
        // Past a supply check but short of the capture time: the railhead stands while its HQ does.
        Run(b, b.Rules.Supply.CheckInterval + 1f);
        Assert.False(hub.Lost);
        Assert.Null(b.Result);
        Run(b, b.Rules.Battalion.HqCaptureTime + 2f);
        Assert.True(b.Hq(Side.Blue)!.Destroyed);
        Assert.True(hub.Lost);
        Assert.Equal(Side.Red, b.Result?.Winner);
        Assert.Contains(hub.Name, b.Result!.Reason);
        // Blue's train, due later, will never come.
        Run(b, b.Trains.Where(t => t.Side == Side.Blue).Select(t => t.DueAt).DefaultIfEmpty(0f).Max() - b.Time + 1f);
        Assert.All(b.Trains.Where(t => t.Side == Side.Blue), t => Assert.False(t.Arrived));
    }
}
