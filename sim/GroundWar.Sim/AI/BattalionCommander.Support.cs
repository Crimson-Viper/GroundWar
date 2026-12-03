using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

public sealed partial class BattalionCommander
{
    /// <summary>His machine-gun sections and tank platoons that are with no company and have nothing else to do:
    /// on the battlefield, not on their way to a company already, not waiting for an order the scenario has
    /// written for them.</summary>
    private List<Group> FreeSupport(Battalion bn)
    {
        foreach (var g in bn.SupportSent.Where(kv => kv.Key.Company == kv.Value || kv.Key.CountEffective == 0).Select(kv => kv.Key).ToList())
            bn.SupportSent.Remove(g);
        return _b.Groups.Where(g => g.Side == bn.Side && g.Company == null && g.CountEffective > 0 && !g.OnTrain
            && (g.IsAsset && g.Mortars == null || g.IsVehicles)
            && !g.IsGarrison && !g.IsHqStaff && !g.IsCarriers && !g.IsCrew
            && !bn.SupportSent.ContainsKey(g) && !_b.HasScheduledOrder(g)).ToList();
    }

    /// <summary>Each look, he gives out the machine guns and tanks he still has under his own hand: an attacker to
    /// his attacks (the place he believes most strongly held first), a defender to the companies holding his key
    /// points (the one nearest the enemy first). One section and one tank platoon to a company. They stay with the
    /// company after that. See docs/systems/attaching-support.md.</summary>
    private void AttachSupport(Battalion bn)
    {
        if (!R.AttachSupport) return;
        var free = FreeSupport(bn);
        if (free.Count == 0) return;
        var needs = new List<(Company C, string Why)>();
        if (bn.Posture == Posture.Attack)
        {
            // One company of each attack gets them: the first he named (the fittest), its main effort.
            foreach (var grp in bn.Tasks.Where(kv => kv.Value.Kind is BattalionTaskKind.Attack or BattalionTaskKind.Counterattack && kv.Value.Point != null)
                         .GroupBy(kv => kv.Value.Point!)
                         .OrderByDescending(g => EnemyStrengthAt(bn, g.Key, assumeGarrison: false))
                         .ThenBy(g => g.Min(kv => kv.Value.Issued)))
            {
                var c = grp.OrderByDescending(kv => bn.NewsOf(kv.Key).Strength).ThenBy(kv => kv.Key.Id).First().Key;
                needs.Add((c, $"for the attack on {(grp.Key.IsHq ? "the enemy HQ" : grp.Key.Name)}"));
            }
        }
        else
        {
            foreach (var (c, t) in bn.Tasks.Where(kv => kv.Value.Kind is BattalionTaskKind.Hold or BattalionTaskKind.Counterattack && kv.Value.Point != null)
                         .OrderBy(kv => Vector2.Distance(kv.Value.Point!.Position, bn.EnemyHq.Position)).ThenBy(kv => kv.Key.Id))
                needs.Add((c, t.Kind == BattalionTaskKind.Hold ? $"to hold {t.Point!.Name}" : $"for the counterattack on {t.Point!.Name}"));
        }
        foreach (var (c, why) in needs)
        {
            if (c.CommanderDown || bn.StrengthOf(c) < R.SpentStrength) continue;
            foreach (bool tanks in new[] { false, true })
            {
                if (Has(bn, c, tanks)) continue;
                var g = free.Where(x => x.IsVehicles == tanks).OrderBy(x => Vector2.Distance(x.Centroid, c.Centroid)).ThenBy(x => x.Id).FirstOrDefault();
                if (g == null) continue;
                free.Remove(g);
                bn.SupportSent[g] = c;
                _b.SendOrder(g, new Order { Kind = OrderKind.Attach, AttachTo = c });
                Say(bn, $"Gives {g.Name} to {c.Name} {why}.");
            }
        }
    }

    /// <summary>The company already has a machine-gun section (or a tank platoon) from battalion, or one on its way.</summary>
    private static bool Has(Battalion bn, Company c, bool tanks) =>
        bn.SupportSent.Any(kv => kv.Value == c && kv.Key.IsVehicles == tanks)
        || c.Squads.Any(g => g.CountEffective > 0 && (tanks ? g.IsVehicles : g.IsAsset && g.Mortars == null));
}
