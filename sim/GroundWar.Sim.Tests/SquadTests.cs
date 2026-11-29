using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

public class SquadTests
{
    private static Battle SquadAttack(ulong seed) => Battle.Load(TestData.Source, "scenarios/squad_attack.json", seed);

    [Fact]
    public void SquadsSplitIntoGunAndRifleTeams()
    {
        var battle = SquadAttack(1);
        foreach (var g in battle.Groups.Where(g => g.Members.Count >= 6))
        {
            Assert.Equal(2, g.Teams.Count);
            Assert.Contains(g.Gun.Members, m => m.Weapon.IsMachineGun);
            Assert.DoesNotContain(g.Rifles.Members, m => m.Weapon.IsMachineGun);
            Assert.Contains(g.Rifles.Members, m => m.IsLeader);
            Assert.Equal(g.Members.Count, g.Teams.Sum(t => t.Members.Count));
        }
    }

    [Fact]
    public void SoldiersOnlySeeWhatIsInTheirSightLine()
    {
        // Sight is checked when a man looks around (every half second); men move a little after that,
        // so allow a few borderline cases at wall ends, but nobody should see through the middle of a wall.
        var battle = SquadAttack(2);
        int pairs = 0, blocked = 0;
        for (int i = 0; i < 1200; i++)
        {
            battle.Step();
            foreach (var s in battle.Soldiers.Where(s => s.IsActive && s.NextPerceive - battle.Time > battle.Rules.Perception.Interval - 0.01f))
                foreach (var e in s.VisibleEnemies)
                {
                    pairs++;
                    if (battle.Map.SightBlocked(s.Position, e.Position)) blocked++;
                }
        }
        Assert.True(pairs > 100);
        Assert.True(blocked <= pairs * 0.02f, $"{blocked} of {pairs} sightings were through a wall");
    }

    [Fact]
    public void EachSquadHasItsOwnPictureOfTheEnemy()
    {
        var battle = SquadAttack(3);
        for (int i = 0; i < 300; i++) battle.Step();
        // Squads far apart don't magically share what they know.
        var red = battle.Groups.Where(g => g.Side == Side.Red).ToList();
        var a = red[0].Knowledge.Contacts.Select(c => c.EnemyId).ToHashSet();
        var b = red[1].Knowledge.Contacts.Select(c => c.EnemyId).ToHashSet();
        Assert.False(a.SetEquals(b) && a.Count > 0 && Vector2Distance(red[0], red[1]) > battle.Rules.Squad.ShareRadius,
            "two distant squads have exactly the same contacts");
        // Everything a squad knows was seen by one of its men, heard (muzzle flash), or passed on by a squad nearby.
        Assert.All(battle.Groups, g => Assert.All(g.Knowledge.Contacts, c => Assert.True(battle.Time - c.LastSeen <= battle.Rules.Perception.ContactMemory)));
    }

    private static float Vector2Distance(Group a, Group b) => System.Numerics.Vector2.Distance(a.Centroid, b.Centroid);

    [Fact]
    public void AttackingSquadFlanksAndTwoSquadsCanTakeThePosition()
    {
        int blueWins = 0, flanks = 0, coveringFire = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var battle = SquadAttack(seed);
            var result = battle.RunToEnd();
            if (result.Winner == Side.Blue) blueWins++;
            if (battle.Log.Entries.Any(e => e.Text.Contains("rifle team flanks"))) flanks++;
            if (battle.Log.Entries.Any(e => e.Text.Contains("covering fire"))) coveringFire++;
        }
        Assert.True(flanks >= 10, $"only {flanks}/20 battles had a flank");
        Assert.True(coveringFire >= 10, $"only {coveringFire}/20 battles had area fire");
        // Since squads got a nerve of their own (step 3 of the core AI rework) an attack over open ground against
        // a wall and a hidden machine gun stalls about as often as it gets in, which is as it should be. With risk
        // tolerance (men fall back to cover rather than walk into fire) it gets in about one time in three over a
        // hundred battles (the realism suite); the first 20 seeds run a little below that, hence the low bar. Since
        // the squad drill and firing-reveals work it is about one in five over 100 battles (22 before tiredness, 18
        // after: within chance of each other), and 3 or 4 of the first 20 seeds. The bar checks that an attack can
        // still get in, not how often.
        Assert.True(blueWins >= 3, $"Blue took the position in only {blueWins}/20 battles");
    }

    [Fact]
    public void SuppressingSquadGoesToItsSupportPosition()
    {
        // Under fire on the way, a squad may be pinned or broken before it gets there (since soldiers have a risk
        // tolerance, docs/systems/risk-tolerance.md), so this looks across many battles rather than one seed. It gets
        // there about half the time (20/40 seeds before squad routes, 18/40 after: the same within chance); a dozen
        // seeds was too few to tell that apart from a real failure.
        int arrived = 0;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var battle = SquadAttack(seed);
            var support = battle.Groups.First(g => g.OriginalOrder == GroupOrder.Suppress);
            float start = System.Numerics.Vector2.Distance(support.Centroid, support.SupportPosition!.Value);
            for (int i = 0; i < 3000 && support.Tactic != Tactic.Suppress; i++) battle.Step();
            float now = System.Numerics.Vector2.Distance(support.Centroid, support.SupportPosition!.Value);
            if (now < start * 0.5f) arrived++;
        }
        Assert.True(arrived >= 10, $"the support squad reached its position in only {arrived}/30 battles");
    }
}

public class DiggingTests
{
    [Fact]
    public void DefendersDigFoxholesAndAttackersDont()
    {
        var battle = Battle.Load(TestData.Source, "scenarios/squad_attack.json", 1);
        for (int i = 0; i < 1200; i++) battle.Step(); // two minutes
        var holes = battle.Map.Craters.Where(c => c.Foxhole).ToList();
        Assert.NotEmpty(holes);
        // Each hole is a cover point claimed by the man who dug it, and he's on the side told to hold.
        foreach (var cp in battle.Map.CoverPoints.Where(c => c.Kind == Map.CoverKind.Foxhole && c.ClaimedBy >= 0))
            Assert.Equal(Units.Side.Red, battle.Soldiers[cp.ClaimedBy].Side);
    }

    [Fact]
    public void AFoxholeProtectsFromEveryDirection()
    {
        var battle = Battle.Load(TestData.Source, "scenarios/squad_attack.json", 1);
        var dirs = new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0.7f, -0.7f) };
        System.Numerics.Vector2 From(System.Numerics.Vector2 p, (float, float) d) => p + new System.Numerics.Vector2(d.Item1, d.Item2) * 60f;
        // Find a patch of open ground: no protection from any direction yet.
        var spot = Enumerable.Range(0, 400).Select(i => new System.Numerics.Vector2(80 + i % 20 * 7, 40 + i / 20 * 6))
            .First(p => dirs.All(d => battle.Map.ProtectionAt(p, From(p, d)) == 0f));
        battle.Map.AddFoxhole(spot);
        foreach (var dir in dirs)
            Assert.Equal(battle.Rules.Combat.FoxholeProtection,
                battle.Map.ProtectionAt(spot, From(spot, dir)));
    }
}
