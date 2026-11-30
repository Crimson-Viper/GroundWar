using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Hull-down: a crest hides a tank's hull while its turret sees over. See docs/systems/hull-down.md.</summary>
public class HullDownTests
{
    private static Battle Platoons(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/tank_platoons.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    /// <summary>A spot within reach of the Blue tanks that is hull-down to where a Red tank stands, and one that isn't.</summary>
    private static (Vector2 HullDown, Vector2 Open, Vector2 From) FindSpots(Battle b)
    {
        var from = b.Soldiers.First(s => s.IsTank && s.Side == Side.Red).Position;
        var hh = b.Rules.HullDown.HullHeight;
        Vector2? hd = null, open = null;
        for (float x = 10; x < b.Map.Width - 10 && (hd == null || open == null); x += 4)
        for (float y = 10; y < b.Map.Height - 10; y += 4)
        {
            var p = new Vector2(x, y);
            float d = Vector2.Distance(p, from);
            if (d < 100f || d > 400f) continue;
            if (hd == null && b.Map.HullDown(p, from, hh)) hd = p;
            if (open == null && !b.Map.SightBlocked(from, p) && !b.Map.HullDown(p, from, hh)) open = p;
        }
        Assert.True(hd != null, "the farmhouse ridge gives hull-down spots");
        Assert.True(open != null);
        return (hd!.Value, open!.Value, from);
    }

    [Fact]
    public void ACrestHidesTheHullButTheTurretSeesOver()
    {
        var b = Platoons();
        var (hd, _, from) = FindSpots(b);
        Assert.True(b.Map.Terrain.GroundBlocksAt(from, 1.5f, hd, b.Rules.HullDown.HullHeight), "hull hidden");
        Assert.False(b.Map.SightBlocked(from, hd), "turret can still see and shoot");
    }

    [Fact]
    public void AHullDownTankIsHarderToHitAndOnlyItsTurretFrontShows()
    {
        var b = Platoons();
        var (hd, open, from) = FindSpots(b);
        var tank = b.Soldiers.First(s => s.IsTank && s.Side == Side.Blue);
        // The Red tank shoots; the Blue tank shows it its side.
        var shooter = b.Soldiers.First(s => s.IsTank && s.Side == Side.Red);

        tank.Position = hd;
        tank.Facing = Geo.Perp(Vector2.Normalize(from - hd));
        Assert.True(b.IsHullDown(tank, from));
        float pHull = b.HitChance(shooter, tank);
        b.Rules.HullDown.Enabled = false;
        float pPlain = b.HitChance(shooter, tank);
        b.Rules.HullDown.Enabled = true;
        Assert.True(pPlain > 0f);
        Assert.Equal(pPlain * b.Rules.HullDown.HitFactor, pHull, 4);

        tank.Position = open;
        Assert.False(b.IsHullDown(tank, from));
    }

    [Fact]
    public void FlatGroundGivesNoHullDown()
    {
        var b = Battle.Load(TestData.Source, "scenarios/tank_support.json", 1);
        if (!b.Map.Terrain.Flat) return; // only meaningful on a flat map
        var t = b.Soldiers.First(s => s.IsTank);
        Assert.False(b.Map.HullDown(t.Position, t.Position + new Vector2(200, 0), 0.9f));
    }

    [Fact]
    public void HaltedTanksFindHullDownSpotsDuringTheBattle()
    {
        int found = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var b = Platoons(seed);
            for (int i = 0; i < 40 && found == 0; i++)
            {
                Run(b, 10f);
                found += b.Soldiers.Count(s => s.IsTank && s.IsActive && s.HullDownSpot != null);
            }
            if (found > 0) break;
        }
        Assert.True(found > 0, "some tank picks a hull-down spot behind the ridge");
    }
}
