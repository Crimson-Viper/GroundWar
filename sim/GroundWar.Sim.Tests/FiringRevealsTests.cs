using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Firing gives a man's position away, heavier weapons more and for longer
/// (docs/systems/spotting-and-shooting.md, "Firing gives you away").</summary>
public class FiringRevealsTests
{
    private static Battle Load(string name = "drill_mg") => Battle.Load(TestData.Source, $"scenarios/{name}.json", 1);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    [Fact]
    public void WeaponsLoadTheirSignatureAndMarkedTime()
    {
        var w = TestData.Data.Weapons;
        Assert.True(w["lmg"].Signature > w["rifle"].Signature);
        Assert.True(w["lmg"].MarkedTime > w["rifle"].MarkedTime);
        Assert.True(w["mortar_he"].Signature > w["lmg"].Signature);
        Assert.True(w["mortar_he"].MarkedTime > w["lmg"].MarkedTime);
    }

    [Fact]
    public void AMachineGunnerStaysMarkedLongerThanARifleman()
    {
        var b = Load();
        Run(b, 0.5f);
        var men = b.Soldiers.Where(s => !s.IsTank).ToList();
        var rifleman = men.First(s => s.Weapon.Id == "rifle");
        var gunner = men.First(s => s.Weapon.IsMachineGun);
        b.Expose(rifleman, rifleman.Weapon.Signature, rifleman.Weapon.MarkedTime);
        b.Expose(gunner, gunner.Weapon.Signature, gunner.Weapon.MarkedTime);
        Run(b, rifleman.Weapon.MarkedTime + 0.5f);
        Assert.True(b.Time >= rifleman.ExposedUntil, "the rifleman has faded back");
        Assert.True(b.Time < gunner.ExposedUntil, "the machine gunner is still marked");
    }

    [Fact]
    public void AHeavyWeaponIsPickedOutFromFurtherOff()
    {
        var b = Load();
        Run(b, 0.5f);
        var target = b.Soldiers.First(s => !s.IsTank && s.Weapon.Id == "rifle");
        target.Path = null; target.MoveMode = MoveMode.None; target.Stance = Stance.Crouched;
        target.Action = SoldierAction.Idle;
        float quiet = b.SpotChance(target, 380f);
        b.Expose(target, 1f, 3f);
        float rifle = b.SpotChance(target, 380f);
        target.ExposedUntil = -999f;
        b.Expose(target, 2.5f, 10f);
        float mg = b.SpotChance(target, 380f);
        Assert.True(rifle > quiet * 2f, $"quiet {quiet} rifle {rifle}");
        Assert.True(mg > rifle * 1.5f, $"rifle {rifle} mg {mg}");
    }

    [Fact]
    public void AManWhoFiredCannotLieHiddenUntilHisMarkFades()
    {
        var b = Load("drill_ambush");
        Run(b, 0.5f);
        // An ambusher lying in concealing ground (woods, hedge or crops), so lying still hides him.
        var target = b.Soldiers.First(s => !s.IsTank && s.Side == Side.Red && b.Map.Concealment(s.Position, 2) < 1f);
        target.Path = null; target.MoveMode = MoveMode.None; target.Stance = Stance.Prone;
        target.Action = SoldierAction.Idle;
        Assert.Equal(0f, b.SpotChance(target, 150f));
        b.Expose(target, target.Weapon.Signature, target.Weapon.MarkedTime);
        Assert.True(b.SpotChance(target, 150f) > 0f);
        Run(b, target.Weapon.MarkedTime + 0.5f);
        Assert.Equal(0f, b.SpotChance(target, 150f));
        target.StirredUntil = b.Time + 1f; // just dropped after a run: he can't vanish yet
        Assert.True(b.SpotChance(target, 150f) > 0f);
    }

    [Fact]
    public void FiringMarksTheManForHisWeaponsTime()
    {
        var b = Load();
        Run(b, 3f);
        // Run the drill until somebody fires: he must be marked for his weapon's time.
        for (int i = 0; i < 6000 && !b.Soldiers.Any(s => s.ShotsFired > 0 && !s.IsTank); i++) b.Step();
        var shooter = b.Soldiers.First(s => s.ShotsFired > 0 && !s.IsTank);
        Assert.Equal(shooter.LastFiredTime + shooter.Weapon.MarkedTime, shooter.ExposedUntil, 2);
        Assert.Equal(shooter.Weapon.Signature, shooter.ExposedSignature, 2);
    }
}
