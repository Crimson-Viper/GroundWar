using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The rail battalion battle: a full battalion a side on a mirrored rail-hub map
/// (docs/systems/rail-battalion.md).</summary>
public class RailBattalionTests
{
    private const string Scenario = "scenarios/rail_battalion.json";

    private static bool Near(float[] p, float x, float y) => MathF.Abs(p[0] - x) < 0.11f && MathF.Abs(p[1] - y) < 0.11f;

    /// <summary>Both sides face the same ground: everything on the map has a twin mirrored across the middle line
    /// (x -> width - x), so the battle compares the AI, not the map.</summary>
    [Fact]
    public void TheMapIsTheSameFromBothSides()
    {
        var map = GameData.LoadMap(TestData.Source, "maps/rail_battalion.json");
        float w = map.Width;
        foreach (var wl in map.Walls)
            Assert.Contains(map.Walls, o => o.High == wl.High && o.Hedge == wl.Hedge &&
                (Near(o.A, w - wl.A[0], wl.A[1]) && Near(o.B, w - wl.B[0], wl.B[1]) ||
                 Near(o.B, w - wl.A[0], wl.A[1]) && Near(o.A, w - wl.B[0], wl.B[1])));
        foreach (var a in map.Areas)
            Assert.Contains(map.Areas, o => o.Kind == a.Kind && o.Points.Count == a.Points.Count &&
                a.Points.All(p => o.Points.Any(q => Near(q, w - p[0], p[1]))));
        foreach (var r in map.Roads)
            Assert.Contains(map.Roads, o => o.Kind == r.Kind && o.Points.Count == r.Points.Count &&
                r.Points.All(p => o.Points.Any(q => Near(q, w - p[0], p[1]))));
        foreach (var t in map.Towns)
            Assert.Contains(map.Towns, o => Near(o.Position, w - t.Position[0], t.Position[1]));
        foreach (var h in map.Hills)
            Assert.Contains(map.Hills, o => o.Radius == h.Radius && o.Height == h.Height && Near(o.Center, w - h.Center[0], h.Center[1]));
        var blue = map.Bases.Single(b => b.Side == "Blue");
        var red = map.Bases.Single(b => b.Side == "Red");
        Assert.True(Near(red.Position, w - blue.Position[0], blue.Position[1]));
        Assert.True(map.Towns.Count >= 8, $"only {map.Towns.Count} towns");
    }

    /// <summary>Two equal battalions of about 1,000 men, Red's the mirror image of Blue's, both attacking, each HQ
    /// in its own main base.</summary>
    [Fact]
    public void BothBattalionsAreTheSameAndBothAttack()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        int Men(Side s) => b.Soldiers.Count(m => m.Side == s && !m.IsTruck && !m.Group.IsCarriers);
        Assert.Equal(Men(Side.Blue), Men(Side.Red));
        Assert.InRange(Men(Side.Blue), 900, 1100);
        Assert.Equal(b.Soldiers.Count(m => m.Side == Side.Blue && m.IsTank), b.Soldiers.Count(m => m.Side == Side.Red && m.IsTank));
        Assert.True(b.Soldiers.Count(m => m.Side == Side.Blue && m.IsTank) >= 10);
        Assert.All(b.Battalions, bn => Assert.Equal(Posture.Attack, bn.Posture));
        Assert.Equal(6, b.Battalions.Single(bn => bn.Side == Side.Blue).Companies.Count);
        float w = b.Map.Width;
        foreach (var g in b.Groups.Where(g => g.Side == Side.Blue && !g.IsCarriers && !g.IsTrucks && !g.IsHqStaff && !g.OnTrain))
        {
            var twin = b.Groups.SingleOrDefault(o => o.Side == Side.Red && o.Name == "Red " + g.Name);
            Assert.True(twin != null, $"no Red twin for {g.Name}");
            Assert.Equal(g.Members.Count, twin!.Members.Count);
            Assert.True(Vector2.Distance(twin.Objective, new Vector2(w - g.Objective.X, g.Objective.Y)) < 0.2f, g.Name);
        }
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            var hub = b.Hub(side)!;
            Assert.True(Vector2.Distance(b.Hq(side)!.Position, hub.Position) < hub.Radius, $"{side} HQ is not in its base");
        }
        // The trains bring each side four tanks and three squads.
        Assert.Equal(2, b.Trains.Count);
    }

    /// <summary>The battalion watch (runner --watch) reads the battle: towns, the front and both sides' numbers.</summary>
    [Fact]
    public void TheWatchShowsTownsFrontAndBothSides()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        for (int i = 0; i < 20; i++) b.Step();
        var st = new BattalionWatch.State();
        var snap = BattalionWatch.Take(b, st);
        Assert.Equal(b.Towns.Count, snap.Towns.Count);
        Assert.Equal(snap.Blue.Fit, snap.Red.Fit);
        Assert.Equal(snap.Blue.Squads, snap.Red.Squads);
        Assert.Empty(snap.Stuck);
        string block = BattalionWatch.Block(b, st);
        Assert.Contains("towns:", block);
        Assert.Contains("front:", block);
    }

    /// <summary>A group with somewhere to go that hasn't moved for 20 minutes, out of any fight, is reported stuck.</summary>
    [Fact]
    public void ThePositionsFileHasEveryoneOnTheGround()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        for (int i = 0; i < 20; i++) b.Step();
        string path = Path.Combine(Path.GetTempPath(), $"gw_units_{Guid.NewGuid():N}.json");
        BattalionWatch.WritePositions(b, path);
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        File.Delete(path);
        var units = doc.RootElement.GetProperty("units").EnumerateArray().ToList();
        int onGround = b.Soldiers.Count(s => s.Status is not (SoldierStatus.OnTrain or SoldierStatus.Mounted or SoldierStatus.Routed));
        Assert.Equal(onGround, units.Count);
        Assert.Contains(units, u => u[1].GetString() == "tank" && u[0].GetString() == "Red");
        Assert.Equal(units.Count(u => u[0].GetString() == "Blue"), units.Count(u => u[0].GetString() == "Red"));
    }

    /// <summary>A 4-hour battalion battle fills the log (it keeps the last 20,000 lines), so the watch keeps its place by
    /// the count of lines ever added, not by index, and doesn't skip the commanders' news once old lines are dropped.</summary>
    [Fact]
    public void TheLogCountsEveryLineAfterDroppingOldOnes()
    {
        var log = new BattleLog { Capacity = 8 };
        for (int i = 0; i < 20; i++) log.Add(i, -1, $"line {i}");
        Assert.Equal(20, log.Added);
        Assert.Equal("line 19", log.Entries[^1].Text);
        Assert.Equal($"line {log.Added - log.Entries.Count}", log.Entries[0].Text);
    }

    /// <summary>A squad just south of the railway embankment, sent to a place north of it, follows its route along
    /// the embankment to the gap and through. It used to skip ahead along the route to a waypoint beyond the
    /// embankment, walk into it and stand there (docs/systems/squad-routes.md).</summary>
    [Fact]
    public void ASquadFollowsItsRouteThroughTheEmbankmentGap()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        var g = b.Groups.First(x => x.Name == "A 1st Squad");
        var at = new Vector2(1720f, 2565f);
        foreach (var m in g.Members) { m.Position = at; m.TaskPosition = at; m.Path = null; }
        g.Order = GroupOrder.Advance;
        g.Objective = new Vector2(2100f, 2300f);
        for (int i = 0; i < (int)(1500f / Battle.Dt); i++) b.Step();
        Assert.True(g.Centroid.Y < 2500f, $"the squad is at {g.Centroid.X:0},{g.Centroid.Y:0}, still south of the embankment (y 2523)");
    }

    [Fact]
    public void TheWatchReportsAGroupThatDoesNotMove()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        var g = b.Groups.First(g => g.Side == Side.Blue && g.HasCohesion && !g.OnTrain);
        var st = new BattalionWatch.State();
        BattalionWatch.Stuck(b, st);
        g.Order = GroupOrder.Advance;
        g.Activity = Activity.Quiet;
        g.Objective = g.Centroid + new Vector2(2000, 0);
        st.Moved[g] = (g.Centroid, b.Time - BattalionWatch.StuckAfter - 1f);
        Assert.Contains(BattalionWatch.Stuck(b, st), s => s.StartsWith(g.Name + " ("));
    }

    /// <summary>A baked map is shared by every battle on it, and battles run side by side (the runner's --battles,
    /// the tests). Commanders' march reckoning on one must not disturb another's: it used to share working arrays
    /// and could throw or give wrong costs.</summary>
    [Fact]
    public void CommandersRoutesCanBeReckonedInSeveralBattlesAtOnce()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        var towns = b.KeyPoints.Select(p => p.Position).ToList();
        var pairs = (from x in towns from y in towns where x != y select (x, y)).ToList();
        var alone = pairs.Select(p => b.MarchCost(p.x, p.y)).ToList();
        Parallel.For(0, 8, _ =>
        {
            for (int round = 0; round < 3; round++)
                for (int i = 0; i < pairs.Count; i++)
                    Assert.Equal(alone[i], b.MarchCost(pairs[i].x, pairs[i].y));
        });
    }

    /// <summary>On a big map a company can be half an hour on the road before its attack starts: an attack on a
    /// town 2 km away is given time for the march and to form up, and isn't called off as "got nowhere" while still on the way
    /// (docs/systems/battalion-commander.md). On the small valley map nothing changes.</summary>
    [Fact]
    public void ALongMarchToTheAttackGetsExtraTime()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        b.Log.Capacity = int.MaxValue; // keep every line for the checks (a full log drops its oldest quarter)
        // A steady commander, one town at a time, as when this was found.
        foreach (var side in new[] { Side.Blue, Side.Red }) b.BattalionOf(side)!.Traits.Aggression = 3;
        b.PlayerHandOver(true);
        for (int i = 0; i < (int)(30f / Battle.Dt); i++) b.Step();
        var bn = b.BattalionOf(Side.Blue)!;
        var attacks = bn.Tasks.Where(kv => kv.Value.Kind == BattalionTaskKind.Attack).ToList();
        Assert.NotEmpty(attacks);
        Assert.All(attacks, kv => Assert.True(kv.Value.MarchAllowance > 300f, $"{kv.Key.Name}: {kv.Value.MarchAllowance:0} s"));
        // 16 minutes in, past the plain 15-minute limit, the attacks still stand.
        for (int i = 0; i < (int)(930f / Battle.Dt); i++) b.Step();
        Assert.DoesNotContain(b.Log.Entries, e => e.Text.Contains("got nowhere"));
        Assert.All(attacks, kv => Assert.Equal(BattalionTaskKind.Attack, bn.Tasks[kv.Key].Kind));
        // The attack's own clock starts when the company gets within 500 m, so forming up and going in after a 2 km
        // march doesn't run it out: by 36 minutes Blue has taken Dunstead (at about 31) and holds it.
        for (int i = 0; i < (int)(1200f / Battle.Dt); i++) b.Step();
        Assert.DoesNotContain(b.Log.Entries, e => e.Text.StartsWith("Maj. Ashford") && e.Text.Contains("got nowhere"));
        Assert.Contains(b.Log.Entries, e => e.Text.StartsWith("Maj. Ashford") && e.Text.Contains("has taken Dunstead"));

        var valley = Battle.Load(TestData.Source, "scenarios/battalion.json", 1);
        valley.PlayerHandOver(true);
        for (int i = 0; i < (int)(30f / Battle.Dt); i++) valley.Step();
        Assert.All(valley.BattalionOf(Side.Blue)!.Tasks.Values.Where(t => t.Kind == BattalionTaskKind.Attack),
            t => Assert.Equal(0f, t.MarchAllowance));
    }

    /// <summary>On the rail battalion map a tank section's place in its formation can fall in a wood it can't enter;
    /// it then drives for the section's goal instead of sitting there "can't find a way through" (seed 3: Red B Company's
    /// tanks reach Dunby) and never runs off towards the enemy's rear (docs/systems/tanks.md).</summary>
    [Fact]
    public void TankSectionsReachTheTownAndDoNotRunOff()
    {
        var b = Battle.Load(TestData.Source, Scenario, 3);
        b.PlayerHandOver(true);
        var g = b.Groups.Single(g => g.Name == "Red B Tank Section");
        float westmost = float.MaxValue, nearest = float.MaxValue;
        var dunby = b.Towns.Single(t => t.Name == "Dunby").Position;
        for (int i = 0; i < (int)(2700f / Battle.Dt); i++)
        {
            b.Step();
            foreach (var t in g.Members.Where(m => m.IsTank && m.IsActive))
            {
                westmost = MathF.Min(westmost, t.Position.X);
                nearest = MathF.Min(nearest, Vector2.Distance(t.Position, dunby));
            }
        }
        Assert.True(westmost > 4000f, $"a tank went as far west as {westmost:0}");
        Assert.True(nearest < 80f, $"the tanks got no nearer Dunby than {nearest:0} m");
    }

    /// <summary>The first supply check comes before each squad's middle has been worked out; it must still use where
    /// the squad stands, or every squad is taken to be at the map's top-left corner, in reach of the west side's
    /// railhead only, and Red's whole battalion starts "cut off" (docs/systems/supply.md).</summary>
    [Fact]
    public void BothSidesAreSuppliedFromTheFirstCheck()
    {
        var b = Battle.Load(TestData.Source, Scenario, 1);
        b.Step();
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            var squads = b.Groups.Where(g => g.Side == side && g.HasCohesion && !g.OnTrain).ToList();
            Assert.NotEmpty(squads);
            Assert.All(squads, g => Assert.True(g.Supplied, $"{g.Name}: {g.SupplyNote}"));
        }
        Assert.DoesNotContain(b.Log.Entries, e => e.Text.Contains("has supply again"));
    }
}
