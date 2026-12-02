using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Holding fire to save ammunition (Core AI Spec open question 3, docs/systems/saving-ammunition.md).</summary>
public class SavingAmmoTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    private static void SetRounds(Soldier s, float share)
    {
        int full = s.Weapon.MagazineSize * (s.Weapon.Magazines + 1);
        int left = (int)MathF.Round(full * share);
        s.SpareMagazines = left / s.Weapon.MagazineSize;
        s.Magazine = left - s.SpareMagazines * s.Weapon.MagazineSize;
    }

    [Fact]
    public void TheFurthestHeFiresShrinksWithHisRounds()
    {
        var b = Load("drill_mg");
        var s = b.Soldiers.First(m => m.Side == Side.Blue && m.Weapon.Name == "Bolt-action rifle");
        var fd = b.Rules.FireDiscipline;
        SetRounds(s, 1f);
        Assert.Equal(s.Weapon.Range, b.SavingAmmoRange(s), 1);
        SetRounds(s, fd.SaveAmmoShare + 0.05f);
        Assert.Equal(s.Weapon.Range, b.SavingAmmoRange(s), 1);
        SetRounds(s, fd.SaveAmmoShare / 2f);
        float half = b.SavingAmmoRange(s);
        Assert.InRange(half, fd.SaveAmmoRange + 1f, s.Weapon.Range - 1f);
        SetRounds(s, 0.01f);
        Assert.InRange(b.SavingAmmoRange(s), fd.SaveAmmoRange - 1f, fd.SaveAmmoRange + 10f);
    }

    [Fact]
    public void LowOnRoundsHeLetsALongShotGoButAnswersTheManFiringAtHim()
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        var s = b.Soldiers.First(m => m.Side == Side.Blue && m.IsActive && m.Weapon.Name == "Bolt-action rifle");
        var e = b.Soldiers.First(m => m.Side == Side.Red && m.IsActive && !m.IsTank);
        e.Position = s.Position + new Vector2(300f, 0f);
        e.Stance = Stance.Standing;
        s.VisibleEnemies.Clear();
        s.VisibleEnemies.Add(e);
        e.Target = null;

        SetRounds(s, 1f);
        Assert.Same(e, b.SoldierBrain.PickTarget(s));

        SetRounds(s, 0.2f); // well under half: 300 m is too far for what he has left
        Assert.Null(b.SoldierBrain.PickTarget(s));
        Assert.Equal(300f, b.SoldierBrain.LetGoForAmmo!.Value, 0);

        e.Target = s; e.LastFiredTime = b.Time; // ...unless that man is shooting at him
        Assert.Same(e, b.SoldierBrain.PickTarget(s));

        e.Target = null;
        e.Position = s.Position + new Vector2(60f, 0f); // close enough to be worth a round
        Assert.Same(e, b.SoldierBrain.PickTarget(s));
    }
}
