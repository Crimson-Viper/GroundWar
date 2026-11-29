using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Squad battle drill: men keep their spacing (docs/systems/squad-drill.md).</summary>
public class SquadDrillTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);

    [Fact]
    public void AManBehindASquadMateOnTheSamePathLetsTheGapOpen()
    {
        var b = Load("meeting");
        var g = b.Groups.First(x => x.Side == Side.Blue && x.HasCohesion);
        var men = g.Members.Where(m => m.IsActive).Take(2).ToArray();
        var start = men[0].Position;
        var goal = b.Map.Nav.NearestWalkable(start + new Vector2(0f, 60f));
        if (Vector2.Distance(goal, start) < 40f) goal = b.Map.Nav.NearestWalkable(start + new Vector2(0f, -60f));
        var dir = Vector2.Normalize(goal - start);
        men[1].Position = b.Map.Nav.NearestWalkable(start - dir * 1.5f, 2f); // right on his heels
        foreach (var m in g.Members) { m.NextThink = 999f; } // nobody re-thinks: just the walking
        g.NextThink = 999f;
        foreach (var m in men) Assert.True(b.SetMove(m, goal, MoveMode.Walk));
        for (int i = 0; i < 30; i++) b.Step();
        Assert.True(Vector2.Distance(men[0].Position, men[1].Position) >= b.Rules.Squad.KeepInterval - 0.3f,
            $"the man behind should have let the gap open ({Vector2.Distance(men[0].Position, men[1].Position):0.0} m)");
    }

    [Fact]
    public void MenSentToOpenGroundTakePlacesWellApart()
    {
        // Across a few meeting engagements, men moving with their team head for spots at least a few metres apart
        // (not a clump round the team's spot). Along a wall they may be 2 m apart, the gap between cover spots there.
        int pairs = 0, close = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var b = Load("meeting", seed);
            for (int i = 0; i < 250; i++)
            {
                b.Step();
                if (i % 10 != 0) continue;
            foreach (var g in b.Groups.Where(x => x.HasCohesion))
                foreach (var t in g.Teams)
                {
                    var spots = t.Members.Where(m => m.IsActive && m.Destination != null && m.Action == SoldierAction.Advance).Select(m => m.Destination!.Value).ToList();
                    for (int a = 0; a < spots.Count; a++)
                        for (int c = a + 1; c < spots.Count; c++)
                        {
                            pairs++;
                            if (Vector2.Distance(spots[a], spots[c]) < 1.5f) close++;
                        }
                }
            }
        }
        Assert.True(pairs > 10, "test should see men on the move");
        Assert.True(close <= pairs / 10, $"{close} of {pairs} pairs of men were heading for the same spot (under 1.5 m apart)");
    }

    [Fact]
    public void AnAmbushedSquadGetsOutOfTheKillingGroundOrAssaultsThrough()
    {
        // The ambush drill: the hidden Red squad hurts the Blue squad, which then reacts as a squad (breaks contact
        // or assaults through) rather than standing in the open trading fire until it is shot to pieces.
        int reacted = 0, hurt = 0, gotOut = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = Load("drill_ambush", seed);
            var blue = b.Groups.First(x => x.Side == Side.Blue);
            for (int i = 0; i < 2400 && b.Result == null; i++) b.Step();
            if (b.Log.Entries.Any(e => e.Text.Contains("Blue 1st Squad: ambushed at"))) reacted++;
            if (blue.StartStrength - blue.CountEffective > 0) hurt++;
            if (b.Log.Entries.Any(e => e.Text.Contains("out of the killing ground"))) gotOut++;
        }
        Assert.True(reacted >= 5, $"the squad should react to the ambush ({reacted} of 6)");
        Assert.True(hurt >= 4, $"an ambush should hurt ({hurt} of 6)");
        Assert.True(gotOut >= 2, $"the squad should usually get clear ({gotOut} of 6)");
    }

    [Fact]
    public void AManLyingStillInTheWoodsIsNotSeenFromFarOff()
    {
        // The drill's ambushers lie prone and still in the wood edge: the marching squad doesn't pick them out from
        // far off, so the ambush is sprung close in (whether they open up first or are spotted at the last moment).
        int close = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = Load("drill_ambush", seed);
            var red = b.Groups.First(x => x.Side == Side.Red);
            for (int i = 0; i < 1500 && red.HoldingFire | b.Time < 1f; i++) b.Step();
            float nearest = b.Soldiers.Where(x => x.Side == Side.Blue && x.IsActive)
                .SelectMany(x => red.Members.Select(r => Vector2.Distance(x.Position, r.Position))).DefaultIfEmpty(999f).Min();
            if (nearest <= 75f) close++;
        }
        Assert.True(close >= 5, $"the ambush was sprung close in only {close} of 6 times");
    }

    [Fact]
    public void ARiflemanThrowsAGrenadeAtACloseEnemyAndItBursts()
    {
        var b = Load("drill_mg");
        var blue = b.Soldiers.First(x => x.Side == Side.Blue && x.Grenades > 0 && !x.IsLeader);
        var red = b.Soldiers.First(x => x.Side == Side.Red);
        // Everybody else well out of the way; the two of them 15 m apart in the open.
        foreach (var x in b.Soldiers.Where(x => x != blue && x != red)) { x.Position = x.Side == Side.Blue ? new Vector2(10f, 10f) : new Vector2(290f, 10f); x.NextThink = 999f; }
        foreach (var g in b.Groups) g.NextThink = 999f;
        red.Position = b.Map.Nav.NearestWalkable(new Vector2(120f, 30f));
        blue.Position = b.Map.Nav.NearestWalkable(red.Position + new Vector2(-15f, 0f));
        foreach (var x in new[] { blue, red }) { x.NextThink = 999f; x.Path = null; x.MoveMode = MoveMode.None; }
        int before = blue.Grenades;
        for (int i = 0; i < 60; i++) b.Step();
        Assert.True(b.Log.Entries.Any(e => e.Text.StartsWith($"{blue.Label} throws a grenade")),
            $"no throw: sees {blue.VisibleEnemies.Count}, {Vector2.Distance(blue.Position, red.Position):0} m, active {blue.IsEffective}, hold {blue.Group.HoldingFire}, red {red.Status}, time {b.Time}");
        Assert.Equal(before - 1, blue.Grenades);
    }

    [Fact]
    public void TheSquadLeaderCarriesASubmachineGunAndGunnersNoGrenades()
    {
        var b = Load("squad_attack");
        foreach (var g in b.Groups.Where(x => x.HasCohesion && x.Members.Any(m => m.Weapon.Id == "rifle")))
            Assert.Equal("smg", g.Leader!.Weapon.Id);
        Assert.All(b.Soldiers.Where(x => x.Weapon.IsMachineGun), x => Assert.Equal(0, x.Grenades));
        Assert.All(b.Soldiers.Where(x => x.Weapon.Id is "rifle" or "smg"), x => Assert.Equal(b.Rules.CloseCombat.GrenadesPerMan, x.Grenades));
    }
}
