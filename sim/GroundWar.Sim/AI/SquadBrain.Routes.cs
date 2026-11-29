using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// The squad leader's route (Core AI spec, Route planning, level 2): for a long move he plans a way on the map bake's
/// 64 m sectors that avoids ground his known enemies can see, then leads the squad from waypoint to waypoint. Each
/// leg is short enough for the men to find their own way on the 1 m grid. See docs/systems/squad-routes.md.
/// </summary>
public sealed partial class SquadBrain
{
    private Data.RouteRules Rr => _b.Rules.Routes;

    /// <summary>Where to head now on the way to <paramref name="goal"/>: the next waypoint of the planned route, or
    /// the goal itself for a short move or while the route is still being worked out.</summary>
    private Vector2 Steer(Group g, Vector2 goal)
    {
        var centre = g.Centroid;
        float dist = Vector2.Distance(centre, goal);
        if (dist < Rr.PlanBeyond) { g.Route = null; return goal; }

        bool knowsEnemy = _contacts.Count > 0;
        // A goal that has only shifted a little (an estimate of where the enemy is) keeps the old route.
        bool newGoal = Vector2.Distance(g.RouteGoal, goal) > MathF.Max(10f, 0.15f * dist);
        bool stale = knowsEnemy && (!g.RouteKnewEnemy || _b.Time - g.RoutePlannedAt > Rr.ReplanInterval);
        if ((g.Route == null || newGoal || stale) && !(g.RoutePending && !newGoal))
            AskForRoute(g, goal, knowsEnemy);

        var route = g.Route;
        if (route == null || newGoal) return goal; // nothing planned for this goal yet: head straight for it
        // Past a waypoint once the squad is close to it, or nearer the one after it.
        while (g.RouteIndex < route.Count - 1)
        {
            var wp = route[g.RouteIndex];
            float d = Vector2.Distance(centre, wp);
            if (d > Rr.WaypointReach && d > Vector2.Distance(centre, route[g.RouteIndex + 1]) - 1f &&
                Vector2.Distance(wp, route[g.RouteIndex + 1]) > d) break;
            g.RouteIndex++;
        }
        return route[g.RouteIndex];
    }

    private void AskForRoute(Group g, Vector2 goal, bool knowsEnemy)
    {
        int ticket = ++g.RouteRequest;
        g.RoutePending = true;
        if (Vector2.Distance(g.RouteGoal, goal) > MathF.Max(10f, 0.15f * Vector2.Distance(g.Centroid, goal))) g.Route = null;
        g.RouteGoal = goal;
        g.RoutePlannedAt = _b.Time;
        g.RouteKnewEnemy = knowsEnemy;
        var from = g.Centroid;
        _b.Routes.Request(from, goal, route =>
        {
            if (ticket != g.RouteRequest) return; // asked again since: this one is out of date
            g.RoutePending = false;
            if (route == null || route.Waypoints.Count == 0) { g.Route = null; return; }
            g.Route = route.Waypoints;
            g.RouteIndex = 0;
            if (route.Waypoints.Count > 1)
                _b.Note(g, $"{g.Name}: route planned, {route.Waypoints.Count - 1} waypoint{(route.Waypoints.Count == 2 ? "" : "s")}{(knowsEnemy ? ", keeping out of the enemy's sight" : "")}");
        }, knowsEnemy ? _b.WatchedGroundFor(g) : null);
    }
}
