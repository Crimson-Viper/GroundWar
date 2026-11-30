using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Cut-off squads head home (Core AI spec, "Supply caps readiness ... Squads cut off from their side try to get back to
/// friendly lines", Agreed 29 Nov 2026). A squad holding ground whose line to every depot in reach has been cut for a
/// good while gives up the post and makes for the nearest of its own squads that still has supply, by the squad routes
/// (which keep out of the enemy's sight where they can). It tells its commander it is coming back. Nothing marks where
/// "our lines" are: home is simply wherever the nearest squad of its side still has an open line to a depot.
/// See docs/systems/supply.md.
/// </summary>
public sealed partial class Battle
{
    /// <summary>After the supply check: a squad cut off long enough breaks out for friendly lines.</summary>
    private void MaybeHeadHome(Group g)
    {
        var sr = Rules.Supply;
        if (g.Supplied) { g.CutSince = -1f; if (g.Order == GroupOrder.Hold) g.HeadingHome = false; return; }
        if (g.CutSince < 0f) g.CutSince = Time;
        if (sr.HeadHomeAfter <= 0f || g.HeadingHome || Time - g.CutSince < sr.HeadHomeAfter) return;
        if (g.SupplyNote.StartsWith("no depot")) return; // nowhere in reach to get back to
        if (!g.HasCohesion || g.HasBroken || g.Order != GroupOrder.Hold || g.Nerve >= SquadNerve.Wavering) return;
        // Not in the middle of a close fight: getting up and leaving under the enemy's nose is worse than staying.
        foreach (var c in g.Knowledge.Contacts)
            if (Time - c.LastSeen < 10f && Vector2.Distance(c.LastPosition, g.Center) < sr.HeadHomeNotWithin) return;
        if (HomeFor(g) is not Vector2 home) return;
        g.HeadingHome = true;
        g.Order = GroupOrder.Advance;
        g.MoveOnly = true;
        g.Objective = Map.Nav.NearestWalkable(Map.Clamp(home, 2f));
        g.ObjectiveRadius = 15f;
        g.PostOrdered = false;
        g.NextThink = Time;
        Note(g, $"{g.Name} has been cut off for {(Time - g.CutSince) / 60f:0} min: making for friendly lines ({Vector2.Distance(g.Center, home):0} m)", LogKind.Key);
        if (_hq[(int)g.Side] != null || g.Company != null) SendReport(g, "cut off, making our way back to our lines", false, MessageKind.FellBack);
    }

    /// <summary>Where a cut-off squad heads: a little behind the nearest squad of its side that still has supply, or
    /// failing that, its nearest depot.</summary>
    private Vector2? HomeFor(Group g)
    {
        Group? best = null;
        float bestD = float.MaxValue;
        foreach (var o in _groups)
        {
            if (o == g || o.Side != g.Side || !o.Supplied || o.IsVehicles || o.IsCrew || o.IsCarriers || o.CountEffective == 0) continue;
            float d = Vector2.Distance(o.Center, g.Center);
            if (d < bestD) { best = o; bestD = d; }
        }
        if (best != null) return best.Center + best.Rear * Rules.Supply.HomeBehind;
        Vector2? depot = null;
        bestD = float.MaxValue;
        foreach (var d in _depots)
        {
            if (d.Side != g.Side || d.Lost) continue;
            float dist = Vector2.Distance(d.Position, g.Center);
            if (dist < bestD) { bestD = dist; depot = d.Position; }
        }
        return depot;
    }

    /// <summary>For tests: move the clock on without running the battle.</summary>
    internal void AdvanceTimeForTest(float seconds)
    {
        int ticks = (int)MathF.Round(seconds / Dt);
        Tick += ticks;
        Time = Tick * Dt;
    }
}
