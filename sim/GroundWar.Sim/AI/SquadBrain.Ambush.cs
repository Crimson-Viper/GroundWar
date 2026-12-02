using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Squad battle drill: reacting to an ambush. A squad on the move that is fired on from close by an enemy it wasn't
/// looking for (not the one on its objective) either assaults straight through him, if he is very close and the squad
/// is still fit to do it, or breaks contact: the gun team fires on the ambushers while the rifle team bounds out of
/// their sight, then they swap, until the squad is out of the killing ground. Then it carries on, its route planned
/// round them, or holds once clear and reports. See docs/systems/squad-drill.md.
/// </summary>
public sealed partial class SquadBrain
{
    private Data.DrillRules Dr => _b.Rules.Drill;

    /// <summary>Returns true while the squad is dealing with an ambush (and has been given its moves).</summary>
    private bool ReactToAmbush(Group g)
    {
        if (!g.HasCohesion || g.Teams.Count == 0) return false;
        if (g.BreakContactTo is Vector2 spot) return BreakContact(g, spot);
        if (g.Order != GroupOrder.Advance) return false;
        if (g.Tactic == Tactic.Assault)
        {
            // Assaulting through an ambush: keep going until the ambushers are dealt with or gone.
            if (_b.Time - g.LastBrokeContact > Dr.BreakContactTime) return false;
            var target = NearestContact(g.Centroid);
            if (target is Vector2 t && Vector2.Distance(t, g.Centroid) < R.AssaultRange) { Assault(g, t, null); return true; }
            _b.Note(g, $"{g.Name}: through the ambush, carrying on");
            g.Route = null;
            return false;
        }
        if (_b.Time - g.LastBrokeContact < Dr.AmbushCooldown) return false;

        // Ambushed: under fire right now, from an enemy close by who isn't the one we're going for.
        if (_b.Time - g.LastUnderFire > 3f) return false;
        var centre = g.Centroid;
        var near = NearestContact(centre);
        if (near is not Vector2 enemy) return false;
        float d = Vector2.Distance(centre, enemy);
        if (d > Dr.AmbushRange) return false;
        if (Vector2.Distance(enemy, g.Objective) < g.ObjectiveRadius + Dr.ObjectiveClear) return false; // that's the fight we came for

        bool fit = g.Nerve == SquadNerve.Steady && g.CountEffective >= g.StartStrength * Dr.AssaultThroughStrength;
        if (d <= Dr.AssaultThroughRange && fit)
        {
            _b.Note(g, $"{g.Name}: ambushed at {d:0} m, assaulting through", LogKind.Key);
            g.LastBrokeContact = _b.Time;
            Assault(g, enemy, "ambushed close: assault through");
            return true;
        }
        var to = BreakContactSpot(g, enemy);
        _b.Note(g, $"{g.Name}: ambushed at {d:0} m, breaking contact", LogKind.Key);
        g.BreakContactTo = to;
        g.BreakContactFrom = enemy;
        g.BreakContactSince = _b.Time;
        return BreakContact(g, to);
    }

    /// <summary>Fire and movement out of the killing ground: one team fires on the ambushers, the other bounds.</summary>
    private bool BreakContact(Group g, Vector2 spot)
    {
        var enemy = NearestContact(g.Centroid) ?? g.BreakContactFrom;
        bool there = Vector2.Distance(g.Centroid, spot) < R.TeamRadius + 6f;
        if (there || _b.Time - g.BreakContactSince > Dr.BreakContactTime)
        {
            g.BreakContactTo = null;
            g.LastBrokeContact = _b.Time;
            if (!there)
            {
                _b.Note(g, $"{g.Name}: couldn't get clear, carrying on");
                g.Route = null; // plan again, round the ambushers this time
                return false;
            }
            // Clear of the killing ground: hold here and let the company know, rather than march back past the
            // ambushers. Going round them, or clearing them out, is the commander's call (the contact report goes up
            // as usual).
            _b.Note(g, $"{g.Name}: out of the killing ground, holding and reporting the ambush", LogKind.Key);
            g.Order = GroupOrder.Hold;
            g.HoldOrdered = false;
            g.HoldPosition = g.Centroid;
            g.Post = g.HoldPosition;
            g.PostOrdered = false;
            g.ObjectiveRadius = R.TeamRadius * 2f;
            g.AttackFailed = !g.MoveOnly; // its advance was stopped
            Defend(g, g.HoldPosition, g.ObjectiveRadius);
            return true;
        }
        SetTactic(g, Tactic.FallBack);
        AlternateBounds(g, spot, R.RushStep, run: true, label: "Breaking contact", fireAt: enemy);
        return true;
    }

    /// <summary>Where to get out of the ambushers' sight: within reach, further from them than now, out of their
    /// view if possible, in cover if possible, and towards our own rear rather than across their front.</summary>
    private Vector2 BreakContactSpot(Group g, Vector2 enemy)
    {
        var centre = g.Centroid;
        float now = Vector2.Distance(centre, enemy);
        var away = Geo.SafeNormalize(centre - enemy, g.Rear);
        Vector2 best = _b.Map.Nav.NearestWalkable(_b.Map.Clamp(centre + away * Dr.BreakContactDistance, 5f));
        float bestScore = float.MinValue;
        for (int a = 0; a < 16; a++)
        {
            var dir = Geo.Rotate(Vector2.UnitX, a * MathF.PI / 8f);
            foreach (float r in new[] { Dr.BreakContactDistance * 0.5f, Dr.BreakContactDistance })
            {
                var p = _b.Map.Nav.NearestWalkable(_b.Map.Clamp(centre + dir * r, 5f));
                float further = Vector2.Distance(p, enemy) - now;
                if (further < 15f) continue;
                int idx = _b.Grid.IndexOf(p);
                float cover = idx >= 0 ? _b.Grid.Cover[idx] : 0f;
                float score = (_b.Map.SightBlocked(enemy, p) ? 2f : 0f) + cover + further / 100f
                              + 0.3f * Vector2.Dot(dir, g.Rear) - r / 200f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
        }
        return best;
    }
}
