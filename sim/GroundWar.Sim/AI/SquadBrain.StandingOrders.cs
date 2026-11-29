using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Standing habits of a squad with no new orders (Core AI spec, "With no new orders"): it contests the ground it is on
/// from the best cover near its post, moves there as a squad when it is out of position, and goes back to its post
/// once a fight that pushed it back has died down. See docs/systems/standing-orders.md.
/// </summary>
public sealed partial class SquadBrain
{
    private Data.StandingRules Sr => _b.Rules.Standing;

    /// <summary>A Hold order: defend the hold position, with the standing habits on top.</summary>
    private void Hold(Group g)
    {
        // A squad that took up a hold on its own (called off an attack, finished suppressing, pulled back from an
        // attack) makes that spot its post.
        g.Post ??= g.HoldPosition;
        if (StandingHabits(g)) { MoveTowards(g, g.HoldPosition); return; }
        Defend(g, g.HoldPosition, g.ObjectiveRadius);
    }

    /// <summary>Returns true when the squad should move to its hold position as a squad rather than defend.</summary>
    private bool StandingHabits(Group g)
    {
        if (!g.HasCohesion || g.IsVehicles || g.Teams.Count == 0) return false;
        bool quiet = _b.Time - g.LastUnderFire > Sr.ResiteQuietTime;

        ReturnToPost(g, quiet);

        // Out of position with no enemy about: go there together, not one man at a time.
        float far = Vector2.Distance(g.Centroid, g.HoldPosition);
        bool onTheWay = g.Tactic is Tactic.Travel or Tactic.Bounding;
        if (far > g.ObjectiveRadius + (onTheWay ? 5f : Sr.TravelBeyond)) // once moving, keep going until there
        {
            if (quiet && _contacts.Count == 0 && g.Nerve <= SquadNerve.Shaken)
            {
                if (!onTheWay) _b.Note(g, $"{g.Name}: moving to its position");
                return true;
            }
            return false;
        }

        if (quiet && _b.Time >= g.NextResite) Resite(g);
        return false;
    }

    /// <summary>Pushed back from its post (fell back, rallied somewhere else)? Once things have been quiet a good
    /// while, the squad is steady and no enemy has been seen near the post, it goes back.</summary>
    private void ReturnToPost(Group g, bool quiet)
    {
        if (g.Post is not Vector2 post) return;
        if (Vector2.Distance(g.HoldPosition, post) <= Sr.ContestLeash + 5f) return;
        if (g.Nerve != SquadNerve.Steady || g.WentToGround) return;
        if (_b.Time - g.LastUnderFire < Sr.ReturnQuietTime || _b.Time - g.LastFallBack < Sr.ReturnQuietTime) return;
        foreach (var c in g.Knowledge.Contacts)
            if (_b.Time - c.LastSeen < Sr.ReturnQuietTime && Vector2.Distance(c.LastPosition, post) < Sr.PostClearRange) return;
        _b.Note(g, $"{g.Name}: quiet again, going back to its post", LogKind.Key);
        g.HoldPosition = post;
        g.LastFallBack = -999f;
        g.NextResite = _b.Time + Sr.ResiteInterval;
    }

    /// <summary>Contest from the best cover: if the squad's spot gives its men little cover against the front, the
    /// sergeant looks for a better one within reach of the post and moves the squad there.</summary>
    private void Resite(Group g)
    {
        g.NextResite = _b.Time + Sr.ResiteInterval;
        if (g.PostOrdered || g.IsCompanyHq || g.IsHqStaff || g.Nerve >= SquadNerve.Wavering) return;
        if (g.HoldingFire) return; // lying in wait: don't give the position away by moving
        int men = g.CountEffective;
        if (men == 0) return;

        var front = Geo.SafeNormalize(g.Front ?? g.Facing, Vector2.UnitY);
        var here = g.HoldPosition;
        float r = g.ObjectiveRadius;
        float current = SpotScore(here, r, front, men);
        if (current >= 1f) return; // enough cover for everyone already

        var anchor = g.Post ?? here;
        var enemy = NearestContact(here);
        float enemyDist = enemy is Vector2 e0 ? Vector2.Distance(here, e0) : float.MaxValue;
        float step = MathF.Max(10f, r);
        Vector2 best = here;
        float bestScore = current;
        for (float y = -Sr.ContestLeash; y <= Sr.ContestLeash; y += step)
        for (float x = -Sr.ContestLeash; x <= Sr.ContestLeash; x += step)
        {
            var p = anchor + new Vector2(x, y);
            if (Vector2.DistanceSquared(p, anchor) > Sr.ContestLeash * Sr.ContestLeash) continue;
            p = _b.Map.Clamp(p, 3f);
            // Contest, don't advance: no further towards the front, and no closer to a known enemy, than now
            // (a little slack for the grid).
            if (Vector2.Dot(p - here, front) > 5f) continue;
            if (enemy is Vector2 e && Vector2.Distance(p, e) < enemyDist - 10f) continue;
            float score = SpotScore(p, r, front, men) - Vector2.Distance(p, here) / Sr.ContestLeash * 0.15f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        if (bestScore < current + Sr.ResiteGain) return;
        best = _b.Map.Nav.NearestWalkable(best);
        _b.Note(g, $"{g.Name}: little cover here, moving to better ground {Vector2.Distance(best, here):0} m away");
        g.HoldPosition = best;
    }

    /// <summary>How good a spot is to hold: the share of the squad that can find firing cover against the front there
    /// (capped at all of them), plus a little for concealment.</summary>
    private float SpotScore(Vector2 p, float radius, Vector2 front, int men)
    {
        int good = 0;
        foreach (var c in _b.Map.CoverNear(p, radius))
        {
            if (!c.CanFire) continue;
            if (_b.Map.ProtectionAt(c.Position, c.Position + front * 150f) >= Sr.GoodCover) good++;
            if (good >= men) break;
        }
        int hidden = 0;
        var side = Geo.Perp(front) * radius * 0.5f;
        foreach (var q in new[] { p, p + side, p - side })
            if (_b.Map.Concealment(q, 2) <= _b.Rules.FireDiscipline.ConcealmentAtMost) hidden++;
        return MathF.Min(1f, good / (float)men) + 0.3f * hidden / 3f;
    }
}
