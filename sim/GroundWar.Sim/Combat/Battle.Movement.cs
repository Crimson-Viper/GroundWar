using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

public sealed partial class Battle
{
    private void Move(Soldier s)
    {
        if (s.Path == null || s.MoveMode == MoveMode.None) return;
        if (Time < s.FlatUntil) { s.Stance = Stance.Prone; return; } // heard a shell coming: down and stay down
        var sr = Rules.Soldier;
        float speed = s.MoveMode switch
        {
            MoveMode.Run => sr.RunSpeed,
            MoveMode.Crawl => sr.CrawlSpeed,
            _ => sr.WalkSpeed,
        };
        if (s.Status == SoldierStatus.Wounded) speed *= Rules.Standing.WoundedCrawlSpeed;
        else if (s.MoveMode == MoveMode.Run) speed *= 1f - Rules.Fatigue.Slowdown * Tired(s); // a tired man can't sprint as fast
        else if (s.MoveMode != MoveMode.Crawl) speed *= 1f - Rules.Fatigue.MarchSlowdown * Tired(s); // a tired man marches slower
        if (Map.InCrater(s.Position)) speed *= sr.CraterSpeedFactor;
        if (s.MoraleState == MoraleState.Shaken && s.Action != SoldierAction.Flee) speed *= 0.9f;
        if (s.IsActive && s.Action != SoldierAction.Flee && MateRightAhead(s)) speed *= Rules.Squad.IntervalSlowdown;
        speed *= Map.SpeedFactor(s.Position, Core.Geo.SafeNormalize(s.Path[s.PathIndex] - s.Position, s.Facing));
        if (Map.Wire.Count > 0) speed *= InTheWire(s); // caught in the wire, or stopped to cut it
        s.Stance = s.MoveMode == MoveMode.Crawl || !s.IsActive ? Stance.Prone : Stance.Standing;
        if (s.MoveMode == MoveMode.Run && !s.IsTank) s.StirredUntil = Time + Rules.Perception.RunExposure; // he can't vanish the moment he drops

        float remaining = speed * Dt;
        while (remaining > 0f && s.Path != null)
        {
            var target = s.Path[s.PathIndex];
            var delta = target - s.Position;
            float dist = delta.Length();
            if (dist <= remaining)
            {
                s.Position = target;
                remaining -= dist;
                s.PathIndex++;
                if (s.PathIndex >= s.Path.Count)
                {
                    s.Path = null;
                    s.MoveMode = MoveMode.None;
                    s.Destination = null;
                    if (s.IsActive) _brain.OnArrived(s);
                }
            }
            else
            {
                s.Facing = delta / dist;
                s.Position += s.Facing * remaining;
                remaining = 0f;
            }
        }

        bool atHub = false;
        if (s.Action == SoldierAction.Flee && (DistanceToRearEdge(s) <= Rules.Ai.MapEdgeRoutDistance || (atHub = AtOwnHub(s))))
        {
            s.Status = SoldierStatus.Routed;
            s.Path = null;
            s.MoveMode = MoveMode.None;
            s.Thought = atHub ? "Left the battlefield by train from the rail hub" : "Routed off the field";
            ReleaseCover(s);
            Note(s, atHub ? "has fled the battlefield (on a train out from the rail hub)" : "has fled the battlefield");
        }
    }

    internal float DistanceToRearEdge(Soldier s)
    {
        var r = s.Group.Rear;
        float best = float.MaxValue;
        if (r.X < -0.3f) best = MathF.Min(best, s.Position.X);
        if (r.X > 0.3f) best = MathF.Min(best, Map.Width - s.Position.X);
        if (r.Y < -0.3f) best = MathF.Min(best, s.Position.Y);
        if (r.Y > 0.3f) best = MathF.Min(best, Map.Height - s.Position.Y);
        return best;
    }

    internal float DistanceToEdge(Vector2 p) =>
        MathF.Min(MathF.Min(p.X, Map.Width - p.X), MathF.Min(p.Y, Map.Height - p.Y));

    internal Vector2 RearEdgePoint(Soldier s)
    {
        var r = s.Group.Rear;
        var p = s.Position + r * 1000f;
        return Map.Clamp(p, 1f);
    }

    /// <summary>Send a soldier along a path. Returns false if the spot can't be reached.</summary>
    internal bool SetMove(Soldier s, Vector2 destination, MoveMode mode)
    {
        var path = Map.Nav.FindPath(s.Position, destination);
        if (path == null || path.Count == 0) return false;
        s.Path = path;
        s.PathIndex = 0;
        s.MoveMode = mode;
        s.Destination = path[^1];
        return true;
    }

    internal void StopMoving(Soldier s)
    {
        s.Path = null;
        s.MoveMode = MoveMode.None;
        s.Destination = null;
    }

    /// <summary>Squad drill: keep your interval. A squad mate a few metres ahead, in the way he is going, and he eases
    /// off until the gap opens, so men strung along the same path spread out instead of walking in a clump.</summary>
    private bool MateRightAhead(Soldier s)
    {
        if (s.Path == null) return false;
        var dir = Core.Geo.SafeNormalize(s.Path[s.PathIndex] - s.Position, s.Facing);
        float gap = Rules.Squad.KeepInterval;
        foreach (var m in s.Group.Members)
        {
            if (m == s || !m.IsActive) continue;
            var d = m.Position - s.Position;
            float dist2 = d.LengthSquared();
            if (dist2 > gap * gap || dist2 < 1e-4f) continue;
            if (Vector2.Dot(d, dir) > 0.5f * MathF.Sqrt(dist2)) return true; // within 60 degrees of straight ahead
        }
        return false;
    }
}
