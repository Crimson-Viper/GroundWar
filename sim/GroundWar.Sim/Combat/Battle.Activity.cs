using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>How much thinking each squad does (Core AI spec, "Level of detail"). Each squad is at one of three
/// levels, decided from the battle only, never from the camera:
/// Contact (enemy seen, heard or known close, under fire, or a new order): every man looks and thinks at full rate.
/// Alert (enemy known further off, or holding a place with a front): his men look and think less often.
/// Quiet (marching, in reserve, far behind the front): less often again, and the sergeant thinks less often too.
/// A squad jumps to Contact the moment anything could matter, and every man then looks and decides at once; it drops
/// back only after a quiet spell. A man who looks less often has a better chance on each look, so he spots an enemy
/// about as soon as before. Squads in Contact always think on time; only Alert and Quiet men share a per-tick budget,
/// and take turns when it runs out. See docs/systems/activity-lod.md.</summary>
public sealed partial class Battle
{
    private int _perceiveFrom, _thinkFrom;

    /// <summary>How many times the budget ran out and some quiet men had to wait a tick (for tests and profiling).</summary>
    public int DeferredTicks { get; private set; }

    /// <summary>Squad-ticks spent at each level (Contact, Alert, Quiet), for the runner's --profile report.</summary>
    public long[] ActivityTicks { get; } = new long[3];

    /// <summary>Something has happened that the squad must react to now (a shot heard, a new order).</summary>
    internal void Alarm(Group g)
    {
        g.LastAlarm = Time;
        if (g.Activity != Activity.Contact) Wake(g);
    }

    /// <summary>Set each squad's level for this tick.</summary>
    internal void UpdateActivity()
    {
        var ar = Rules.Activity;
        foreach (var g in _groups)
        {
            // Tanks and gun crews always run in full: there are few of them, and they work to their own timers.
            if (!ar.Enabled || g.IsVehicles || g.IsCrew) { g.Activity = Activity.Contact; continue; }
            // A new order wakes the squad, whoever gave it.
            if (g.Order != g.ActivityOrder || Vector2.DistanceSquared(g.Objective, g.ActivityObjective) > 1f)
            {
                g.ActivityOrder = g.Order;
                g.ActivityObjective = g.Objective;
                g.LastAlarm = Time;
            }
            if (Alarmed(g)) g.LastAlarm = Time;
            Activity level;
            if (Time - g.LastAlarm < ar.QuietSpell) level = Activity.Contact;
            else if (NearestKnown(g) <= ar.AlertRange || g.Order == GroupOrder.Hold && g.Front != null) level = Activity.Alert;
            else level = Activity.Quiet;
            ActivityTicks[(int)level]++;
            if (level == Activity.Contact && g.Activity != Activity.Contact) Wake(g);
            else g.Activity = level;
        }
    }

    /// <summary>Is anything happening that the squad must deal with at full attention?</summary>
    private bool Alarmed(Group g)
    {
        var ar = Rules.Activity;
        if (g.HasBroken || g.Tactic is Tactic.Assault or Tactic.FallBack) return true;
        foreach (var m in g.Members)
        {
            if (!m.IsActive) continue;
            if (m.VisibleEnemies.Count > 0 || m.UnderFire(Time, Rules.Ai.UnderFireWindow)) return true;
        }
        return NearestKnown(g) <= ar.ContactRange;
    }

    private float NearestKnown(Group g)
    {
        float best = float.MaxValue;
        foreach (var c in g.Knowledge.Contacts)
        {
            float d = Vector2.DistanceSquared(c.LastPosition, g.Center);
            if (d < best) best = d;
        }
        return best == float.MaxValue ? best : MathF.Sqrt(best);
    }

    /// <summary>The squad goes to Contact: every man looks and decides now, and so does the sergeant.</summary>
    private void Wake(Group g)
    {
        g.Activity = Activity.Contact;
        g.LastAlarm = Time;
        if (g.NextThink > Time) g.NextThink = Time;
        foreach (var m in g.Members)
        {
            if (m.NextPerceive > Time) m.NextPerceive = Time;
            if (m.NextThink > Time) m.NextThink = Time;
        }
    }

    /// <summary>How many times longer than usual a man at this level waits between looks.</summary>
    internal float PerceiveFactor(Soldier s) => s.Group.Activity switch
    {
        Activity.Alert => Rules.Activity.AlertPerceiveFactor,
        Activity.Quiet => Rules.Activity.QuietPerceiveFactor,
        _ => 1f,
    };

    private float ThinkFactor(Soldier s) => s.Group.Activity switch
    {
        Activity.Alert => Rules.Activity.AlertThinkFactor,
        Activity.Quiet => Rules.Activity.QuietThinkFactor,
        _ => 1f,
    };

    /// <summary>Everyone due to look this tick does, except that men not in Contact share a budget and take turns.</summary>
    internal void PerceiveAll()
    {
        int n = _soldiers.Count, budget = Rules.Activity.Budget, stoppedAt = -1;
        for (int i = 0; i < n; i++)
        {
            int k = (_perceiveFrom + i) % n;
            var s = _soldiers[k];
            if (!s.IsActive || Time < s.NextPerceive) continue;
            float f = PerceiveFactor(s);
            if (f > 1f)
            {
                if (budget <= 0) { if (stoppedAt < 0) stoppedAt = k; continue; }
                budget--;
            }
            Perceive(s);
            s.NextPerceive = Time + Rules.Perception.Interval * f;
        }
        if (stoppedAt >= 0) { _perceiveFrom = stoppedAt; DeferredTicks++; }
    }

    private void ThinkAll()
    {
        float thinkInterval = Rules.Ai.ThinkInterval;
        int n = _soldiers.Count, budget = Rules.Activity.Budget, stoppedAt = -1;
        for (int i = 0; i < n; i++)
        {
            int k = (_thinkFrom + i) % n;
            var s = _soldiers[k];
            if (!s.IsActive || Time < s.NextThink) continue;
            float f = s.IsTank ? 1f : ThinkFactor(s);
            if (f > 1f)
            {
                if (budget <= 0) { if (stoppedAt < 0) stoppedAt = k; continue; }
                budget--;
            }
            if (s.IsTank) _tankBrain.Think(s);
            else _brain.Think(s);
            // Men in a fight think often; men with nothing going on think less often, and less again in a quiet squad.
            bool busy = s.IsMoving || s.VisibleEnemies.Count > 0 || s.UnderFire(Time, Rules.Ai.UnderFireWindow);
            s.NextThink = Time + thinkInterval * MathF.Max(busy ? 1f : 2.5f, f) * Rng.Range(0.8f, 1.2f);
        }
        if (stoppedAt >= 0) { _thinkFrom = stoppedAt; DeferredTicks++; }
    }
}
