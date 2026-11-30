using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Tiredness (Core AI spec, "Attacks run out of steam", Agreed 29 Nov 2026). Marching tires men a little, running
/// more, a close assault most, and taking ground more again. Standing still with nobody shooting at him, a man gets
/// his breath back slowly. A tired man moves slower, shoots worse and takes less danger, and a squad whose men are
/// worn out stops its attack where it is. Attacks therefore weaken as they go and stop on their own, which lets a
/// front settle where both sides are spent. See docs/systems/tiredness.md.
/// </summary>
public sealed partial class Battle
{
    private void UpdateFatigue(Soldier s)
    {
        var fr = Rules.Fatigue;
        if (!fr.Enabled || s.IsTank) return;
        float rate;
        if (s.IsMoving)
            rate = s.TaskAssault && s.MoveMode == MoveMode.Run ? fr.AssaultPerSecond
                 : s.MoveMode switch { MoveMode.Run => fr.RunPerSecond, MoveMode.Crawl => fr.CrawlPerSecond, _ => fr.WalkPerSecond };
        else if (s.Action == SoldierAction.Dig) rate = fr.DigPerSecond;
        else if (!s.UnderFire(Time, Rules.Ai.UnderFireWindow)) rate = -fr.RestPerSecond;
        else rate = 0f;
        s.Fatigue = Math.Clamp(s.Fatigue + rate * Dt, 0f, 100f);
        // Working in shifts: a man who has worked himself tired stops deepening his hole and working on the squad's
        // works until he has rested back down (the brain reads RestingFromWork).
        if (fr.WorkRestAbove > 0f)
        {
            if (s.Fatigue >= fr.WorkRestAbove) s.RestingFromWork = true;
            else if (s.Fatigue <= fr.WorkBackBelow) s.RestingFromWork = false;
        }
    }

    internal void UpdateFatigueForTest(Soldier s) => UpdateFatigue(s);
    internal void MoveForTest(Soldier s) => Move(s);

    /// <summary>How much tiredness is telling on him, 0 to 1. It grows with the square of his fatigue: a little tired
    /// barely shows (25 fatigue is 6%), worn out tells hard (80 fatigue is 64%).</summary>
    internal static float Tired(Soldier s) { float f = s.Fatigue * 0.01f; return f * f; }

    /// <summary>The squad has taken its objective: the effort catches up with the men.</summary>
    internal void TireForTakingGround(Group g)
    {
        if (!Rules.Fatigue.Enabled) return;
        foreach (var m in g.Members) if (m.IsEffective) m.Fatigue = MathF.Min(100f, m.Fatigue + Rules.Fatigue.TakingGround);
    }
}
