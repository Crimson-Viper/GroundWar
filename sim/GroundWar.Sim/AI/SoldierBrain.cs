using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Soldier AI by utility scoring: each option (run to that wall, shoot that man, hug the dirt, push forward)
/// gets a score from a few simple formulas, and the best score wins. A small bonus for the current action
/// stops men flickering between choices.
/// </summary>
public sealed class SoldierBrain
{
    private readonly Battle _b;
    private readonly List<Vector2> _threats = new();
    private readonly List<(float d, Vector2 pos)> _nearest = new();
    private const int MaxThreats = 4;

    public SoldierBrain(Battle battle) { _b = battle; }

    private Data.AiRules Ai => _b.Rules.Ai;
    private Data.MoraleRules Mr => _b.Rules.Morale;
    private Data.RiskRules Rr => _b.Rules.Risk;

    private enum Option { Idle, TakeCover, CrawlToCover, Engage, AreaFire, FollowOrders, HugCover, Dig }

    public void Think(Soldier s)
    {
        bool realThreats = GatherThreats(s);
        float curProt = Protection(s.Position);
        s.LastProtection = realThreats ? curProt : 0f;
        s.ThreatDistance = float.MaxValue;
        if (realThreats)
            foreach (var t in _threats) s.ThreatDistance = MathF.Min(s.ThreatDistance, Vector2.Distance(t, s.Position));
        s.LeaderNear = LeaderNearby(s);
        var ground = _b.Map.Terrain.KindAt(s.Position);
        s.Concealed = ground == GroundKind.Woods || ground == GroundKind.Crops;

        if (s.MoraleState == MoraleState.Broken) { Flee(s); return; }

        long pt = Core.Profile.Start();
        s.Target = PickTarget(s);
        Core.Profile.Lap("think.target", pt);
        bool underFire = s.UnderFire(_b.Time, Ai.UnderFireWindow);

        // Already running somewhere? Keep going unless something makes that a bad idea.
        if (s.IsMoving)
        {
            if (s.Action == SoldierAction.TakeCover) return; // a man dashing for cover doesn't stop to think
            if (s.Action == SoldierAction.Advance && CanFollowMove(s) && s.Destination is Vector2 d &&
                Vector2.Distance(d, s.TaskPosition) <= s.TaskRadius + 2f)
                return;
            if (s.Action == SoldierAction.Flee) { _b.StopMoving(s); }
        }

        // Danger past his tolerance: staying alive beats his orders (docs/systems/risk-tolerance.md).
        if (InSurvivalMode(s)) { Survive(s, curProt, realThreats); return; }

        bool holding = IsHolding(s);
        bool farFromTask = Vector2.Distance(s.Position, s.TaskPosition) > s.TaskRadius + 1.5f;
        Option best = Option.Idle;
        float bestScore = 10f;
        CoverPoint? bestCover = null;
        Vector2 taskDest = default;
        CoverPoint? taskCover = null;

        void Consider(Option o, float score, SoldierAction asAction)
        {
            if (s.Action == asAction) score += Ai.StickinessBonus;
            if (score > bestScore) { bestScore = score; best = o; }
        }

        // 1. Pinned flat by fire.
        if (s.Suppression >= Mr.SuppressionNoFire)
        {
            Consider(Option.HugCover, 95f, SoldierAction.HugCover);
            if (curProt < 0.3f)
            {
                var c = FindCover(s, s.Position, Ai.SuppressedCoverSearchRadius);
                if (c != null && Protection(c.Position) - curProt > 0.3f)
                {
                    bestCover = c;
                    Consider(Option.CrawlToCover, 97f, SoldierAction.TakeCover);
                }
            }
        }

        long ct = Core.Profile.Start();
        // 2. Get into better cover: around where the squad wants him, or right here if he's under fire on the move.
        // Lying in wait (an ambush, or holding fire): he keeps still. Moving gives the position away.
        bool keepStill = s.Group.HoldingFire && !underFire;
        if ((realThreats || holding) && best != Option.CrawlToCover && !(s.TaskAssault && !holding) && !keepStill)
        {
            bool local = !holding || underFire && farFromTask;
            var center = local ? s.Position : s.TaskPosition;
            float radius = local
                ? (s.Suppression >= Mr.SuppressionShaken ? Ai.SuppressedCoverSearchRadius * 1.5f : Ai.CoverSearchRadius * 0.6f)
                : s.TaskRadius + 1f; // stay inside the area he'd be sent back to (see farFromTask), or he flips between the two
            var c = FindCover(s, center, radius);
            if (c != null)
            {
                float gain = Protection(c.Position) - curProt;
                bool notInPosition = holding && !s.InCover;
                bool worthIt = gain > 0.25f || (notInPosition && gain > 0.05f);
                // Moving under orders and not being shot at: keep going rather than diving for every wall.
                if (!holding && !underFire) worthIt = false;
                if (worthIt && s.Suppression < Mr.SuppressionNoFire)
                {
                    bestCover = c;
                    Consider(Option.TakeCover, 60f + 40f * gain + (underFire ? 15f : 0f), SoldierAction.TakeCover);
                }
            }
        }
        Core.Profile.Lap("think.cover", ct);

        bool hasAmmo = s.Magazine > 0 || s.SpareMagazines > 0;
        // Holding fire (an ambush, or the squad's rules of engagement): nobody shoots. See Battle.Hearing.cs.
        bool mayFire = hasAmmo && !s.Group.HoldingFire;
        // 3. Shoot back.
        if (s.Target != null && mayFire && s.Suppression < Mr.SuppressionNoFire)
            Consider(Option.Engage, 55f + 15f * curProt + (s.Weapon.IsMachineGun ? 5f : 0f), SoldierAction.Engage);
        // 3b. Nobody in sight, but the squad wants fire on a spot where the enemy was seen.
        // (Not when he is down to his last rounds: he saves them for men he can see.)
        else if (s.FireAt is Vector2 area && mayFire && !_b.LowOnAmmo(s) && s.Suppression < Mr.SuppressionNoFire && AreaFireOk(s, area))
            Consider(Option.AreaFire, 50f + 10f * curProt + (s.Weapon.IsMachineGun ? 8f : 0f), SoldierAction.Engage);

        // 4. Go where the squad leader wants him.
        if (farFromTask && CanFollowMove(s) && PickTaskSpot(s, out taskDest, out taskCover))
        {
            float score = s.TaskAssault ? 88f
                : s.Task == TaskMode.Move ? (realThreats ? 72f : 66f)
                : (underFire ? 50f : 64f); // drifted away from a hold position
            Consider(Option.FollowOrders, score, SoldierAction.Advance);
        }

        // 5. Holding, in position, nobody to shoot and nobody shooting at him: dig in. Told to hold by a field commander,
        // he starts at once; holding where the squad ended up by itself (or sat in a support position), he digs in on
        // his own after a quiet while (Core AI Spec open question 7, docs/systems/digging-in.md).
        bool unorderedDig = false;
        if (s.Task == TaskMode.Hold && !farFromTask && best is Option.Idle && s.Suppression < Mr.SuppressionShaken &&
            s.MoraleState is MoraleState.Steady or MoraleState.Shaken && !s.Group.HoldingFire && // lying in wait: no digging, no noise
            DigWait(s, out unorderedDig) is float wait && _b.Time - s.LastShotAtTime > wait && _b.Time - s.Group.OrderSince > (unorderedDig ? wait : 0f))
        {
            // No hole yet (or his has caved in): dig one. In a hole that isn't yet deep: keep working on it, the
            // longer the position is held the deeper it gets (docs/systems/positions.md).
            var hole = s.InCover && s.Cover!.Kind == CoverKind.Foxhole ? s.Cover.Hole : null;
            bool inHole = s.InCover && s.Cover!.Kind == CoverKind.Foxhole && hole is not { CavedIn: true };
            if (!inHole) Consider(Option.Dig, 40f, SoldierAction.Dig);
            // In a hole already, he works in shifts: worn out by the spade, he rests until he has his breath back
            // (docs/systems/tiredness.md, "Working in shifts"). A man with no hole digs one whatever.
            else if (s.RestingFromWork) { }
            else if (_b.Rules.Positions.Enabled && hole != null && hole.Depth < 1f && (s.Group == null || _b.HasStores(s.Group))) Consider(Option.Dig, 36f, SoldierAction.Dig);
            // Dug in deep: help with the squad's wire and trenches (docs/systems/trenches-and-wire.md).
            else if (_b.Rules.Positions.Enabled && hole != null && hole.Depth >= 1f && _b.HasWorks(s.Group)) Consider(Option.Dig, 34f, SoldierAction.Dig);
        }

        _digOnOwn = unorderedDig;
        long et = Core.Profile.Start();
        Execute(s, best, bestCover, taskDest, taskCover, curProt, realThreats);
        Core.Profile.Lap("think.execute", et);
    }

    /// <summary>How long a quiet spell he needs before he digs, or null if his squad isn't holding: a commander's hold
    /// (ai.digQuietTime), or a hold the squad fell into by itself or a quiet support position (ai.unorderedDigTime, and
    /// that long since the squad's order last changed). See docs/systems/digging-in.md.</summary>
    private bool _digOnOwn;

    private float? DigWait(Soldier s, out bool unordered)
    {
        var g = s.Group;
        unordered = false;
        if (g.IsVehicles) return null;
        bool holding = g.Order == GroupOrder.Hold && g.Tactic == Tactic.Defend;
        bool supporting = g.Order == GroupOrder.Suppress && g.Tactic == Tactic.Suppress;
        if (!holding && !supporting) return null;
        if (holding && g.HoldOrdered) return Ai.DigQuietTime;
        if (Ai.UnorderedDigTime < 0f) return null; // digging in without orders turned off
        unordered = true;
        return MathF.Max(Ai.DigQuietTime, Ai.UnorderedDigTime);
    }

    private bool CanFollowMove(Soldier s)
    {
        if (s.TaskAssault)
            return s.MoraleState != MoraleState.Broken && s.Suppression < Mr.SuppressionNoFire && !InSurvivalMode(s);
        return s.MoraleState == MoraleState.Steady || s.MoraleState == MoraleState.Shaken;
    }

    /// <summary>Pinned (danger past tolerance), unless he is in an assault and not yet far past it: a man rushing
    /// the enemy position is committed and keeps going a little longer.</summary>
    private bool InSurvivalMode(Soldier s) =>
        s.MoraleState == MoraleState.Pinned && !(s.TaskAssault && s.Danger < s.Tolerance * Rr.AssaultRatio);

    /// <summary>A leader nearby (Core AI Spec, open question 5: sergeants, officers and veterans): his own sergeant or
    /// any officer of his side (a company HQ's leader) within risk.leaderRadius, or a veteran of his side within
    /// risk.veteranRadius. See docs/systems/leaders-and-veterans.md.</summary>
    internal bool LeaderNearby(Soldier s)
    {
        float r2 = Rr.LeaderRadius * Rr.LeaderRadius;
        var l = s.Group.Leader;
        if (l != null && l != s && l.IsEffective && Vector2.DistanceSquared(l.Position, s.Position) < r2) return true;
        var officer = s.Group.Company?.HqGroup.Leader;
        if (officer != null && officer != s && officer.IsEffective && Vector2.DistanceSquared(officer.Position, s.Position) < r2) return true;
        float vr2 = Rr.VeteranRadius * Rr.VeteranRadius;
        foreach (var f in _b.Hash.Near(s.Side, s.Position, Rr.LeaderRadius))
        {
            if (f == s || !f.IsEffective || f.InTank) continue;
            if (f.IsVeteran && Vector2.DistanceSquared(f.Position, s.Position) < vr2) return true;
            if (f.IsLeader && f.Group.Company is { } co && co.HqGroup == f.Group) return true; // another company's officer
        }
        return false;
    }

    /// <summary>Self-preservation has taken over. What he does depends on where he is: in good cover facing the
    /// fire he goes to ground there (and shoots back if it isn't too hot); better cover a few metres off, he crawls
    /// to it; otherwise he runs back to cover behind him, giving up ground; with nowhere to go he freezes flat.</summary>
    private void Survive(Soldier s, float curProt, bool realThreats)
    {
        if (s.IsMoving && s.Action == SoldierAction.TakeCover) return;
        bool headsDown = s.Danger > s.Tolerance * Rr.HeadsDownRatio || s.Suppression >= Mr.SuppressionNoFire;
        bool canShoot = !headsDown && s.Target != null && (s.Magazine > 0 || s.SpareMagazines > 0) && !s.Group.HoldingFire;

        // Cornered: the enemy close and watching him, and no way out. He gives himself up (docs/systems/surrender.md).
        if (TrySurrender(s, curProt)) return;

        if (curProt >= Rr.GoodCover)
        {
            if (canShoot) { Execute(s, Option.Engage, null, default, null, curProt, realThreats); s.Thought += " from cover, staying put"; return; }
            GoToGround(s, $"Going to ground in good cover (danger {s.Danger:0} > nerve {s.Tolerance:0})");
            return;
        }
        var near = FindCover(s, s.Position, Rr.CrawlRadius);
        if (near != null && Protection(near.Position) - curProt > 0.25f && Claim(s, near) && _b.SetMove(s, near.Position, MoveMode.Crawl))
        {
            SetAction(s, SoldierAction.TakeCover, $"Too hot: crawling to {Describe(near)} {Vector2.Distance(s.Position, near.Position):0} m away");
            return;
        }
        var back = FindFallBackCover(s, curProt, Rr.FallBackRadius);
        if (back != null && Claim(s, back) && _b.SetMove(s, back.Position, MoveMode.Run))
        {
            SetAction(s, SoldierAction.TakeCover, $"Too hot: falling back to {Describe(back)} {Vector2.Distance(s.Position, back.Position):0} m behind him");
            return;
        }
        // Far past his tolerance with no cover in reach: he gets up and runs for the rear. He isn't broken: once he is
        // somewhere safer his orders take over again (docs/systems/surrender.md, "Running to the rear").
        if (RunToRear(s, curProt)) return;
        if (canShoot) { Execute(s, Option.Engage, null, default, null, curProt, realThreats); s.Stance = Stance.Prone; s.Thought += ", flat in the open"; return; }
        GoToGround(s, "Frozen flat: no cover within reach");
    }

    private Data.SurrenderRules Sr => _b.Rules.Surrender;

    /// <summary>He gives himself up when an enemy within surrender.range can see him and he has no way out: out of
    /// ammunition, the men of his squad round him gone, or no cover he could reach (none here, none to crawl to, none
    /// to fall back to). Each think he is cornered there is a chance he gives up.</summary>
    private bool TrySurrender(Soldier s, float curProt)
    {
        if (!Sr.Enabled || s.InTank || s.IsTank) return false;
        var captor = _b.CaptorOf(s, Sr.Range);
        if (captor == null) return false;
        bool noAmmo = s.Magazine == 0 && s.SpareMagazines == 0;
        bool alone = _b.SquadGoneAround(s);
        bool noCover = curProt < Rr.GoodCover && !HasBetterCover(s, curProt);
        if (!(noAmmo || alone || noCover)) return false;
        if (!_b.Rng.Chance(Sr.ChancePerThink)) return false;
        _b.Surrender(s, captor, noAmmo ? "out of ammunition" : alone ? "his squad gone round him" : "nowhere to go");
        return true;
    }

    private bool HasBetterCover(Soldier s, float curProt)
    {
        var near = FindCover(s, s.Position, Rr.CrawlRadius);
        if (near != null && Protection(near.Position) - curProt > 0.25f) return true;
        return FindFallBackCover(s, curProt, Rr.FallBackRadius) != null;
    }

    private bool RunToRear(Soldier s, float curProt)
    {
        // Under heavy fire (morale.suppressionPinned) getting up to run gets a man shot: he stays down. He runs when the
        // danger is from other things: the enemy close, being alone, a tank, fire from the flank.
        if (!Sr.Enabled || s.Danger <= s.Tolerance * Sr.RunToRearRatio || _b.Time < s.FlatUntil || s.Suppression >= Mr.SuppressionPinned) return false;
        var back = FindFallBackCover(s, curProt, Sr.RunToRearRadius);
        if (back != null && Claim(s, back) && _b.SetMove(s, back.Position, MoveMode.Run))
        {
            SetAction(s, SoldierAction.TakeCover, $"Too hot, no cover near: running to the rear, to {Describe(back)} {Vector2.Distance(s.Position, back.Position):0} m back");
            return true;
        }
        var spot = _b.Map.Nav.NearestWalkable(_b.Map.Clamp(s.Position + s.Group.Rear * Sr.RunToRearDistance, 2f));
        if (Vector2.Distance(spot, s.Position) < 10f) return false;
        _b.ReleaseCover(s);
        if (!_b.SetMove(s, spot, MoveMode.Run)) return false;
        SetAction(s, SoldierAction.TakeCover, $"Too hot, no cover near: running to the rear ({Vector2.Distance(s.Position, spot):0} m)");
        return true;
    }

    private void GoToGround(Soldier s, string why)
    {
        _b.StopMoving(s);
        s.AreaTarget = null;
        s.Stance = Stance.Prone;
        if (_threats.Count > 0) s.Facing = Geo.SafeNormalize(_threats[0] - s.Position, s.Facing);
        SetAction(s, SoldierAction.HugCover, why);
    }

    /// <summary>The best cover within reach that is no nearer the enemy than he is now and clearly better than
    /// where he stands. This is the "fall back to the cover behind me" of the spec.</summary>
    private CoverPoint? FindFallBackCover(Soldier s, float curProt, float r)
    {
        CoverPoint? best = null;
        float bestScore = float.MinValue;
        float nearestThreat = _threats.Min(t => Vector2.Distance(t, s.Position));
        foreach (var c in _b.Map.CoverNear(s.Position, r))
        {
            if (c.ClaimedBy != -1 && c.ClaimedBy != s.Id) continue;
            float threatDist = _threats.Min(t => Vector2.Distance(t, c.Position));
            if (threatDist < nearestThreat - 1f) continue; // not towards the enemy
            float gain = Protection(c.Position) - curProt;
            if (gain < 0.3f) continue;
            float score = gain - Vector2.Distance(s.Position, c.Position) / r * 0.4f + (c.CanFire ? 0.1f : 0f);
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    private bool AreaFireOk(Soldier s, Vector2 area)
    {
        float d = Vector2.Distance(s.Position, area);
        if (d > s.Weapon.Range || d < 5f) return false;
        if (_b.Map.SightBlocked(s.Position, area)) return false;
        return !_b.FriendNear(s, area, _b.Rules.Squad.FriendlyFireSafety);
    }

    public void OnArrived(Soldier s)
    {
        SetStationaryStance(s);
        s.NextThink = _b.Time; // decide what to do from here straight away
    }

    // ---------------------------------------------------------------- doing it

    private void Execute(Soldier s, Option option, CoverPoint? cover, Vector2 taskDest, CoverPoint? taskCover,
        float curProt, bool realThreats)
    {
        switch (option)
        {
            case Option.TakeCover:
            case Option.CrawlToCover:
            {
                var mode = option == Option.CrawlToCover ? MoveMode.Crawl : MoveMode.Run;
                if (cover != null && Claim(s, cover) && _b.SetMove(s, cover.Position, mode))
                {
                    SetAction(s, SoldierAction.TakeCover,
                        $"{(mode == MoveMode.Crawl ? "Crawling" : "Running")} for cover: {Describe(cover)} {Vector2.Distance(s.Position, cover.Position):0} m away");
                    return;
                }
                break;
            }
            case Option.FollowOrders:
            {
                if (taskCover != null && !Claim(s, taskCover)) break;
                if (taskCover == null) _b.ReleaseCover(s);
                var mode = s.TaskRun || realThreats ? MoveMode.Run : MoveMode.Walk;
                if (s.Group.HoldingFire && s.Group.Order == GroupOrder.Hold) mode = MoveMode.Crawl; // lying in wait: shifting place without showing himself
                if (_b.SetMove(s, taskDest, mode))
                {
                    string where = taskCover != null ? Describe(taskCover) : "open ground";
                    SetAction(s, SoldierAction.Advance, s.TaskAssault
                        ? $"Assaulting! Rushing the enemy position, {Vector2.Distance(s.Position, taskDest):0} m"
                        : $"Moving with the {s.Team?.Name ?? "squad"} to {where}, {Vector2.Distance(s.Position, taskDest):0} m");
                    return;
                }
                break;
            }
            case Option.AreaFire:
            {
                _b.StopMoving(s);
                s.Target = null;
                s.AreaTarget = s.FireAt;
                s.Facing = Geo.SafeNormalize(s.AreaTarget!.Value - s.Position, s.Facing);
                SetStationaryStance(s);
                SetAction(s, SoldierAction.Engage,
                    $"Firing at where the enemy was seen, {Vector2.Distance(s.Position, s.AreaTarget.Value):0} m (covering fire)");
                return;
            }
            case Option.Engage:
            {
                _b.StopMoving(s);
                s.AreaTarget = null;
                var t = s.Target!;
                s.Facing = Geo.SafeNormalize(t.Position - s.Position, s.Facing);
                SetStationaryStance(s);
                SetAction(s, SoldierAction.Engage,
                    $"Firing at {t.Label} ({t.Role.ToLowerInvariant()}), {Vector2.Distance(s.Position, t.Position):0} m");
                return;
            }
            case Option.Dig:
            {
                _b.StopMoving(s);
                s.AreaTarget = null;
                if (Vector2.DistanceSquared(s.DigSpot, s.Position) > 1f) { s.DigSpot = s.Position; s.DigProgress = 0f; }
                if (_threats.Count > 0) s.Facing = Geo.SafeNormalize(_threats[0] - s.Position, s.Facing);
                s.Stance = Stance.Crouched;
                var hole = s.InCover && s.Cover!.Kind == CoverKind.Foxhole ? s.Cover.Hole : null;
                if (hole is { CavedIn: false } && hole.Depth >= 1f)
                {
                    SetAction(s, SoldierAction.Dig, "Working on the squad's works");
                    s.Thought = _b.WorksThought(s.Group);
                }
                else if (hole is { CavedIn: false })
                {
                    SetAction(s, SoldierAction.Dig, "Deepening his foxhole");
                    s.Thought = $"Deepening his foxhole ({100f * hole.Depth:0}% deep)";
                }
                else
                {
                    SetAction(s, SoldierAction.Dig, _digOnOwn ? "Digging in on his own (no orders)" : "Digging a foxhole");
                    s.Thought = $"Digging a foxhole ({100f * s.DigProgress / Ai.DigTime:0}%){(_digOnOwn ? ", on his own: no orders" : "")}";
                }
                return;
            }
            case Option.HugCover:
                _b.StopMoving(s);
                s.Stance = Stance.Prone;
                SetAction(s, SoldierAction.HugCover, $"Pinned down, hugging the dirt (suppression {s.Suppression:0})");
                return;
        }

        // Idle: stay put, face the threat.
        _b.StopMoving(s);
        s.AreaTarget = null;
        if (_threats.Count > 0) s.Facing = Geo.SafeNormalize(_threats[0] - s.Position, s.Facing);
        SetStationaryStance(s);
        string why = s.Magazine == 0 && s.SpareMagazines == 0 ? "Out of ammunition"
            : s.Target == null && LetGoForAmmo is float far && !s.Group.HoldingFire ? $"Saving ammo: letting a shot at {far:0} m go ({100f * Battle.AmmoShare(s):0}% left)"
            : s.Group.HoldingFire && (realThreats || s.VisibleEnemies.Count > 0) ? s.Group.HoldFireReason
            : !realThreats ? (IsHolding(s) ? "In position, watching" : "Waiting")
            : s.VisibleEnemies.Count == 0 ? "Can't see the enemy from here"
            : curProt > 0.5f ? "Keeping his head down" : "Holding";
        SetAction(s, SoldierAction.Idle, why);
    }

    /// <summary>A broken man runs for his squad's rally point and lies low there until he (or the squad) rallies.
    /// With no rally point, or with the enemy on top of it, he runs off the field.</summary>
    private void Flee(Soldier s)
    {
        // A broken man the enemy catches up with gives himself up (docs/systems/surrender.md).
        if (Sr.Enabled && !s.InTank && _b.CaptorOf(s, Sr.BrokenRange) is { } captor && _b.Rng.Chance(Sr.ChancePerThink))
        {
            _b.Surrender(s, captor, "broken, and caught");
            return;
        }
        var co = _b.Rules.Cohesion;
        if (_b.RallyPointFor(s.Group) is Vector2 rally)
        {
            bool there = Vector2.DistanceSquared(s.Position, rally) <= co.RallyRadius * co.RallyRadius;
            if (there)
            {
                // Out of it: flat on the ground, getting his breath back.
                _b.StopMoving(s);
                s.Stance = Stance.Prone;
                s.Target = null;
                SetAction(s, SoldierAction.Idle, "Out of the fight, getting his nerve back");
                return;
            }
            if (s.Action == SoldierAction.Flee && s.IsMoving && s.Destination is Vector2 d &&
                Vector2.DistanceSquared(d, rally) <= co.RallyRadius * co.RallyRadius) return;
            _b.ReleaseCover(s);
            var spot = rally + new Vector2(_b.Rng.Range(-1f, 1f), _b.Rng.Range(-1f, 1f)) * co.RallyRadius * 0.6f;
            spot = _b.Map.Nav.NearestWalkable(_b.Map.Clamp(spot, 6f));
            if (_b.SetMove(s, spot, MoveMode.Run))
            {
                SetAction(s, SoldierAction.Flee, "Broken! Running back to rally");
                return;
            }
        }
        if (s.Action == SoldierAction.Flee && s.IsMoving && s.Destination is Vector2 e && _b.DistanceToEdge(e) < 3f) return;
        _b.ReleaseCover(s);
        // Near his side's rail hub he runs for it and leaves the battlefield there (rail-hubs-and-towns.md).
        if (_b.FleeToHub(s) is { } hub)
        {
            if (s.Action == SoldierAction.Flee && s.IsMoving && s.Destination is Vector2 h && Vector2.Distance(h, hub) < 30f) return;
            var spot = _b.Map.Nav.NearestWalkable(hub + Geo.Perp(s.Group.Rear) * _b.Rng.Range(-15f, 15f));
            if (_b.SetMove(s, spot, MoveMode.Run)) { SetAction(s, SoldierAction.Flee, "Broken! Running for the rail hub"); return; }
        }
        var dest = _b.RearEdgePoint(s);
        // Spread out a little rather than all running down the same line.
        dest += Geo.Perp(s.Group.Rear) * _b.Rng.Range(-20f, 20f);
        dest = _b.Map.Clamp(dest, 1f);
        if (!_b.SetMove(s, dest, MoveMode.Run)) _b.SetMove(s, _b.Map.Clamp(s.Position + s.Group.Rear * 30f, 1f), MoveMode.Run);
        SetAction(s, SoldierAction.Flee, "Broken! Running for the rear");
    }

    private void SetAction(Soldier s, SoldierAction action, string thought)
    {
        if (s.Action != action)
        {
            s.ActionStarted = _b.Time;
            _b.Note(s, $"{action}: {thought}", LogKind.Thought);
        }
        s.Action = action;
        s.Thought = thought;
    }

    private void SetStationaryStance(Soldier s)
    {
        if (s.IsMoving) return;
        // Lying in wait (holding fire for an ambush): keep low and still so the enemy walks in.
        if (s.Group.HoldingFire && !s.UnderFire(_b.Time, Ai.UnderFireWindow)) { s.Stance = Stance.Prone; return; }
        bool threat = s.Group.Knowledge.Contacts.Any() || s.UnderFire(_b.Time, Ai.UnderFireWindow);
        if (!threat) s.Stance = s.InCover ? Stance.Crouched : Stance.Standing;
        else if (s.Suppression >= Mr.SuppressionPinned) s.Stance = Stance.Prone;
        // In standing crops a man flat on his face sees nothing, so he fights from one knee.
        else if (!s.InCover && _b.Map.Terrain.HasCrops && _b.Map.Terrain.KindAt(s.Position) == GroundKind.Crops) s.Stance = Stance.Crouched;
        else s.Stance = s.InCover && s.Cover!.Kind is not CoverKind.Crater ? Stance.Crouched : Stance.Prone;
    }

    private bool Claim(Soldier s, CoverPoint c)
    {
        if (c.ClaimedBy != -1 && c.ClaimedBy != s.Id) return false;
        if (s.Cover != c) _b.ReleaseCover(s);
        c.ClaimedBy = s.Id;
        s.Cover = c;
        return true;
    }

    private static string Describe(CoverPoint c) => c.Kind switch
    {
        CoverKind.LowWall => "low wall",
        CoverKind.HighWall => c.CanFire ? "corner of a ruin" : "behind a ruin",
        CoverKind.Foxhole => "foxhole",
        CoverKind.Hedge => "hedgerow",
        CoverKind.Tree => "tree",
        _ => "crater",
    };

    // ---------------------------------------------------------------- reading the situation

    /// <summary>Fills _threats with the nearest known enemy positions. Returns false if nothing real is known
    /// (then the expected enemy direction stands in, so men still take sensible positions).</summary>
    private bool GatherThreats(Soldier s)
    {
        _threats.Clear();
        // The men he can see right now come first (nearest first), then other reported contacts nearby.
        for (int i = 0; i < s.VisibleEnemies.Count && _threats.Count < MaxThreats; i++)
            _threats.Add(s.VisibleEnemies[i].Position);
        if (_threats.Count < MaxThreats)
        {
            float range = _b.Rules.Perception.ViewRange * 1.2f;
            _nearest.Clear();
            foreach (var c in s.Group.Knowledge.Contacts)
            {
                float d = Vector2.DistanceSquared(c.LastPosition, s.Position);
                if (d > range * range) continue;
                // keep the few nearest without sorting everything
                if (_nearest.Count < MaxThreats) _nearest.Add((d, c.LastPosition));
                else
                {
                    int worst = 0;
                    for (int k = 1; k < _nearest.Count; k++) if (_nearest[k].d > _nearest[worst].d) worst = k;
                    if (d < _nearest[worst].d) _nearest[worst] = (d, c.LastPosition);
                }
            }
            _nearest.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var (_, pos) in _nearest)
            {
                if (_threats.Count >= MaxThreats) break;
                _threats.Add(pos);
            }
        }
        if (s.UnderFire(_b.Time, Ai.UnderFireWindow)) _threats.Add(s.LastShotFrom);
        if (_threats.Count > 0) return true;
        _threats.Add(s.Position + s.Group.Facing * 150f);
        return false;
    }

    private float Protection(Vector2 pos)
    {
        if (_threats.Count == 0) return 0f;
        float sum = 0f;
        foreach (var t in _threats) sum += _b.Map.FireProtectionAt(pos, t);
        return sum / _threats.Count;
    }

    private static bool IsHolding(Soldier s) =>
        s.Task == TaskMode.Hold || Vector2.DistanceSquared(s.Position, s.TaskPosition) <= (s.TaskRadius + 1.5f) * (s.TaskRadius + 1.5f);

    /// <summary>A supply truck has no gun: it scores like a tenth of a rifleman, so men shoot at one only when there is
    /// no enemy soldier worth a round in sight (docs/systems/trucks.md).</summary>
    private const float TruckThreat = 0.1f;

    /// <summary>Set by <see cref="PickTarget"/>: the nearest enemy he could have fired at but let go to save his
    /// rounds (m), or null.</summary>
    internal float? LetGoForAmmo { get; private set; }

    internal Soldier? PickTarget(Soldier s)
    {
        Soldier? best = null;
        float bestScore = 0f;
        bool bestPointBlank = false;
        float pointBlank = _b.Rules.Ai.PointBlankRange;
        bool lowAmmo = _b.LowOnAmmo(s);
        float saveRange = _b.SavingAmmoRange(s); // holding fire to save ammunition: long shots let go
        LetGoForAmmo = null;
        foreach (var e in s.VisibleEnemies)
        {
            if (!e.IsActive) continue;
            if (e.IsTank && !s.Weapon.CanHurtArmour) continue; // no point shooting a rifle at a tank
            if (!e.IsTank && s.Weapon.AntiTankOnly) continue;  // a bazooka is saved for tanks
            float d = Vector2.Distance(s.Position, e.Position);
            if (d > s.Weapon.Range) continue;
            // The man firing at him he always answers; anyone else must be close enough for the rounds he has left.
            bool firingAtMe = e.Target == s && _b.Time - e.LastFiredTime < 3f;
            if (d > saveRange && !firingAtMe) { if (LetGoForAmmo == null || d < LetGoForAmmo) LetGoForAmmo = d; continue; }
            if (lowAmmo && !firingAtMe && _b.HitChance(s, e) < _b.Rules.FireDiscipline.LowAmmoMinHitChance) continue; // not worth a round
            if (_b.FriendNear(s, e.Position, 4f)) continue; // don't shoot into a melee with your mates
            float threat = e.Weapon.Threat * (e.IsLeader ? 1.5f : 1f) * (_b.Time - e.LastFiredTime < 3f ? 1.3f : 1f);
            if (e.IsTruck) threat = TruckThreat; // no gun: worth a shot only when no man is (trucks.md)
            if (e.MoraleState == MoraleState.Broken) threat *= 0.5f;
            // An anti-tank rifleman is there for the tanks: a hit that can go through the armour counts most.
            if (s.Weapon.CanHurtArmour)
                threat *= e.IsTank ? (s.Weapon.PenetrationAt(d) > Battle.ArmourFacing(e, s.Position) ? 20f : 4f) : 0.3f;
            float score = threat * (0.02f + _b.HitChance(s, e)) * (1f + 30f / MathF.Max(d, 10f));
            if (e == s.Target) score *= 1.3f; // keep shooting at the same man
            // A man a few metres away is the most immediate threat, whoever else is shooting: he is a tier of his own.
            bool close = d <= pointBlank && !e.IsTank && e.MoraleState != MoraleState.Broken;
            if (close != bestPointBlank) { if (!close) continue; bestScore = 0f; bestPointBlank = true; }
            if (score > bestScore) { bestScore = score; best = e; }
        }
        return best;
    }

    private CoverPoint? FindCover(Soldier s, Vector2 center, float radius)
    {
        CoverPoint? best = null;
        float bestScore = float.MinValue;
        float nearestThreat = _threats.Min(t => Vector2.Distance(t, s.Position));
        foreach (var c in _b.Map.CoverNear(center, radius))
        {
            if (c.ClaimedBy != -1 && c.ClaimedBy != s.Id) continue;
            float prot = Protection(c.Position);
            float d = Vector2.Distance(s.Position, c.Position);
            float score = prot - d / MathF.Max(radius, 10f) * 0.3f;
            if (c.CanFire) score += 0.15f; else score -= s.Suppression >= Mr.SuppressionShaken ? 0f : 0.25f;
            float closer = nearestThreat - _threats.Min(t => Vector2.Distance(t, c.Position));
            if (closer > 0f && center == s.Position) score -= closer * 0.02f; // don't run towards the enemy to hide
            score -= Crowding(s, c.Position) * 0.3f; // not on top of a squad mate: one burst or grenade would get both
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    /// <summary>Where to go inside the area the squad gave him: the best cover there, or a spread-out spot if none.</summary>
    private bool PickTaskSpot(Soldier s, out Vector2 dest, out CoverPoint? cover)
    {
        cover = null;
        float bestScore = float.MinValue;
        if (!s.TaskAssault)
        {
            foreach (var c in _b.Map.CoverNear(s.TaskPosition, s.TaskRadius))
            {
                if (c.ClaimedBy != -1 && c.ClaimedBy != s.Id) continue;
                float score = Protection(c.Position) + (c.CanFire ? 0.2f : -0.4f) - Vector2.Distance(s.Position, c.Position) / 150f
                              - Crowding(s, c.Position) * 0.5f + _b.Rng.Range(0f, 0.1f);
                if (score > bestScore) { bestScore = score; cover = c; }
            }
        }
        if (cover != null && bestScore > 0.1f)
        {
            dest = cover.Position;
            return true;
        }
        cover = null;
        // Open ground: spread out across the line of advance, a few metres apart.
        // The whole team spreads across the same line: measured from the team's middle, not from each man, or two
        // men coming from different sides would be given the same spot.
        var from = s.Team?.Centroid ?? s.Position;
        var dir = Geo.SafeNormalize(s.TaskPosition - from, s.Group.Facing);
        int slot = s.Team != null ? s.Team.Members.IndexOf(s) : s.Id;
        float offset = ((slot % 2 == 0) ? 1f : -1f) * (1 + slot / 2) * _b.Rules.Squad.ManSpacing;
        dest = s.TaskPosition + Geo.Perp(dir) * offset;
        dest = _b.Map.Nav.NearestWalkable(_b.Map.Clamp(dest, 1f));
        return Vector2.Distance(dest, s.Position) > 1f;
    }

    /// <summary>1 if a squad mate is at or heading for a spot right next to <paramref name="p"/> (closer than the
    /// squad's man spacing allows), falling to 0 at that spacing. Squad drill: men keep apart.</summary>
    private float Crowding(Soldier s, Vector2 p)
    {
        float gap = _b.Rules.Squad.ManSpacing;
        float worst = 0f;
        foreach (var m in s.Group.Members)
        {
            if (m == s || !m.IsActive) continue;
            var at = m.Destination ?? m.Position;
            float d = Vector2.Distance(at, p);
            if (d < gap) worst = MathF.Max(worst, 1f - d / gap);
        }
        return worst;
    }
}
