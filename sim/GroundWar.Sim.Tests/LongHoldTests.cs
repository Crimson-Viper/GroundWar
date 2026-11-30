using System.Text.RegularExpressions;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The long-hold drill and its timeline (docs/systems/long-hold.md).</summary>
public class LongHoldTests
{
    /// <summary>The repo's data, with the long-hold scenario changed by <paramref name="patch"/>.</summary>
    private sealed class Patched(Func<string, string> patch) : IDataSource
    {
        public string ReadText(string relativePath)
        {
            var text = TestData.Source.ReadText(relativePath);
            return relativePath.Replace('\\', '/').EndsWith("scenarios/long_hold.json") ? patch(text) : text;
        }
    }

    /// <summary>The long hold with no orders at all (nobody moves, nobody shoots), cut to <paramref name="seconds"/>.</summary>
    private static Battle QuietFront(float seconds, bool endWhenQuiet) =>
        Battle.Load(new Patched(t =>
        {
            t = Regex.Replace(t, @"""orders"": \[.*?\n  \]", @"""orders"": []", RegexOptions.Singleline);
            t = t.Replace(@"""timeLimit"": 14400", $@"""timeLimit"": {seconds}");
            return t.Replace(@"""endWhenQuiet"": false", $@"""endWhenQuiet"": {(endWhenQuiet ? "true" : "false")}");
        }), "scenarios/long_hold.json", 1);

    [Fact]
    public void TheDrillIsAThreeKilometreMapWithSupplyOnBothSides()
    {
        var b = Battle.Load(TestData.Source, "scenarios/long_hold.json", 1);
        Assert.Equal(3000f, b.Map.Width);
        Assert.Equal(14400f, b.Scenario.TimeLimit);
        Assert.False(b.Scenario.EndWhenQuiet);
        Assert.Contains(b.Depots, d => d.Side == Side.Blue);
        Assert.Contains(b.Depots, d => d.Side == Side.Red);
        Assert.Contains(b.Groups, g => g.Name == "Outpost");
        Assert.Contains(b.Groups, g => g.Name == "Red Raiders");
        Assert.True(b.Soldiers.Count(s => s.IsTank) >= 4);
    }

    [Fact]
    public void TanksStartWithTheFuelTheScenarioGivesThem()
    {
        var b = Battle.Load(TestData.Source, "scenarios/long_hold.json", 1);
        b.Step();
        foreach (var t in b.Soldiers.Where(s => s.IsTank))
        {
            float share = t.Side == Side.Blue ? 0.03f : 0.04f;
            Assert.InRange(t.Fuel, t.Vehicle!.FuelRange * share - 10f, t.Vehicle.FuelRange * share);
        }
        // Without "fuel" a tank starts full, as before.
        var full = Battle.Load(TestData.Source, "scenarios/tank_platoons.json", 1);
        full.Step();
        Assert.All(full.Soldiers.Where(s => s.IsTank), t => Assert.True(t.Fuel >= t.Vehicle!.FuelRange - 10f));
    }

    [Fact]
    public void AQuietFrontRunsToTheTimeLimitOnlyWhenTheScenarioSaysSo()
    {
        var ends = QuietFront(600f, endWhenQuiet: true);
        ends.RunToEnd();
        Assert.True(ends.Time < 300f, $"an ordinary battle ends once it has been quiet a while (ended at {ends.Time:0} s)");

        var runs = QuietFront(600f, endWhenQuiet: false);
        var result = runs.RunToEnd();
        Assert.True(runs.Time >= 600f);
        Assert.StartsWith("Time up", result.Reason);
    }

    [Fact]
    public void TheTimelineShowsEverySquadTheTanksAndTheKeyEventsAtTheRightTimes()
    {
        var b = QuietFront(1200f, endWhenQuiet: false);
        var output = new StringWriter();
        Timeline.Run(b, 300f, output);
        var text = output.ToString();
        int blocks = Regex.Matches(text, "^--- ", RegexOptions.Multiline).Count;
        Assert.Equal(5, blocks); // 0:00, 0:05, 0:10, 0:15 and one at the end (not twice)
        Assert.Contains("Outpost", text);
        Assert.Contains("stores", text);
        Assert.Contains("tank", text);
        Assert.Contains("Result:", text);
        Assert.DoesNotContain("->", text); // squad tactic changes are left out
        // The timeline only reads: the same seed without it is the same battle.
        var plain = QuietFront(1200f, endWhenQuiet: false);
        plain.RunToEnd();
        Assert.Equal(plain.Soldiers.Sum(s => s.ShotsFired), b.Soldiers.Sum(s => s.ShotsFired));
        Assert.Equal(plain.Map.Foxholes.Count, b.Map.Foxholes.Count);
    }

    [Fact]
    public void TheSummaryCountsWhatTheDrillLooksFor()
    {
        var b = QuietFront(900f, endWhenQuiet: false);
        b.RunToEnd();
        var s = Timeline.Summarise(b);
        Assert.Equal(0, s.SquadsCutOff); // nobody moved, so no line is cut
        Assert.Equal(0, s.WireGaps);
        Assert.Equal(0, s.MenHit);
        Assert.Contains("squads cut off 0", s.ToString());
        var squads = Timeline.Squads(b);
        Assert.Contains(squads, q => q.Name == "1st Squad" && q.Fit == 10 && q.Supplied);
        Assert.True(squads.First(q => q.Name == "1st Squad").InHoles > 0, "men holding quiet ground for 15 minutes have scraped holes");
    }
}
