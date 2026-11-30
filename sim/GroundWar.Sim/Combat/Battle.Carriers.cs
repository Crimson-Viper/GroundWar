using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

public enum PartyState { AtDepot, Loading, Out, HandingOver, Back, Gone }

/// <summary>A carrying party: a few men of the depot who take ammunition, building supplies and rations out to the
/// squads on foot, hand them over, and walk back for more.</summary>
public sealed class CarryingParty
{
    public int Id { get; init; }
    public Depot Depot { get; set; } = null!;
    /// <summary>The party's men, a group like any other (it can be seen, shot at and hit).</summary>
    public Group Group { get; init; } = null!;
    /// <summary>Where it waits at the depot.</summary>
    public Vector2 Home { get; init; }
    public PartyState State { get; internal set; }
    /// <summary>The squad it is taking its load to.</summary>
    public Group? Target { get; internal set; }
    /// <summary>A tank stranded out of fuel that it is taking fuel cans to (then Target is the tank's platoon).</summary>
    public Soldier? TargetTank { get; internal set; }
    /// <summary>Fuel it is carrying, in metres of driving (docs/systems/vehicle-supply.md).</summary>
    public float Fuel { get; internal set; }
    /// <summary>What it is carrying: ammunition in men's loads (one man's full load of magazines), building supplies
    /// and rations in squad loads.</summary>
    public float Ammo { get; internal set; }
    public float Stores { get; internal set; }
    public float Rations { get; internal set; }
    internal float Until { get; set; }
    /// <summary>Men carrying the load now, and when it set out.</summary>
    internal int LoadedBy { get; set; }
    internal int LoadedAt { get; set; }
    /// <summary>Loads handed over so far.</summary>
    public int Trips { get; internal set; }
    /// <summary>What it is doing, in plain words, for the details panel.</summary>
    public string Doing { get; internal set; } = "Waiting at the depot";
}

/// <summary>
/// Carrying parties (Logistics and Fortification design doc: carrying parties; Core AI spec, "Ammunition": resupply
/// belongs to the logistics system). Each depot has a few parties of real men. A squad running short of ammunition,
/// building supplies or rations is sent one: the party loads up at the depot, walks out to the squad by the squad
/// routes like any other group, hands over its load (and tops up any other squads near the drop), and walks back. It
/// can be seen, shot at and killed on the way; a man hit loses what he was carrying. It won't set out along a line the
/// enemy stands across, and turns back if the enemy turns up across the way ahead. See docs/systems/supply.md.
/// </summary>
public sealed partial class Battle
{
    private readonly List<CarryingParty> _parties = new();
    public IReadOnlyList<CarryingParty> Parties => _parties;

    /// <summary>The carrying party a group of carriers belongs to, if it is one.</summary>
    public CarryingParty? PartyOf(Group g) => g.IsCarriers ? _parties.FirstOrDefault(p => p.Group == g) : null;

    /// <summary>Each depot's carrying parties, waiting beside it.</summary>
    private void SetUpParties()
    {
        var sr = Rules.Supply;
        if (!sr.Enabled || sr.PartySize <= 0 || !Data.Weapons.TryGetValue("rifle", out var rifle)) return;
        foreach (var d in _depots)
        {
            var sideDef = Scenario.Sides.First(s => Enum.Parse<Side>(s.Side, ignoreCase: true) == d.Side);
            var rear = Geo.SafeNormalize(BattleMap.V(sideDef.Rear), -Vector2.UnitX);
            var across = new Vector2(-rear.Y, rear.X);
            for (int k = 0; k < sr.PartiesPerDepot; k++)
            {
                // Beside the depot, a little to its rear, one party either side.
                var home = Map.Nav.NearestWalkable(Map.Clamp(d.Position + rear * 12f + across * (k % 2 == 0 ? 1f : -1f) * (10f + 8f * (k / 2)), 2f));
                var g = new Group(d.Side)
                {
                    Id = _groups.Count, Name = $"{d.Name} carrying party {k + 1}", Order = GroupOrder.Hold, Objective = home,
                    ObjectiveRadius = 6f, Facing = -rear, Rear = rear, IsCarriers = true,
                    FireRule = FireRule.ReturnFire, // not a fighting force: they shoot back, they don't pick fights
                };
                g.OriginalOrder = GroupOrder.Hold;
                _groups.Add(g);
                for (int i = 0; i < sr.PartySize; i++) AddSoldier(g, rifle, home, new Vector2(6f, 6f), 0f);
                MakeLeader(g, g.Members[0], initial: true);
                SplitIntoTeams(g);
                g.StartStrength = g.Members.Count;
                g.HoldPosition = home;
                g.Post = home;
                g.PostOrdered = true;
                g.NextResite = float.MaxValue;
                g.NextThink = Rng.Range(0f, Rules.Squad.ThinkInterval);
                foreach (var m in g.Members) { m.Task = TaskMode.Hold; m.TaskPosition = m.Position; m.TaskRadius = Rules.Squad.TeamRadius; }
                _parties.Add(new CarryingParty { Id = _parties.Count, Depot = d, Group = g, Home = home });
            }
        }
    }

    /// <summary>A squad's ammunition: the share of a full load its fit men have left, on average.</summary>
    public static float SquadAmmo(Group g)
    {
        float sum = 0f; int n = 0;
        foreach (var m in g.Members)
        {
            if (!m.IsEffective || m.IsTank || !Resuppliable(m)) continue;
            sum += AmmoShare(m); n++;
        }
        return n == 0 ? 1f : sum / n;
    }

    /// <summary>A man a carrying party can bring ammunition for: small arms, carried by him.</summary>
    private static bool Resuppliable(Soldier m) => !m.IsTank && m.Weapon.Magazines > 0 && !m.Weapon.IsShell;

    /// <summary>A squad a carrying party can be sent to.</summary>
    private static bool Supplyable(Group g) => !g.IsVehicles && !g.IsCrew && !g.IsCarriers;

    /// <summary>How badly a squad needs a carrying party (0: it doesn't).</summary>
    private float Need(Group g)
    {
        var sr = Rules.Supply;
        float need = 0f;
        float ammo = SquadAmmo(g);
        if (ammo < sr.SendWhenAmmoBelow) need = MathF.Max(need, 1f - ammo + 0.25f); // ammunition comes first
        if (g.Stores < sr.SendWhenBelow) need = MathF.Max(need, 1f - g.Stores);
        if (g.Rations < sr.SendWhenBelow) need = MathF.Max(need, 1f - g.Rations);
        return need;
    }

    /// <summary>Every supply check: each party moves on to its next job.</summary>
    private void UpdateParties()
    {
        foreach (var p in _parties) UpdateParty(p);
    }

    private void UpdateParty(CarryingParty p)
    {
        var sr = Rules.Supply;
        var g = p.Group;
        int fit = g.CountEffective;
        if (p.State == PartyState.Gone) return;
        if (fit == 0)
        {
            p.State = PartyState.Gone;
            p.Doing = "Lost";
            p.Ammo = p.Stores = p.Rations = p.Fuel = 0f;
            p.TargetTank = null;
            Note(g, $"{g.Name} has been wiped out{(p.Target != null ? $" on its way to {p.Target.Name}" : "")}", LogKind.Key);
            p.Target = null;
            return;
        }
        // A man hit drops what he was carrying: the load shrinks with the party.
        if (p.State is PartyState.Out && fit < p.LoadedBy)
        {
            float keep = fit / (float)p.LoadedBy;
            p.Ammo *= keep; p.Stores *= keep; p.Rations *= keep; p.Fuel *= keep;
            p.LoadedBy = fit;
        }

        switch (p.State)
        {
            case PartyState.AtDepot:
            {
                if (p.Depot.Lost) { p.Doing = "Its depot has been taken"; return; }
                // A tank stranded out of fuel comes first: fuel cans for it (vehicle-supply.md).
                if (StrandedTankFor(p.Depot, p) is { } dry && !TruckCanTake(p.Depot, dry)) // a truck goes if it can (trucks.md)
                {
                    p.TargetTank = dry;
                    p.Target = dry.Group;
                    p.State = PartyState.Loading;
                    p.Until = Time + sr.LoadTime;
                    p.Doing = $"Loading fuel cans for {dry.Label}";
                    return;
                }
                var target = NeediestSquad(p);
                if (target == null) { p.Doing = "Waiting at the depot"; return; }
                p.Target = target;
                p.State = PartyState.Loading;
                p.Until = Time + sr.LoadTime;
                p.Doing = $"Loading up for {target.Name}";
                return;
            }
            case PartyState.Loading:
                if (Time < p.Until) return;
                if (p.TargetTank is { } fuelFor)
                {
                    if (!StillStranded(fuelFor, p.Depot)) { GoHome(p, null); return; }
                    SetOutWithFuel(p, fuelFor, fit);
                    return;
                }
                if (p.Target is not { } t || !StillWorthGoing(p, t)) { GoHome(p, null); return; }
                SetOut(p, t, fit);
                return;
            case PartyState.Out when p.TargetTank is { } tank:
            {
                if (!tank.IsActive) { GoHome(p, $"{tank.Label} is lost"); return; }
                if (fit * 2 <= p.LoadedAt) { GoHome(p, "too many of its men hit"); return; }
                if (Vector2.Distance(g.Center, tank.Position) <= sr.HandOverRadius)
                {
                    Refuel(tank, p.Fuel, g.Name);
                    p.Fuel = 0f;
                    p.Trips++;
                    p.State = PartyState.HandingOver;
                    p.Until = Time + Rules.VehicleSupply.RefuelTime;
                    p.Doing = $"Pouring fuel into {tank.Label}";
                    StopWhereItIs(g);
                    return;
                }
                if (LineCut(g.Center, tank.Position, g.Side)) { GoHome(p, "enemy across the way ahead"); return; }
                if (g.Order == GroupOrder.Hold || Vector2.Distance(g.Objective, tank.Position) > 15f) SendTo(g, tank.Position, sr.HandOverRadius * 0.5f);
                return;
            }
            case PartyState.Out:
            {
                var tgt = p.Target!;
                if (tgt.CountEffective == 0) { GoHome(p, $"{tgt.Name} is gone"); return; }
                // Lost half its men: it turns back with what it has left.
                if (fit * 2 <= p.LoadedAt) { GoHome(p, "too many of its men hit"); return; }
                if (Vector2.Distance(g.Center, tgt.Center) <= sr.HandOverRadius)
                {
                    HandOver(p);
                    p.State = PartyState.HandingOver;
                    p.Until = Time + sr.HandOverTime;
                    p.Doing = $"Handing over to {tgt.Name}";
                    StopWhereItIs(g);
                    return;
                }
                // The enemy across the way ahead: it doesn't walk into them.
                if (LineCut(g.Center, tgt.Center, g.Side)) { GoHome(p, "enemy across the way ahead"); return; }
                if (g.Order == GroupOrder.Hold || Vector2.Distance(g.Objective, tgt.Center) > 15f) SendTo(g, tgt.Center, sr.HandOverRadius * 0.5f);
                return;
            }
            case PartyState.HandingOver:
                if (Time < p.Until) return;
                GoHome(p, null);
                return;
            case PartyState.Back:
                if (Vector2.Distance(g.Center, p.Home) <= 15f || g.Order == GroupOrder.Hold && Vector2.Distance(g.Objective, p.Home) < 1f)
                {
                    p.State = PartyState.AtDepot;
                    p.Target = null;
                    p.TargetTank = null;
                    p.Ammo = p.Stores = p.Rations = p.Fuel = 0f;
                    p.Doing = "Waiting at the depot";
                    StopWhereItIs(g);
                    g.HoldPosition = p.Home; g.Post = p.Home;
                }
                else if (g.Order == GroupOrder.Hold) SendTo(g, p.Home, 6f);
                return;
        }
    }

    /// <summary>The squad this party should take its next load to: the neediest one supplied from its depot that no other
    /// party is already seeing to (nearest first on a tie).</summary>
    private Group? NeediestSquad(CarryingParty p)
    {
        Group? best = null;
        float bestNeed = 0f, bestD = float.MaxValue;
        foreach (var g in _groups)
        {
            if (g.Side != p.Depot.Side || !Supplyable(g) || !g.Supplied || g.SupplyDepot != p.Depot || g.CountEffective == 0) continue;
            float need = Need(g);
            if (need <= 0f) continue;
            if (_parties.Any(o => o != p && o.Target == g && o.State is PartyState.Loading or PartyState.Out or PartyState.HandingOver)) continue;
            if (TruckServing(g)) continue;
            if (TruckCanTake(p.Depot, g)) continue; // far out: the depot's truck takes it (trucks.md)
            float d = Vector2.Distance(g.Center, p.Depot.Position);
            if (need > bestNeed + 0.05f || MathF.Abs(need - bestNeed) <= 0.05f && d < bestD) { best = g; bestNeed = need; bestD = d; }
        }
        return best;
    }

    /// <summary>Loaded up: each man carries his share, and the party sets out for the squad.</summary>
    private void SetOut(CarryingParty p, Group t, int fit)
    {
        var sr = Rules.Supply;
        var g = p.Group;
        p.Target = t;
        p.Ammo = fit * sr.AmmoPerCarrier;
        p.Stores = fit * sr.StoresPerCarrier;
        p.Rations = fit * sr.RationsPerCarrier;
        p.LoadedBy = p.LoadedAt = fit;
        p.State = PartyState.Out;
        SendTo(g, t.Center, sr.HandOverRadius * 0.5f);
        p.Doing = $"Carrying supplies to {t.Name}";
        Note(g, $"{g.Name} sets out for {t.Name} ({Vector2.Distance(g.Center, t.Center):0} m) with ammunition, stores and rations");
    }

    /// <summary>Loaded with fuel cans: the party sets out for the stranded tank.</summary>
    private void SetOutWithFuel(CarryingParty p, Soldier tank, int fit)
    {
        var g = p.Group;
        p.Target = tank.Group;
        p.Ammo = p.Stores = p.Rations = 0f;
        p.Fuel = fit * Rules.Supply.FuelPerCarrier;
        p.LoadedBy = p.LoadedAt = fit;
        p.State = PartyState.Out;
        SendTo(g, tank.Position, Rules.Supply.HandOverRadius * 0.5f);
        p.Doing = $"Carrying fuel to {tank.Label}";
        Note(g, $"{g.Name} sets out for {tank.Label} ({Vector2.Distance(g.Center, tank.Position):0} m) with fuel cans");
    }

    private bool StillWorthGoing(CarryingParty p, Group t) =>
        !p.Depot.Lost && t.CountEffective > 0 && t.Supplied && Need(t) > 0f;

    /// <summary>Hand the load over: the squad it came for first, then any others of its side near the drop, nearest
    /// first, until it is all gone. Machine gunners get their belts first.</summary>
    private void HandOver(CarryingParty p)
    {
        float ammo = p.Ammo, stores = p.Stores, rations = p.Rations;
        var (mags, fed) = HandOverLoad(p.Target!, p.Group.Center, p.Group.Side, ref ammo, ref stores, ref rations);
        p.Ammo = ammo; p.Stores = stores; p.Rations = rations;
        p.Trips++;
        Note(p.Group, fed.Count == 0 ? $"{p.Group.Name} reaches {p.Target!.Name}, which needs nothing now"
            : $"{p.Group.Name} hands over {(mags > 0 ? $"{mags} magazines and belts, " : "")}stores and rations to {string.Join(", ", fed)}");
    }

    /// <summary>Share a load out at a drop (carrying parties and trucks): <paramref name="target"/> first, then other
    /// squads of the side within the drop radius, nearest first, until it runs out. Returns the magazines handed over
    /// and the squads that got something.</summary>
    internal (int Mags, List<string> Fed) HandOverLoad(Group target, Vector2 at, Side side, ref float ammo, ref float stores, ref float rations)
    {
        var sr = Rules.Supply;
        var squads = new List<Group> { target };
        squads.AddRange(_groups.Where(o => o != target && o.Side == side && Supplyable(o) && o.CountEffective > 0
                                           && Vector2.Distance(o.Center, at) <= sr.DropRadius)
                               .OrderBy(o => Vector2.Distance(o.Center, at)));
        int mags = 0;
        var fed = new List<string>();
        foreach (var g in squads)
        {
            if (!Supplyable(g)) continue;
            int before = mags;
            foreach (var m in g.Members.Where(m => m.IsEffective && Resuppliable(m)).OrderByDescending(m => m.Weapon.IsMachineGun).ThenBy(AmmoShare))
            {
                float perMag = 1f / (m.Weapon.Magazines + 1);
                while (m.SpareMagazines < m.Weapon.Magazines && ammo >= perMag - 1e-4f)
                {
                    m.SpareMagazines++;
                    ammo -= perMag;
                    mags++;
                }
            }
            float s = MathF.Min(1f - g.Stores, stores), r = MathF.Min(1f - g.Rations, rations);
            g.Stores += s; stores -= s;
            g.Rations += r; rations -= r;
            if (mags > before || s > 0.01f || r > 0.01f) fed.Add(g.Name);
        }
        ammo = MathF.Max(0f, ammo);
        return (mags, fed);
    }

    private void GoHome(CarryingParty p, string? why)
    {
        if (why != null) Note(p.Group, $"{p.Group.Name} turns back ({why})");
        p.State = PartyState.Back;
        p.Doing = why == null ? "Walking back to the depot" : $"Turned back: {why}";
        SendTo(p.Group, p.Home, 6f);
    }

    /// <summary>Send a party somewhere: an Advance that is only a move, which the sergeant carries out by the squad routes.</summary>
    private void SendTo(Group g, Vector2 to, float radius)
    {
        g.Order = GroupOrder.Advance;
        g.MoveOnly = true;
        g.Objective = Map.Nav.NearestWalkable(Map.Clamp(to, 2f));
        g.ObjectiveRadius = radius;
        g.PostOrdered = true;
        g.NextThink = Time;
    }

    private void StopWhereItIs(Group g)
    {
        g.Order = GroupOrder.Hold;
        g.MoveOnly = false;
        g.HoldPosition = g.Center;
        g.Post = g.Center;
        g.PostOrdered = true;
        g.NextThink = Time;
    }

    /// <summary>For tests: the party has loaded up for <paramref name="target"/> and sets out now.</summary>
    internal void SendPartyForTest(CarryingParty p, Group target)
    {
        SetOut(p, target, p.Group.CountEffective);
    }
}
