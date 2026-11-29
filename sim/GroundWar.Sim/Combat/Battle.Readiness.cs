using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Readiness (Core AI spec, "Readiness, not only odds", Agreed 29 Nov 2026): how fit a company is to make an attack,
/// from 0 to 1. It is made of rested men (tiredness), steady nerves and ammunition, over the men still fit to fight;
/// losses are counted separately, in strength. A fresh company is 1. Company commanders refuse an attack when their
/// company is spent, and battalion won't pick a company that has reported itself spent, even at good odds.
/// See docs/systems/readiness.md.
/// </summary>
public sealed partial class Battle
{
    public float Readiness(Company c)
    {
        var rr = Rules.Readiness;
        if (!rr.Enabled) return 1f;
        float rest = 0f, nerve = 0f, ammo = 0f;
        int n = 0;
        foreach (var g in c.Squads)
        {
            if (g.IsVehicles || g.IsCrew) continue;
            foreach (var m in g.Members)
            {
                if (!m.IsEffective || m.IsTank) continue;
                n++;
                rest += 1f - Tired(m);
                nerve += m.Bravery > 0f ? Math.Clamp(m.Nerve / m.Bravery, 0f, 1f) : 1f;
                ammo += AmmoShare(m);
            }
        }
        if (n == 0) return 0f;
        // Supply caps readiness: a company short of rations can't get back to full, however long it rests.
        return MathF.Min(RationCap(c), Math.Clamp((rr.RestWeight * rest + rr.NerveWeight * nerve + rr.AmmoWeight * ammo) / n, 0f, 1f));
    }

    /// <summary>Rounds left over rounds he started with.</summary>
    internal static float AmmoShare(Soldier m)
    {
        var w = m.Weapon;
        float full = w.MagazineSize * (1 + w.Magazines);
        if (full <= 0f) return 1f;
        return Math.Clamp((m.Magazine + m.SpareMagazines * w.MagazineSize) / full, 0f, 1f);
    }

    /// <summary>How prepared (0 to 1) a company is now: time settled with no new order, over the full preparation time.</summary>
    public float Preparation(Company c) =>
        Rules.Readiness.Enabled ? Math.Clamp((Time - c.SettledSince) / MathF.Max(1f, Rules.Readiness.PrepTime), 0f, 1f) : 0f;
}
