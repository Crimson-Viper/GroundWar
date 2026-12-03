using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// The battalion commander (milestone 7, part 2): the enemy's, and the player's own staff if he hands the battle
/// over to them. He orders companies, never squads, and only knows what reaches his HQ: the company reports and
/// the enemy sightings in them. An attacker takes the key points one at a time, nearest first, then goes for the
/// enemy HQ. A defender holds his key points, sends his reserve to retake one that falls, and brings it back to
/// guard his HQ if the enemy gets close. Both call the artillery on enemy they know are bunched together.
/// See docs/systems/battalion-commander.md.
/// </summary>
public sealed partial class BattalionCommander
{
    private readonly Battle _b;

    public BattalionCommander(Battle battle) { _b = battle; }

    private BattalionRules R => _b.Rules.Battalion;
    private float Time => _b.Time;

    public void Think(Battalion bn)
    {
        bn.NextThink = Time + R.ThinkInterval * _b.Rng.Range(0.85f, 1.15f);
        var hq = _b.Hq(bn.Side);
        if (hq == null || hq.Destroyed) return;
        if (!bn.Started) Start(bn);
        UpdateEnemyGroups(bn);
        UpdateSeenGround(bn);
        CheckTasks(bn);
        CheckOdds(bn);
        UpdateHeld(bn);
        if (bn.Posture == Posture.Attack) { if (!GuardHq(bn)) Reinforce(bn); Attack(bn); }
        else Defend(bn);
        AttachSupport(bn);
        Artillery(bn);
        SendPatrols(bn);
        // Still pressing: an attack or counterattack under way, or (for an attacker) places still to take and a
        // company fit to try. When an attacker has nobody left fit to attack, his attack has run out of steam.
        bn.Busy = bn.Tasks.Values.Any(t => t.Kind is BattalionTaskKind.Attack or BattalionTaskKind.Counterattack)
            || bn.Posture == Posture.Attack && (AnyFresh(bn, reserve: false) || AnyFresh(bn, reserve: true));
        bn.Intent = Describe(bn);
    }

    // ---------------------------------------------------------------- the start

    /// <summary>His first look: the reserve stays back, and a company standing on a key point holds it. A defender
    /// sends each of those a "hold" order, so its commander makes a defence plan.</summary>
    private void Start(Battalion bn)
    {
        bn.Started = true;
        foreach (var p in bn.Points) bn.Held[p] = null;
        bn.Held[bn.OwnHq] = bn.Side;
        foreach (var c in bn.Companies)
        {
            if (bn.Tasks.ContainsKey(c)) continue; // the scenario put it in reserve
            var p = bn.Points.Where(k => !k.IsHq && Vector2.Distance(k.Position, c.Centroid) <= k.Radius + 80f)
                .OrderBy(k => Vector2.Distance(k.Position, c.Centroid)).FirstOrDefault();
            bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Point = p, Issued = Time };
            if (p == null) continue;
            bn.Held[p] = bn.Side;
            if (bn.Posture == Posture.Defend)
                _b.SendOrder(c, new Order { Kind = OrderKind.Hold, Objective = p.Position, Radius = MathF.Min(p.Radius, 35f) });
        }
        Say(bn, bn.Posture == Posture.Attack
            ? $"Orders received: take {string.Join(", then ", AttackOrder(bn).Select(p => p.Name))}, then the enemy HQ."
            : $"Orders received: hold {string.Join(" and ", bn.Points.Where(p => bn.Held[p] == bn.Side && !p.IsHq).Select(p => p.Name))} and protect HQ.");
    }

    // ---------------------------------------------------------------- what the companies have told him

    /// <summary>Taken, failed, refused, or simply taking too long: the news from each company changes its task.</summary>
    private void CheckTasks(Battalion bn)
    {
        foreach (var c in bn.Companies)
        {
            if (!bn.Tasks.TryGetValue(c, out var t)) continue;
            if (c.CommanderDown && t.Kind != BattalionTaskKind.Hold)
            {
                bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Issued = Time };
                Say(bn, $"No word from {c.Name}'s commander: it'll have to carry on as best it can.");
                continue;
            }
            if (t.Kind is not (BattalionTaskKind.Attack or BattalionTaskKind.Counterattack) || t.Point is not { } p) continue;
            var news = bn.NewsOf(c);
            if (news.TakenAt >= t.Issued)
            {
                bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Point = p, Issued = Time };
                bn.Held[p] = bn.Side;
                bn.FailedAt.Remove(p);
                bn.Failures.Remove(p);
                Say(bn, p.IsHq ? $"{c.Name} has reached the enemy HQ." : $"{c.Name} has taken {p.Name}. It holds there.");
                // Whoever went in with it is free for the next job (its last order stands until it gets a new one).
                foreach (var other in bn.Companies)
                    if (other != c && bn.Tasks.TryGetValue(other, out var ot) && ot.Kind == BattalionTaskKind.Attack && ot.Point == p)
                        bn.Tasks[other] = new BattalionTask { Kind = BattalionTaskKind.Hold, Issued = Time };
            }
            else if (news.FailedAt >= t.Issued || TimedOut(c, t, p))
            {
                CountFailure(bn, p);
                bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Issued = Time };
                Say(bn, $"{c.Name}'s attack on {p.Name} has {(news.FailedAt >= t.Issued ? "failed" : "got nowhere")}. It holds where it is.");
            }
            else if (news.RefusedAt >= t.Issued && news.RefusedAt >= news.PlanAt)
            {
                if (t.RefusedAt < 0f)
                {
                    t.RefusedAt = Time;
                    bool fired = FireOn(bn, p.Position, $"{p.Name}, for {c.Name}", force: true);
                    Say(bn, $"{c.Name} says the attack on {p.Name} is a death trap.{(fired ? " Calling the artillery on it." : "")}");
                }
                else if (Time - t.RefusedAt > R.RefusalWait)
                {
                    if (!t.Insisted && bn.Traits.Aggression >= 3 && bn.StrengthOf(c) >= R.FreshStrength
                        && (!_b.Rules.Readiness.Enabled || bn.NewsOf(c).Readiness >= _b.Rules.Readiness.BattalionMinimum))
                    {
                        // Send the same order again: the company commander obeys an order he is given twice.
                        var again = new Order { Kind = OrderKind.Attack, Objective = p.Position, Radius = AttackRadius(p) };
                        _b.SendOrder(c, again);
                        bn.Tasks[c] = new BattalionTask { Kind = t.Kind, Point = p, Order = again, Issued = Time, Insisted = true, MarchAllowance = MarchAllowance(c, p) };
                        Say(bn, $"Insists: {c.Name} is to attack {p.Name}.");
                    }
                    else
                    {
                        CountFailure(bn, p);
                        bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Issued = Time };
                        Say(bn, $"Calls off {c.Name}'s attack on {p.Name}.");
                    }
                }
            }
        }
    }

    /// <summary>Who he believes holds each key point: his own company holding it, or the enemy if any are known
    /// there and none of his are.</summary>
    private void UpdateHeld(Battalion bn)
    {
        foreach (var p in bn.Points)
        {
            if (p.IsHq) continue;
            var before = bn.Held[p];
            bool ours = bn.Tasks.Any(kv => kv.Value.Kind == BattalionTaskKind.Hold && kv.Value.Point == p && !kv.Key.CommanderDown
                && bn.StrengthOf(kv.Key) >= R.SpentStrength) || HasGarrison(bn, p);
            int enemy = EnemyNear(bn, p.Position, p.Radius + R.KeyPointRange);
            if (ours) bn.Held[p] = bn.Side;
            else if (enemy > 0) bn.Held[p] = Battle.Enemy(bn.Side);
            if (before == bn.Side && bn.Held[p] != bn.Side)
            {
                Say(bn, $"{Cap(p.Name)} has fallen.");
                // The company that held it is no longer holding anything.
                foreach (var kv in bn.Tasks.ToList())
                    if (kv.Value.Point == p && kv.Value.Kind == BattalionTaskKind.Hold)
                        bn.Tasks[kv.Key] = new BattalionTask { Kind = BattalionTaskKind.Hold, Issued = Time };
            }
        }
    }

    // ---------------------------------------------------------------- garrisons

    /// <summary>A squad left behind still holds the place (his own men are always on his map).</summary>
    private static bool HasGarrison(Battalion bn, KeyPoint p) =>
        bn.Garrisons.TryGetValue(p, out var g) && g.CountEffective >= 2 && Vector2.Distance(g.Centroid, p.Position) <= p.Radius + 150f;

    /// <summary>Where a company he is about to send elsewhere should leave a squad: the key point it holds, unless
    /// another company or a garrison stays there. Null: nothing to leave.</summary>
    private Vector2? GarrisonFor(Battalion bn, Company c)
    {
        if (!R.GarrisonTowns || !bn.Tasks.TryGetValue(c, out var t) || t.Kind != BattalionTaskKind.Hold || t.Point is not { IsHq: false } p) return null;
        if (HasGarrison(bn, p)) return null;
        if (bn.Tasks.Any(kv => kv.Key != c && kv.Value.Kind == BattalionTaskKind.Hold && kv.Value.Point == p)) return null;
        return p.Position;
    }

    // ---------------------------------------------------------------- attacking

    private IEnumerable<KeyPoint> AttackOrder(Battalion bn) =>
        bn.Points.Where(p => !p.IsHq).OrderBy(p => Vector2.Distance(p.Position, bn.OwnHq.Position));

    /// <summary>Concentrate: one key point at a time (all three at the final assault on the HQ), with two companies
    /// going in together where he has them, so the defenders' fire is split. A bold man will run a second attack
    /// elsewhere only when he has a company left over.</summary>
    private void Attack(Battalion bn)
    {
        var targets = AttackOrder(bn).Where(p => bn.Held[p] != bn.Side).ToList();
        bool finalAssault = targets.Count == 0;
        if (finalAssault) targets.Add(bn.EnemyHq);
        int maxPoints = finalAssault ? 1 : bn.Traits.Aggression >= 4 ? 2 : 1;
        int perPoint = finalAssault ? 3 : R.CompaniesPerAttack;
        var attackedPoints = bn.Tasks.Values.Where(t => t.Kind == BattalionTaskKind.Attack && t.Point != null).Select(t => t.Point!).Distinct().ToList();
        foreach (var p in targets)
        {
            bool underAttack = attackedPoints.Contains(p);
            if (!underAttack && attackedPoints.Count >= maxPoints) break;
            if (underAttack && !finalAssault) continue;
            if (bn.FailedAt.TryGetValue(p, out float failed) && Time - failed < RetryWait(bn, p)) continue;
            // Who goes: the fittest free companies; the reserve where an attack has already failed, or when nobody
            // else is fit to. If the usual two don't give him the odds he wants, he adds more while he has them.
            var chosen = new List<(Company C, bool Reserve)>();
            var already = bn.Tasks.Where(kv => kv.Value.Kind == BattalionTaskKind.Attack && kv.Value.Point == p).Select(kv => kv.Key).ToList();
            float enemy = EnemyStrengthAt(bn, p);
            float need = Threshold(bn, p);
            float NeedFor(IEnumerable<Company> cs)
            {
                // Preparation pays: companies that have been settled a while need less of an edge.
                var list = cs.ToList();
                if (list.Count == 0 || !_b.Rules.Readiness.Enabled) return need;
                float prep = list.Average(c => Prepared(bn, c));
                return need * (1f - _b.Rules.Readiness.PrepThresholdCut * prep);
            }
            float Odds() => enemy <= 0f ? float.MaxValue : OwnStrength(bn, already.Concat(chosen.Select(x => x.C))) / enemy;
            while (chosen.Count + already.Count < perPoint || Odds() < NeedFor(chosen.Select(x => x.C)))
            {
                var c = Pick(bn, p, reserve: false, chosen.Select(x => x.C));
                bool reserve = false;
                if (c == null && (bn.FailedAt.ContainsKey(p) || finalAssault || !AnyFresh(bn, reserve: false) || chosen.Count > 0))
                { c = Pick(bn, p, reserve: true, chosen.Select(x => x.C)); reserve = c != null; }
                if (c == null) break;
                chosen.Add((c, reserve));
            }
            if (chosen.Count == 0) continue;
            need = NeedFor(chosen.Select(x => x.C));
            if (Odds() < need)
            {
                // Not strong enough there yet: he waits, and works the place over with the guns meanwhile.
                if (!bn.WaitingSaid.TryGetValue(p, out float said) || Time - said > Sr.WaitingSayInterval)
                {
                    bn.WaitingSaid[p] = Time;
                    bool shelled = FireOn(bn, p.Position, $"{p.Name}, to soften it up");
                    Say(bn, $"Not strong enough to attack {(p.IsHq ? "the enemy HQ" : p.Name)} yet ({OwnStrength(bn, already.Concat(chosen.Select(x => x.C))):0} against {enemy:0}, wants {need:0.#} to 1).{(shelled ? " Artillery on it meanwhile." : "")}");
                }
                else FireOn(bn, p.Position, $"{p.Name}, to soften it up");
                continue;
            }
            bn.WaitingSaid.Remove(p);
            int alreadyN = already.Count;
            int alongside = chosen.Count + alreadyN - 1;
            // Going in together means at the same time: he sets H-hour by the company with furthest to march.
            float hHour = R.HHour && chosen.Count >= 2 && alreadyN == 0
                ? Time + R.HHourMargin + chosen.Max(x => _b.MarchCost(x.C.Centroid, p.Position)) * R.HHourSecondsPerMetre : 0f;
            foreach (var (c, _) in chosen)
            {
                var order = new Order { Kind = OrderKind.Attack, Objective = p.Position, Radius = AttackRadius(p), Alongside = alongside, Garrison = GarrisonFor(bn, c), NotBefore = hHour };
                _b.SendOrder(c, order);
                bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Attack, Point = p, Order = order, HHour = hHour, Issued = Time, MarchAllowance = MarchAllowance(c, p) };
            }
            attackedPoints.Add(p);
            bool fired = EnemyNear(bn, p.Position, p.Radius + R.KeyPointRange) > 0 && FireOn(bn, p.Position, $"{p.Name}, ahead of the attack");
            string who = string.Join(" and ", chosen.Select(x => x.C.Name + (x.Reserve ? " (his reserve)" : "")));
            string odds = enemy > 0f ? $" (odds {OwnStrength(bn, chosen.Select(x => x.C)):0} against {enemy:0})" : "";
            Say(bn, $"Orders {who} to attack {(p.IsHq ? "the enemy HQ" : p.Name)}{(chosen.Count + alreadyN > 1 ? " together" : "")}{(hHour > 0f ? $", H-hour {AfterActionReport.Clock(hHour)}" : "")}{odds}.{(fired ? " Artillery on it first." : "")}");
        }
    }

    /// <summary>How settled (0 to 1) a company is, as he sees it: time since he last gave it an order.</summary>
    private float Prepared(Battalion bn, Company c) =>
        _b.Rules.Readiness.Enabled && bn.Tasks.TryGetValue(c, out var t) ? Math.Clamp((Time - t.Issued) / MathF.Max(1f, _b.Rules.Readiness.PrepTime), 0f, 1f) : 0f;

    /// <summary>An attack taking too long. After a short march, the time limit counts from the order. After a long one
    /// it counts from when the company came within battalion.attackArriveRange of the place (its own men are always on
    /// his map), so the march and the forming up for the attack don't eat into it; a company that never gets there is
    /// given the time limit plus twice the march allowance.</summary>
    private bool TimedOut(Company c, BattalionTask t, KeyPoint p)
    {
        // With an H-hour the attack can't be late before it was due to start.
        if (t.MarchAllowance <= 0f) return Time - MathF.Max(t.Issued, t.HHour) > R.AttackTimeLimit;
        if (t.ArrivedAt < 0f && Vector2.Distance(c.Centroid, p.Position) <= R.AttackArriveRange) t.ArrivedAt = Time;
        return t.ArrivedAt >= 0f ? Time - MathF.Max(t.ArrivedAt, t.HHour) > R.AttackTimeLimit
            : Time - MathF.Max(t.Issued, t.HHour) > R.AttackTimeLimit + 2f * t.MarchAllowance;
    }

    /// <summary>Extra time for a long march to the place: on a big map a company can be half an hour on the road
    /// before its attack even starts, and that is not an attack getting nowhere.</summary>
    private float MarchAllowance(Company c, KeyPoint p) =>
        MathF.Max(0f, _b.MarchCost(c.Centroid, p.Position) - R.AttackMarchBeyond) * R.AttackMarchSecondsPerMetre;

    private static float AttackRadius(KeyPoint p) => MathF.Min(p.Radius * 0.6f, p.IsHq ? 20f : 30f);

    /// <summary>The fittest company free for a new job (not already attacking, not holding a key point the enemy
    /// is near), nearest the target by the way he would march there (roads, bridges: Battle.MarchCost).</summary>
    private Company? Pick(Battalion bn, KeyPoint target, bool reserve, IEnumerable<Company>? besides = null)
    {
        Company? best = null;
        float bestScore = float.MaxValue;
        foreach (var c in bn.Companies)
        {
            if (!Free(bn, c, reserve) || besides != null && besides.Contains(c)) continue;
            float score = _b.MarchCost(c.Centroid, target.Position) - 300f * bn.StrengthOf(c);
            if (score < bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    private bool Free(Battalion bn, Company c, bool reserve)
    {
        if (c.CommanderDown || c.HqGroup.CountEffective == 0) return false;
        if (bn.StrengthOf(c) < R.FreshStrength) return false;
        // Readiness, not only odds: a company that has said it is spent isn't sent in again until it reports better.
        if (_b.Rules.Readiness.Enabled && bn.NewsOf(c).Readiness < _b.Rules.Readiness.BattalionMinimum) return false;
        if (!bn.Tasks.TryGetValue(c, out var t)) return !reserve;
        if (t.Kind == BattalionTaskKind.Reserve) return reserve;
        if (reserve) return false;
        if (t.Kind != BattalionTaskKind.Hold) return false;
        // Holding a key point the enemy is near (or his own HQ): it stays.
        if (t.Point is { } p && (p == bn.OwnHq || EnemyNear(bn, p.Position, p.Radius + 150f) > 0)) return false;
        return true;
    }

    internal bool FreeForTest(Battalion bn, Company c, bool reserve) => Free(bn, c, reserve);

    private bool AnyFresh(Battalion bn, bool reserve) => bn.Companies.Any(c => Free(bn, c, reserve));

    // ---------------------------------------------------------------- guarding his own HQ

    /// <summary>The enemy close to his HQ: a company comes back to guard it (a cautious man sends for one at the first
    /// sight of them). Losing the HQ loses the battle, so this goes for an attacker as much as a defender: his reserve
    /// if it is free, else a company holding somewhere quiet, else he calls the nearest one off whatever it is doing.
    /// An attacker lets the guard go again once the HQ has been quiet for a while. True if he sent for a guard.</summary>
    private bool GuardHq(Battalion bn)
    {
        int nearHq = EnemyNear(bn, bn.OwnHq.Position, R.HqThreatRange);
        if (nearHq > 0) bn.LastHqThreat = Time;
        var guards = bn.Tasks.Where(kv => kv.Value.Point == bn.OwnHq).Select(kv => kv.Key).ToList();
        if (guards.Count == 0 && nearHq >= (bn.Traits.Caution >= 4 ? 1 : 3))
        {
            var guard = Pick(bn, bn.OwnHq, reserve: true) ?? Pick(bn, bn.OwnHq, reserve: false);
            bool recalled = guard == null;
            guard ??= bn.Companies.Where(c => !c.CommanderDown && c.HqGroup.CountEffective > 0 && bn.StrengthOf(c) >= R.SpentStrength)
                .OrderBy(c => _b.MarchCost(c.Centroid, bn.OwnHq.Position)).FirstOrDefault();
            if (guard == null) return false;
            bool wasReserve = bn.Tasks.TryGetValue(guard, out var old) && old.Kind == BattalionTaskKind.Reserve;
            _b.SendOrder(guard, new Order { Kind = OrderKind.Hold, Objective = bn.OwnHq.Position, Radius = 30f, Garrison = GarrisonFor(bn, guard) });
            bn.Tasks[guard] = new BattalionTask { Kind = BattalionTaskKind.Hold, Point = bn.OwnHq, Issued = Time, WasReserve = wasReserve };
            Say(bn, recalled ? $"Enemy close to HQ ({nearHq} seen) and nobody to spare: calls {guard.Name} back to guard it."
                : $"Enemy close to HQ ({nearHq} seen): {guard.Name} is to guard it.");
            return true;
        }
        if (bn.Posture == Posture.Attack && guards.Count > 0 && Time - bn.LastHqThreat > R.HqGuardStandDown)
            foreach (var c in guards)
            {
                bool back = bn.Tasks[c].WasReserve;
                bn.Tasks[c] = new BattalionTask { Kind = back ? BattalionTaskKind.Reserve : BattalionTaskKind.Hold, Issued = Time };
                Say(bn, $"HQ quiet again: {c.Name} is {(back ? "his reserve" : "free")} again.");
            }
        return false;
    }

    // ---------------------------------------------------------------- helping a company in trouble

    /// <summary>A company holding ground has said "hard pressed, no reserve left" (docs/systems/company-defence.md).
    /// He turns the guns on the enemy in front of it, and sends a company to hold the place with it: his reserve if it
    /// is free, else a company holding somewhere quiet. With nobody to send he says so, and the company is on its
    /// own. One answer per call for help. True if he sent a company. See docs/systems/helping-a-pressed-company.md.</summary>
    private bool Reinforce(Battalion bn)
    {
        foreach (var c in bn.Companies)
        {
            var news = bn.NewsOf(c);
            if (news.HelpAt <= news.HelpAnswered || Time - news.HelpAt > R.HelpFresh) continue;
            if (c.CommanderDown || !bn.Tasks.TryGetValue(c, out var t) || t.Kind != BattalionTaskKind.Hold) continue;
            news.HelpAnswered = Time;
            var at = t.Point?.Position ?? c.Centroid;
            string where = t.Point is { } kp ? (kp.IsHq ? "HQ" : kp.Name) : "where it is";
            // The guns first: the biggest enemy group he knows of in front of the company.
            var target = bn.EnemyGroups.Where(g => g.Confirmed && Time - g.LastSeen <= R.ContactAge && Vector2.Distance(g.Centre, at) <= R.HelpFireRange)
                .OrderByDescending(g => g.Strength).FirstOrDefault();
            bool fired = target != null && FireOn(bn, target.Centre, $"enemy pressing {c.Name}", force: true);
            // Somebody already on the way there, or there with it: no second company.
            bool coming = bn.Tasks.Any(kv => kv.Key != c && kv.Value.Kind == BattalionTaskKind.Hold
                && (t.Point != null ? kv.Value.Point == t.Point : Vector2.Distance(kv.Key.Centroid, at) < 200f));
            var help = coming ? null : Pick(bn, t.Point ?? new KeyPoint { Position = at }, reserve: true, new[] { c })
                ?? Pick(bn, t.Point ?? new KeyPoint { Position = at }, reserve: false, new[] { c });
            if (help == null)
            {
                Say(bn, $"{c.Name} is hard pressed holding {where}. {(coming ? "Help is already there or on its way." : "Nobody to send.")}{(fired ? " Artillery on the enemy in front of it." : "")}");
                continue;
            }
            var order = new Order { Kind = OrderKind.Hold, Objective = at, Radius = MathF.Min(t.Point?.Radius ?? 35f, 35f), Garrison = GarrisonFor(bn, help) };
            _b.SendOrder(help, order);
            bn.Tasks[help] = new BattalionTask { Kind = BattalionTaskKind.Hold, Point = t.Point, Order = order, Issued = Time };
            Say(bn, $"{c.Name} is hard pressed holding {where}: sends {help.Name} to hold it with them.{(fired ? " Artillery on the enemy in front of it." : "")}");
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- defending

    private void Defend(Battalion bn)
    {
        if (GuardHq(bn)) return;
        if (Reinforce(bn)) return;
        // A key point has fallen: retake it with the reserve if the enemy there aren't too many for it.
        if (bn.Tasks.Values.Any(t => t.Kind == BattalionTaskKind.Counterattack) && bn.Traits.Aggression < 4) return;
        foreach (var p in bn.Points.Where(k => !k.IsHq && bn.Held[k] == Battle.Enemy(bn.Side)).OrderBy(k => Vector2.Distance(k.Position, bn.OwnHq.Position)))
        {
            if (bn.Tasks.Values.Any(t => t.Kind == BattalionTaskKind.Counterattack && t.Point == p)) continue;
            if (bn.FailedAt.TryGetValue(p, out float failed) && Time - failed < RetryWait(bn, p)) continue;
            var c = Pick(bn, p, reserve: true) ?? (bn.Traits.Aggression >= 4 ? Pick(bn, p, reserve: false) : null);
            if (c == null) return;
            // A bold man counterattacks against odds; a careful one only when he has the men for it. He weighs the
            // enemy there from his strength map (machine guns and tanks count for more than a man).
            float enemy = EnemyStrengthAt(bn, p, assumeGarrison: false);
            float odds = 0.7f + 0.2f * (bn.Traits.Aggression - 3) - 0.1f * (bn.Traits.Caution - 3);
            if (enemy > bn.NewsOf(c).Strength * odds) continue;
            var order = new Order { Kind = OrderKind.Attack, Objective = p.Position, Radius = AttackRadius(p), Garrison = GarrisonFor(bn, c) };
            _b.SendOrder(c, order);
            bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Counterattack, Point = p, Order = order, Issued = Time, MarchAllowance = MarchAllowance(c, p) };
            bool fired = FireOn(bn, p.Position, $"{p.Name}, before {c.Name}'s counterattack");
            Say(bn, $"Orders {c.Name} to counterattack {p.Name} (enemy strength there about {enemy:0}).{(fired ? " Artillery on it first." : "")}");
            return;
        }
    }

    // ---------------------------------------------------------------- artillery

    /// <summary>Enemy he knows are bunched together, away from his own men: worth a fire mission.</summary>
    private void Artillery(Battalion bn)
    {
        if (Time - bn.LastArtillery < R.ArtilleryCooldown || _b.ArtilleryFor(bn.Side, FireKind.He) == null) return;
        // Guns are not wasted on a guess: only enemy someone has actually seen (or seen the flash of).
        var recent = Recent(bn).Where(k => k.Confidence >= Sr.ConfirmedConfidence).ToList();
        int best = 0;
        Vector2 at = default;
        foreach (var k in recent)
        {
            int n = 0;
            Vector2 sum = Vector2.Zero;
            foreach (var o in recent)
                if (Vector2.DistanceSquared(o.LastPosition, k.LastPosition) <= 40f * 40f) { n++; sum += o.LastPosition; }
            if (n > best) { best = n; at = sum / n; }
        }
        if (best < R.ArtilleryMinTargets) return;
        string where = bn.Points.OrderBy(p => Vector2.Distance(p.Position, at)).Select(p => Vector2.Distance(p.Position, at) < p.Radius + 120f ? $" near {(p.IsHq ? (p == bn.OwnHq ? "HQ" : "the enemy HQ") : p.Name)}" : "").FirstOrDefault() ?? "";
        if (FireOn(bn, at, $"{best} enemy seen together{where}"))
            Say(bn, $"Artillery on {best} enemy seen together{where}.");
    }

    /// <summary>Call the artillery on a place, unless his own men are too close or the guns fired too recently.</summary>
    private bool FireOn(Battalion bn, Vector2 at, string reason, bool force = false)
    {
        if (!force && Time - bn.LastArtillery < R.ArtilleryCooldown) return false;
        if (_b.ArtilleryFor(bn.Side, FireKind.He) == null) return false;
        // His own men are always on his map (own troops are never hidden), so he knows when it's too close.
        foreach (var s in _b.Hash.Near(bn.Side, at, R.ArtilleryDangerClose))
            if (s.IsActive && Vector2.Distance(s.Position, at) < R.ArtilleryDangerClose) return false;
        if (_b.CallArtillery(bn.Side, at, FireKind.He, _b.Rules.Support.ArtilleryRounds, reason) == null) return false;
        bn.LastArtillery = Time;
        return true;
    }

    // ---------------------------------------------------------------- what he knows

    private IEnumerable<Contact> Recent(Battalion bn)
    {
        var hq = _b.Hq(bn.Side)!;
        foreach (var k in hq.Knowledge.Contacts)
            if (Time - k.LastSeen <= R.ContactAge) yield return k;
    }

    private int EnemyNear(Battalion bn, Vector2 at, float radius)
    {
        int n = 0;
        foreach (var k in Recent(bn))
            if (Vector2.DistanceSquared(k.LastPosition, at) <= radius * radius) n++;
        return n;
    }

    private static string Cap(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    private void Say(Battalion bn, string text) => _b.Log.Add(Time, -1, $"{bn.Commander}: {text}", bn.Side, LogKind.Key);

    /// <summary>His intentions in a line, for the game's battalion panel.</summary>
    private static string Describe(Battalion bn)
    {
        var parts = new List<string>();
        foreach (var kind in new[] { BattalionTaskKind.Attack, BattalionTaskKind.Counterattack, BattalionTaskKind.Hold, BattalionTaskKind.Reserve })
        {
            var cos = bn.Tasks.Where(kv => kv.Value.Kind == kind).ToList();
            if (cos.Count == 0) continue;
            string What(KeyValuePair<Company, BattalionTask> kv) => kv.Value.Point is { } p
                ? $"{kv.Key.Name} ({(p.IsHq ? (p == bn.OwnHq ? "HQ" : "the enemy HQ") : p.Name)})" : kv.Key.Name;
            string verb = kind switch
            {
                BattalionTaskKind.Attack => "attacking",
                BattalionTaskKind.Counterattack => "counterattacking",
                BattalionTaskKind.Hold => "holding",
                _ => "in reserve",
            };
            parts.Add($"{verb}: {string.Join(", ", cos.Select(What))}");
        }
        return string.Join("; ", parts);
    }
}
