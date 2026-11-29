using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Dug positions deepen while held and decay when left (Core AI spec, Agreed 29 Nov 2026). A man holding in his
/// foxhole with nothing to shoot keeps digging it deeper, a little more protection each minute, up to a deep hole. A
/// hole nobody is in loses its depth, and in the end caves in, no better than a shell crater. Upkeep from the supply
/// chain is still to come (there is no logistics yet), so for now a hole a man is in is kept up for free.
/// See docs/systems/positions.md.
/// </summary>
public sealed partial class Battle
{
    private float _nextPositionCheck;

    /// <summary>A man in his own hole, working on it: it gets deeper.</summary>
    private void Deepen(Soldier s, Crater hole)
    {
        var pr = Rules.Positions;
        if (!pr.Enabled || hole.Depth >= 1f) { s.Action = SoldierAction.Idle; return; }
        hole.Depth = MathF.Min(1f, hole.Depth + Dt / pr.DeepenTime);
        hole.BareFor = 0f;
        if (hole.Depth >= 1f)
        {
            s.Action = SoldierAction.Idle;
            s.Thought = "Dug in deep";
            Note(s, "has dug his foxhole deep", LogKind.Thought);
        }
    }

    /// <summary>Every few seconds: holes nobody is in lose depth, and bare ones in the end cave in.</summary>
    private void UpdatePositions()
    {
        var pr = Rules.Positions;
        if (!pr.Enabled || Time < _nextPositionCheck || Map.Foxholes.Count == 0) return;
        _nextPositionCheck = Time + pr.CheckInterval;
        foreach (var h in Map.Foxholes)
        {
            if (h.CavedIn) continue;
            if (Manned(h, pr.ManRadius)) { h.BareFor = 0f; continue; }
            if (h.Depth > 0f) { h.Depth = MathF.Max(0f, h.Depth - pr.CheckInterval / pr.DecayTime); continue; }
            h.BareFor += pr.CheckInterval;
            if (h.BareFor >= pr.CaveInAfter) h.CavedIn = true;
        }
    }

    private bool Manned(Crater h, float r)
    {
        foreach (var o in Hash.Near(Side.Blue, h.Center, r)) if (o.IsEffective) return true;
        foreach (var o in Hash.Near(Side.Red, h.Center, r)) if (o.IsEffective) return true;
        return false;
    }

    /// <summary>For tests: run the hole check now, as if <paramref name="seconds"/> had gone by since the last one.</summary>
    internal void UpdatePositionsForTest(float seconds)
    {
        var keep = Rules.Positions.CheckInterval;
        Rules.Positions.CheckInterval = seconds;
        _nextPositionCheck = 0f;
        UpdatePositions();
        Rules.Positions.CheckInterval = keep;
    }
}
