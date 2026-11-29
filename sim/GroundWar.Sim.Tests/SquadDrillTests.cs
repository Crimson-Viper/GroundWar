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
}
