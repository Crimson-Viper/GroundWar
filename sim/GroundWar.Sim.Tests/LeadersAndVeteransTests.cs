using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Leaders nearby are sergeants, officers and veterans (Core AI Spec open question 5,
/// docs/systems/leaders-and-veterans.md).</summary>
public class LeadersAndVeteransTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    [Fact]
    public void AboutOneManInTenIsAVeteranAndBraverThanMost()
    {
        var b = Load("stress_1000");
        var men = b.Soldiers.Where(s => !s.IsTank && !s.IsTruck && s.CrewOf == null && !s.IsLeader).ToList();
        float share = men.Count(s => s.IsVeteran) / (float)men.Count;
        Assert.InRange(share, 0.07f, 0.13f);
        float vets = men.Where(s => s.IsVeteran).Average(s => s.Bravery);
        float rest = men.Where(s => !s.IsVeteran).Average(s => s.Bravery);
        Assert.InRange(vets - rest, b.Rules.Soldier.VeteranBraveryBonus * 0.6f, b.Rules.Soldier.VeteranBraveryBonus * 1.3f);
    }

    [Fact]
    public void VeteransDontChangeTheBattlesRandomNumbers()
    {
        // Traits come from their own stream: with no veterans at all, every other draw is the same.
        var a = Load("drill_mg", 7);
        var b = Load("drill_mg", 7);
        foreach (var s in b.Soldiers) s.IsVeteran = false;
        Assert.Equal(a.Soldiers.Select(s => s.Position), b.Soldiers.Select(s => s.Position));
        Assert.Equal(a.Soldiers.Select(s => s.Skill), b.Soldiers.Select(s => s.Skill));
    }

    [Fact]
    public void AVeteranCloseByCountsAsALeaderNearby()
    {
        var b = Load("drill_mg");
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Red)) s.Status = SoldierStatus.Dead;
        Run(b, 0.5f);
        var g = b.Groups.First(g => g.Side == Side.Blue && g.HasCohesion);
        var man = g.Members.First(m => !m.IsLeader);
        var mate = g.Members.First(m => !m.IsLeader && m != man);
        foreach (var m in g.Members) m.IsVeteran = false;
        // Send the sergeant (and any officer) far away so only the veteran can count.
        g.Leader!.Position = man.Position + new Vector2(200f, 0f);
        mate.Position = man.Position + new Vector2(10f, 0f);
        b.Hash.Rebuild(b.Soldiers);
        Assert.False(b.SoldierBrain.LeaderNearby(man));

        mate.IsVeteran = true;
        Assert.True(b.SoldierBrain.LeaderNearby(man));

        mate.Position = man.Position + new Vector2(b.Rules.Risk.VeteranRadius + 5f, 0f);
        b.Hash.Rebuild(b.Soldiers);
        Assert.False(b.SoldierBrain.LeaderNearby(man));

        mate.Position = man.Position + new Vector2(10f, 0f);
        mate.Status = SoldierStatus.Wounded; // a wounded veteran steadies nobody
        b.Hash.Rebuild(b.Soldiers);
        Assert.False(b.SoldierBrain.LeaderNearby(man));
    }

    [Fact]
    public void AnotherCompanysOfficerCountsToo()
    {
        var b = Load("battalion");
        Run(b, 0.5f);
        var companies = b.Groups.Where(g => g.Company != null && g.Side == Side.Blue).Select(g => g.Company!).Distinct().ToList();
        Assert.True(companies.Count >= 2);
        var man = companies[0].Squads.First().Members.First(m => !m.IsLeader && m.IsActive);
        var officer = companies[1].HqGroup.Leader!;
        // Clear his own leaders and veterans away.
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Blue && s != man && s != officer && Vector2.Distance(s.Position, man.Position) < 60f))
            s.Status = SoldierStatus.Dead;
        man.Group.Leader!.Status = SoldierStatus.Dead;
        companies[0].HqGroup.Leader!.Status = SoldierStatus.Dead;
        officer.Position = man.Position + new Vector2(15f, 0f);
        b.Hash.Rebuild(b.Soldiers);
        Assert.True(b.SoldierBrain.LeaderNearby(man));
    }
}
