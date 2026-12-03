using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// The company commander on the defence. A defence is more than squads sitting where they were put: he keeps a squad
/// back ("two up, one back"), sends it forward to back up a post that is being pressed, and when a post is lost he
/// throws it in to retake the post before the enemy can settle there, if it has the men for it. If he has no reserve
/// left and his posts are going, he tells battalion. Everything he decides on comes from what his squads have
/// reported and what he knows of the enemy, never from what is really happening.
/// See docs/systems/company-defence.md.
/// </summary>
public sealed partial class CompanyCommander
{
    private DefenceRules D => _b.Rules.Defence;

    /// <summary>A defence plan has started: its posts, and the squad it keeps back.</summary>
    private void StartDefence(Company c, CompanyPlan plan, PlanPhase ph)
    {
        var d = new CompanyDefence();
        foreach (var t in ph.Tasks) d.Posts[t.Squad] = t.Order.Objective;
        if (plan.Reserve != null) { d.Reserve = plan.Reserve; d.ReservePost = plan.ReservePost; }
        c.Defence = d;
    }

    /// <summary>A defence plan for squads already in place: each holds its post, and a squad placed well behind the
    /// others is the reserve.</summary>
    private CompanyPlan DefendInPlace(Company c, Order o, List<Group> squads)
    {
        var posts = new Dictionary<Group, Vector2>();
        foreach (var g in squads) posts[g] = g.Post ?? g.HoldPosition;
        var reserve = RearSquad(c, posts);
        string back = reserve != null ? $", {reserve.Name} in reserve behind them" : "";
        var plan = new CompanyPlan
        {
            Kind = PlanKind.Defend, Reserve = reserve, ReservePost = reserve != null ? posts[reserve] : Vector2.Zero,
            Summary = $"Defend: {squads.Count - (reserve != null ? 1 : 0)} squads hold where they are{back}.",
        };
        var ph = new PlanPhase { Kind = PhaseKind.Hold, Name = "Defend" };
        foreach (var g in squads) Task(ph, g, Make(OrderKind.Hold, posts[g], g.ObjectiveRadius));
        plan.Phases.Add(ph);
        return plan;
    }

    /// <summary>The rearmost rifle squad, if it is well behind the rest (and he has enough squads to spare one).</summary>
    private Group? RearSquad(Company c, Dictionary<Group, Vector2> posts)
    {
        var facing = Geo.SafeNormalize(c.HqGroup.Facing, new Vector2(1, 0));
        var foot = posts.Keys.Where(IsRifleSquad).ToList();
        if (foot.Count < D.ReserveMinSquads) return null;
        var back = foot.OrderBy(g => Vector2.Dot(posts[g], facing)).First();
        float others = posts.Keys.Where(g => g != back).Average(g => Vector2.Dot(posts[g], facing));
        return others - Vector2.Dot(posts[back], facing) >= D.ReserveDepth ? back : null;
    }

    /// <summary>Holding with no defence plan (the scenario placed the squads, or the plan is done): the squads'
    /// posts are where they were told to be, and a squad placed well behind the others is his reserve.</summary>
    private void TakeUpDefence(Company c)
    {
        var live = c.Squads.Where(g => g.CountEffective > 0 && !g.IsVehicles).ToList();
        if (live.Count == 0 || live.Any(g => g.Order != GroupOrder.Hold)) return;
        var d = new CompanyDefence();
        foreach (var g in live) d.Posts[g] = g.Post ?? g.HoldPosition;
        if (RearSquad(c, d.Posts) is { } back) { d.Reserve = back; d.ReservePost = d.Posts[back]; }
        c.Defence = d;
    }

    /// <summary>A squad that can fight on its own as a reserve: men on foot with five riflemen or more (not a gun
    /// team or an attached machine-gun section).</summary>
    private static bool IsRifleSquad(Group g) => g.HasCohesion && g.Members.Count(m => !m.Weapon.IsMachineGun) >= 5;

    /// <summary>Holding ground: each look, he checks his posts.</summary>
    private void RunDefence(Company c)
    {
        if (c.Defence == null)
        {
            if (c.State is not (CompanyState.Holding or CompanyState.AwaitingOrders)) return;
            if (c.Plan?.Kind is PlanKind.Halt or PlanKind.FallBack) return;
            TakeUpDefence(c);
            if (c.Defence == null) return;
        }
        var d = c.Defence;
        if (d.Reserve is { CountEffective: 0 }) { d.Reserve = null; d.Reinforcing = null; d.Counterattacking = null; }

        if (d.Reserve != null && d.Counterattacking != null) { WatchCounterattack(c, d); return; }

        // Most of the line has gone (its squads broken or spent): sending the reserve forward now would only feed it
        // in to be cut off. It stays where it is, or comes back there, and that becomes the line.
        if (d.Reserve != null && !d.LineGone)
        {
            int forward = d.Posts.Keys.Count(g => g != d.Reserve);
            int gone = d.Posts.Keys.Count(g => g != d.Reserve && (g.CountEffective == 0 && c.Reports.ContainsKey(g) || PostGone(c, g)));
            if (forward > 0 && gone * 2 > forward)
            {
                d.LineGone = true;
                if (d.Reinforcing != null) _b.SendCompanyOrder(c, d.Reserve, Make(OrderKind.Hold, d.ReservePost, 12f));
                d.Reinforcing = null;
                _b.Note(c.HqGroup, $"{c.CommanderName}: the line has gone, {d.Reserve.Name} holds where it is", LogKind.Key);
                _b.SendUp(c, $"forward posts lost, holding on {d.Reserve.Name}'s position: {c.Effective}/{c.StartStrength} fit", MessageKind.Failed, null, withContacts: true);
            }
        }
        if (d.LineGone) { AskForHelp(c, d); return; }

        // Posts lost: retake the first one he can, or tell battalion.
        foreach (var (g, post) in d.Posts)
        {
            if (g == d.Reserve || !PostLost(c, g, post)) continue;
            int enemy = EnemyNear(c, post, D.EnemyOnPostRange);
            if (d.Reserve != null && CanCounterattack(c, d.Reserve, enemy))
            {
                d.Counterattacking = g;
                d.Reinforcing = null;
                d.CommittedAt = Time;
                _b.SendCompanyOrder(c, d.Reserve, Make(OrderKind.Attack, post, 15f));
                _b.Note(c.HqGroup, $"{c.CommanderName}: {g.Name}'s post is lost, {d.Reserve.Name} to counterattack it ({enemy} enemy known there)", LogKind.Key);
                _b.SendUp(c, $"{g.Name}'s post lost, counterattacking with {d.Reserve.Name}", MessageKind.Note, null, withContacts: true);
                return;
            }
            if (d.ReportedLost.Add(g))
            {
                string why = d.Reserve == null ? "no reserve left" : $"{enemy} enemy on it, too many for {d.Reserve.Name}";
                _b.Note(c.HqGroup, $"{c.CommanderName}: {g.Name}'s post is lost ({why})", LogKind.Key);
                _b.SendUp(c, $"{g.Name}'s post lost, {why}", MessageKind.Failed, null, withContacts: true);
            }
        }

        // A post pressed hard: the reserve goes up behind it.
        Group? pressed = null;
        int pressedEnemy = 0;
        foreach (var (g, post) in d.Posts)
        {
            if (g == d.Reserve || g.CountEffective == 0) continue;
            int n = Pressure(c, g, post);
            if (n > pressedEnemy) { pressedEnemy = n; pressed = g; }
        }
        if (d.Reserve != null)
        {
            if (d.Reinforcing == null && pressed != null)
            {
                d.Reinforcing = pressed;
                d.LastPressure = Time;
                var post = d.Posts[pressed];
                var toward = Geo.SafeNormalize(EnemyCentre(c, post, D.PressedRange) - post, c.HqGroup.Facing);
                var at = ReserveSpot(post - toward * D.ReinforceBehind, toward);
                _b.SendCompanyOrder(c, d.Reserve, Make(OrderKind.Hold, at, 12f));
                _b.Note(c.HqGroup, $"{c.CommanderName}: {pressed.Name} is hard pressed ({pressedEnemy} enemy close), {d.Reserve.Name} moves up behind it", LogKind.Key);
            }
            else if (d.Reinforcing != null)
            {
                var post = d.Posts.TryGetValue(d.Reinforcing, out var p) ? p : d.ReservePost;
                if (EnemyNear(c, post, D.PressedRange) > 0) d.LastPressure = Time;
                else if (Time - d.LastPressure > D.StandDownTime)
                {
                    _b.Note(c.HqGroup, $"{c.CommanderName}: quiet at {d.Reinforcing.Name}'s post, {d.Reserve.Name} back into reserve");
                    d.Reinforcing = null;
                    _b.SendCompanyOrder(c, d.Reserve, Make(OrderKind.Hold, d.ReservePost, 12f));
                }
            }
        }
        else if (pressed != null) AskForHelp(c, d);
    }

    /// <summary>No reserve to send and his posts are going: battalion has to know (not too often).</summary>
    private void AskForHelp(Company c, CompanyDefence d)
    {
        if (Time - d.LastHelp <= D.HelpInterval) return;
        bool going = d.Posts.Any(kv => PostLost(c, kv.Key, kv.Value))
                     || d.Posts.Count(kv => kv.Key.CountEffective > 0 && Pressure(c, kv.Key, kv.Value) > 0) * 2 >= d.Posts.Count;
        if (!going) return;
        d.LastHelp = Time;
        _b.SendUp(c, $"hard pressed, no reserve left: {c.Effective}/{c.StartStrength} fit", MessageKind.HardPressed, null, withContacts: true);
        _b.Note(c.HqGroup, $"{c.CommanderName}: hard pressed and no reserve left, telling battalion", LogKind.Key);
    }

    /// <summary>The reserve is counterattacking: has it got there, or has it failed?</summary>
    private void WatchCounterattack(Company c, CompanyDefence d)
    {
        var r = d.Reserve!;
        var lost = d.Counterattacking!;
        var post = d.Posts[lost];
        c.Reports.TryGetValue(r, out var rep);
        if (rep != null && rep.TakenAt >= d.CommittedAt)
        {
            // Back in our hands: the reserve now holds the post, and he has no reserve until he makes one.
            _b.SendCompanyOrder(c, r, Make(OrderKind.Hold, post, 15f));
            _b.Note(c.HqGroup, $"{c.CommanderName}: {r.Name} has retaken {lost.Name}'s post and holds it", LogKind.Key);
            _b.SendUp(c, $"{lost.Name}'s post retaken by {r.Name}", MessageKind.Taken, null, withContacts: true);
            d.Posts[r] = post;
            d.Posts.Remove(lost);
            d.ReportedLost.Remove(lost);
            d.Reserve = null;
            d.Counterattacking = null;
            return;
        }
        bool failed = rep != null && (rep.FailedAt >= d.CommittedAt || rep.BrokenAt >= d.CommittedAt || rep.FellBackAt >= d.CommittedAt);
        if (failed || Time - d.CommittedAt > D.CounterattackTime)
        {
            _b.Note(c.HqGroup, $"{c.CommanderName}: the counterattack on {lost.Name}'s post has failed", LogKind.Key);
            _b.SendUp(c, $"counterattack on {lost.Name}'s post failed, no reserve left", MessageKind.Failed, null, withContacts: true);
            // What is left of the reserve holds where it is, as a post of its own.
            d.Posts[r] = r.Post ?? r.Centroid;
            d.ReportedLost.Add(lost);
            d.Reserve = null;
            d.Counterattacking = null;
        }
    }

    /// <summary>Enemy are on the post, and its squad has given it up.</summary>
    private bool PostLost(Company c, Group g, Vector2 post)
    {
        return EnemyNear(c, post, D.LostRange) > 0 && PostAbandoned(c, g);
    }

    /// <summary>Its squad has broken, said it fell back, or is nearly gone (as far as he has heard).</summary>
    private bool PostAbandoned(Company c, Group g)
    {
        if (!c.Reports.TryGetValue(g, out var r)) return false;
        bool broke = Time - r.BrokenAt < 180f;
        bool fellBack = Time - r.FellBackAt < 120f;
        bool spent = r.Strength > 0 && r.Strength <= g.StartStrength * D.LostStrength;
        return broke || fellBack || spent;
    }

    /// <summary>Its squad has broken or is nearly gone: it won't be coming back to the post.</summary>
    private bool PostGone(Company c, Group g)
    {
        if (!c.Reports.TryGetValue(g, out var r)) return false;
        return Time - r.BrokenAt < 180f || r.Strength > 0 && r.Strength <= g.StartStrength * D.LostStrength;
    }

    /// <summary>He counterattacks when the reserve (as last reported) has the men for it and isn't pinned or broken.</summary>
    private bool CanCounterattack(Company c, Group reserve, int enemy)
    {
        if (!c.Reports.TryGetValue(reserve, out var r) || r.Broken) return false;
        if (r.Pinned && Time - r.PinnedAt < 30f) return false;
        int fit = Math.Min(r.Strength > 0 ? r.Strength : reserve.StartStrength, reserve.StartStrength);
        float ratio = D.CounterattackRatio * MathF.Max(0.5f, 1f + 0.15f * (c.Traits.Caution - c.Traits.Aggression));
        return fit >= MathF.Max(1, enemy) * ratio;
    }

    /// <summary>How hard a post is pressed: the number of enemy known close to it, if that is enough to count (0 if not).</summary>
    private int Pressure(Company c, Group g, Vector2 post)
    {
        int n = EnemyNear(c, post, D.PressedRange);
        int fit = c.Reports.TryGetValue(g, out var r) && r.Strength > 0 ? r.Strength : g.StartStrength;
        return n > 0 && n >= MathF.Max(D.PressedMin, fit * D.PressedRatio) ? n : 0;
    }

    private int EnemyNear(Company c, Vector2 at, float range)
    {
        int n = 0;
        foreach (var k in c.Knowledge.Contacts)
            if (Time - k.LastSeen <= D.ContactAge && Vector2.DistanceSquared(k.LastPosition, at) <= range * range) n++;
        return n;
    }

    private Vector2 EnemyCentre(Company c, Vector2 at, float range)
    {
        Vector2 sum = Vector2.Zero;
        int n = 0;
        foreach (var k in c.Knowledge.Contacts)
            if (Time - k.LastSeen <= D.ContactAge && Vector2.DistanceSquared(k.LastPosition, at) <= range * range) { sum += k.LastPosition; n++; }
        return n > 0 ? sum / n : at + c.HqGroup.Facing;
    }

    /// <summary>Where a reserve waits: near the spot, in the best cover and out of view of the way the enemy comes.</summary>
    private Vector2 ReserveSpot(Vector2 near, Vector2 facing)
    {
        var perp = new Vector2(-facing.Y, facing.X);
        Vector2 best = Spot(near);
        float bestScore = float.MinValue;
        for (int a = -1; a <= 1; a++)
        for (int b = -1; b <= 1; b++)
        {
            var p = Spot(near + perp * (a * 12f) + facing * (b * 12f));
            int idx = _b.Grid.IndexOf(p);
            if (idx < 0) continue;
            int seen = 0;
            foreach (float ang in new[] { -0.5f, 0f, 0.5f })
                if (!_b.Map.SightBlocked(p, p + Geo.Rotate(facing, ang) * 150f)) seen++;
            float score = _b.Grid.Cover[idx] - seen * 0.3f - (MathF.Abs(a) + MathF.Abs(b)) * 0.05f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }
}
