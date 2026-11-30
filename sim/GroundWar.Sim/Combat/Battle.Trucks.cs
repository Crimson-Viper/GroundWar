using System.Numerics;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

public enum TruckState { AtDepot, Loading, Out, Unloading, Back, Wrecked }

/// <summary>A depot's supply truck: one soft vehicle (a Soldier whose Vehicle is the "truck" type) with its job.</summary>
public sealed class Truck
{
    public int Id { get; init; }
    public Depot Depot { get; init; } = null!;
    /// <summary>The vehicle itself: it can be seen, shot at and wrecked like any other target.</summary>
    public Soldier Vehicle { get; init; } = null!;
    /// <summary>Its group of one (IsTrucks and IsCarriers: not a fighting force).</summary>
    public Group Group { get; init; } = null!;
    /// <summary>Where it parks at the depot.</summary>
    public Vector2 Home { get; init; }
    public TruckState State { get; internal set; }
    /// <summary>The squad it is driving to, or the platoon of the tank it is taking fuel to.</summary>
    public Group? Target { get; internal set; }
    /// <summary>A tank stranded out of fuel it is driving to.</summary>
    public Soldier? TargetTank { get; internal set; }
    /// <summary>What is aboard: ammunition in men's loads, building supplies and rations in squad loads, fuel in metres
    /// of a tank's driving.</summary>
    public float Ammo { get; internal set; }
    public float Stores { get; internal set; }
    public float Rations { get; internal set; }
    public float Fuel { get; internal set; }
    internal float Until { get; set; }
    internal float NextLook { get; set; }
    /// <summary>Loads delivered so far.</summary>
    public int Trips { get; internal set; }
    /// <summary>What it is doing, in plain words, for the details panel and the timeline.</summary>
    public string Doing { get; internal set; } = "Parked at the depot";
}

/// <summary>
/// Supply trucks (Core AI Spec, Vehicles, "Soft vehicles": Agreed 30 Nov 2026, trucks are the first soft vehicle).
/// Each depot has a truck or two. A squad running short a long way from its depot, or a tank stranded out of fuel,
/// is driven a full load: the truck loads up, drives out on the vehicle grid, stops near them and unloads (fuel into
/// the tank; ammunition, building supplies and rations to the squad and any others near the drop), and drives back.
/// It is soft: rifle and machine-gun bullets can wreck it, grenades, shells and tank fire always do, and its load goes
/// with it. Its driver keeps it away from the enemy: he won't take a job where his side knows of enemy close to the
/// drop, and turns back with his load at the first shot or the first enemy close by. Nearer squads are still walked
/// to by the carrying parties (Battle.Carriers.cs). See docs/systems/trucks.md.
/// </summary>
public sealed partial class Battle
{
    private readonly List<Truck> _trucks = new();
    public IReadOnlyList<Truck> Trucks => _trucks;

    /// <summary>The truck a soldier is, if it is one.</summary>
    public Truck? TruckOf(Soldier s) => s.IsTruck ? _trucks.FirstOrDefault(k => k.Vehicle == s) : null;

    /// <summary>Each depot's trucks, parked beside it.</summary>
    private void SetUpTrucks()
    {
        var tr = Rules.Trucks;
        if (!tr.Enabled || tr.PerDepot <= 0 || !Data.Vehicles.TryGetValue("truck", out var v) || !v.Soft) return;
        var rifle = Data.Weapons["rifle"];
        foreach (var d in _depots)
        {
            // A truck only takes jobs further out than MinDistance. On a map with no ground that far from the depot it
            // would never get one, so none is parked there (it would only be a target).
            float reach = 0f;
            foreach (var c in new[] { Vector2.Zero, new Vector2(Map.Width, 0f), new Vector2(0f, Map.Height), new Vector2(Map.Width, Map.Height) })
                reach = MathF.Max(reach, Vector2.Distance(c, d.Position));
            if (reach < tr.MinDistance + 50f) continue;
            var sideDef = Scenario.Sides.First(s => Enum.Parse<Side>(s.Side, ignoreCase: true) == d.Side);
            var rear = Core.Geo.SafeNormalize(BattleMap.V(sideDef.Rear), -Vector2.UnitX);
            var across = new Vector2(-rear.Y, rear.X);
            for (int k = 0; k < tr.PerDepot; k++)
            {
                // Behind the depot, beyond the carrying parties.
                var home = Map.TankNav.NearestWalkable(Map.Clamp(d.Position + rear * 28f + across * (k - (tr.PerDepot - 1) * 0.5f) * 9f, 4f), 25f);
                var g = new Group(d.Side)
                {
                    Id = _groups.Count, Name = $"{d.Name} truck {k + 1}", Order = GroupOrder.Hold, Objective = home,
                    ObjectiveRadius = 6f, Facing = -rear, Rear = rear, IsCarriers = true, IsTrucks = true,
                    FireRule = FireRule.HoldFire,
                };
                g.OriginalOrder = GroupOrder.Hold;
                g.HoldPosition = home;
                g.NextThink = float.MaxValue; // the truck's job is run from here, not by a sergeant
                _groups.Add(g);
                var s = new Soldier
                {
                    Id = _soldiers.Count, Side = d.Side, Group = g, Vehicle = v, Weapon = rifle, Magazine = 0, SpareMagazines = 0,
                    Skill = 0.5f, Bravery = 50f, Nerve = 50f, Position = home, Facing = -rear,
                    NextThink = float.MaxValue, NextPerceive = float.MaxValue, // no man's brain or senses: the truck is driven from here
                };
                _soldiers.Add(s);
                g.Members.Add(s);
                g.StartStrength = 1;
                g.Center = home;
                _trucks.Add(new Truck { Id = _trucks.Count, Depot = d, Vehicle = s, Group = g, Home = home, NextLook = 0f });
            }
        }
    }

    /// <summary>Could one of this depot's trucks, parked there now, drive fuel to this stranded tank? Then the carrying
    /// parties leave it to the truck.</summary>
    internal bool TruckCanTake(Depot d, Soldier tank)
    {
        foreach (var k in _trucks)
            if (k.Depot == d && k.State == TruckState.AtDepot && k.Vehicle.IsActive && SafeDrop(k, tank.Position)) return true;
        return false;
    }

    /// <summary>Could one of this depot's trucks, parked there now, take a load to this squad (far enough out and safe)?
    /// Then the carrying parties leave it to the truck.</summary>
    internal bool TruckCanTake(Depot d, Group g)
    {
        if (Vector2.Distance(g.Center, d.Position) < Rules.Trucks.MinDistance) return false;
        foreach (var k in _trucks)
            if (k.Depot == d && k.State == TruckState.AtDepot && k.Vehicle.IsActive && SafeDrop(k, g.Center)) return true;
        return false;
    }

    /// <summary>Is a truck already loading for, driving to or unloading at this squad?</summary>
    internal bool TruckServing(Group g)
    {
        foreach (var k in _trucks)
            if (k.Target == g && k.TargetTank == null && k.State is TruckState.Loading or TruckState.Out or TruckState.Unloading) return true;
        return false;
    }

    /// <summary>Every tick: each truck moves on with its job.</summary>
    private void UpdateTrucks()
    {
        foreach (var k in _trucks) UpdateTruck(k);
    }

    private void UpdateTruck(Truck k)
    {
        var tr = Rules.Trucks;
        var t = k.Vehicle;
        if (k.State == TruckState.Wrecked) return;
        if (!t.IsActive) { Wrecked(k); return; }
        k.Group.Center = t.Position;
        switch (k.State)
        {
            case TruckState.AtDepot:
            {
                if (Time < k.NextLook) return;
                k.NextLook = Time + Rules.Supply.CheckInterval;
                if (k.Depot.Lost) { k.Doing = "Its depot has been taken"; return; }
                if (StrandedTankFor(k.Depot, k) is { } dry && SafeDrop(k, dry.Position))
                {
                    k.TargetTank = dry;
                    k.Target = dry.Group;
                }
                else if (TruckJob(k) is { } squad) { k.TargetTank = null; k.Target = squad; }
                else { k.Doing = "Parked at the depot"; return; }
                k.State = TruckState.Loading;
                k.Until = Time + tr.LoadTime;
                k.Doing = k.TargetTank != null ? $"Loading fuel for {k.TargetTank.Label}" : $"Loading up for {k.Target.Name}";
                return;
            }
            case TruckState.Loading:
            {
                if (Time < k.Until) return;
                if (!StillAJob(k)) { k.State = TruckState.AtDepot; k.Target = null; k.TargetTank = null; k.Doing = "Parked at the depot"; return; }
                var v = t.Vehicle!;
                k.Ammo = v.CargoAmmo; k.Stores = v.CargoStores; k.Rations = v.CargoRations; k.Fuel = v.CargoFuel;
                k.State = TruckState.Out;
                var dest = Destination(k);
                if (!SetTankMove(t, dest)) { DriveBack(k, "no way through for a truck"); return; }
                k.Doing = k.TargetTank != null ? $"Driving fuel out to {k.TargetTank.Label}" : $"Driving supplies out to {k.Target!.Name}";
                Note(k.Group, $"{k.Group.Name} sets out for {(k.TargetTank != null ? k.TargetTank.Label : k.Target!.Name)} ({Vector2.Distance(t.Position, dest):0} m) with a full load");
                return;
            }
            case TruckState.Out:
            {
                // The driver keeps his truck out of the fight: the first shot, or the enemy close, and he turns back.
                if (t.UnderFire(Time, tr.TurnBackAfterFire)) { DriveBack(k, "under fire"); return; }
                if (NearestKnownEnemy(t.Side, t.Position) < tr.KeepBack * 0.5f) { DriveBack(k, "enemy close"); return; }
                if (k.TargetTank is { } tank ? !tank.IsActive : k.Target!.CountEffective == 0) { DriveBack(k, "nobody left to take the load"); return; }
                var dest = Destination(k);
                if (Vector2.Distance(t.Position, dest) <= tr.DropRadius)
                {
                    StopMoving(t);
                    Unload(k);
                    k.State = TruckState.Unloading;
                    k.Until = Time + tr.UnloadTime;
                    return;
                }
                if (!t.IsMoving || t.Destination is { } d && Vector2.Distance(d, dest) > 25f)
                    if (!SetTankMove(t, dest)) DriveBack(k, "no way through for a truck");
                return;
            }
            case TruckState.Unloading:
                if (t.UnderFire(Time, tr.TurnBackAfterFire)) { DriveBack(k, "under fire"); return; }
                if (Time < k.Until) return;
                DriveBack(k, null);
                return;
            case TruckState.Back:
                if (Vector2.Distance(t.Position, k.Home) <= 8f)
                {
                    StopMoving(t);
                    k.State = TruckState.AtDepot;
                    k.Target = null;
                    k.TargetTank = null;
                    k.Ammo = k.Stores = k.Rations = k.Fuel = 0f; // what is left goes back into the depot
                    k.Doing = "Parked at the depot";
                    k.NextLook = Time + Rules.Supply.CheckInterval;
                }
                else if (!t.IsMoving && !SetTankMove(t, k.Home)) k.Doing = "Can't find a way back to the depot";
                return;
        }
    }

    /// <summary>Where the truck is driving: the stranded tank, or the squad it is supplying.</summary>
    private static Vector2 Destination(Truck k) => k.TargetTank?.Position ?? k.Target!.Center;

    /// <summary>The squad this truck should drive a load to: the neediest one supplied from its depot that is too far
    /// for the carrying parties to be the best way, is safe to drive to, and nobody else is seeing to.</summary>
    private Group? TruckJob(Truck k)
    {
        var tr = Rules.Trucks;
        Group? best = null;
        float bestNeed = 0f, bestD = float.MaxValue;
        foreach (var g in _groups)
        {
            if (g.Side != k.Depot.Side || !Supplyable(g) || !g.Supplied || g.SupplyDepot != k.Depot || g.CountEffective == 0) continue;
            float d = Vector2.Distance(g.Center, k.Depot.Position);
            if (d < tr.MinDistance) continue;
            float need = Need(g);
            if (need <= 0f) continue;
            if (TruckServing(g) || _parties.Any(o => o.Target == g && o.State is PartyState.Loading or PartyState.Out or PartyState.HandingOver)) continue;
            if (!SafeDrop(k, g.Center)) continue;
            if (need > bestNeed + 0.05f || MathF.Abs(need - bestNeed) <= 0.05f && d < bestD) { best = g; bestNeed = need; bestD = d; }
        }
        return best;
    }

    /// <summary>Safe enough to drive a truck to: the way from the depot isn't cut, and no enemy the side knows of is
    /// within KeepBack of the drop.</summary>
    private bool SafeDrop(Truck k, Vector2 at) =>
        !LineCut(k.Depot.Position, at, k.Depot.Side) && NearestKnownEnemy(k.Depot.Side, at) >= Rules.Trucks.KeepBack;

    private bool StillAJob(Truck k)
    {
        if (k.Depot.Lost) return false;
        if (k.TargetTank is { } tank) return StillStranded(tank, k.Depot) && SafeDrop(k, tank.Position);
        return k.Target is { } g && g.CountEffective > 0 && g.Supplied && Need(g) > 0f && SafeDrop(k, g.Center);
    }

    /// <summary>How far the nearest enemy this side knows of (seen in the last EnemyMemory seconds) is from a spot.</summary>
    internal float NearestKnownEnemy(Side side, Vector2 at)
    {
        float best = float.MaxValue;
        float memory = Rules.Trucks.EnemyMemory;
        foreach (var g in _groups)
        {
            if (g.Side != side) continue;
            foreach (var c in g.Knowledge.Contacts)
            {
                if (Time - c.LastSeen > memory) continue;
                float d = Vector2.DistanceSquared(c.LastPosition, at);
                if (d < best) best = d;
            }
        }
        return best == float.MaxValue ? best : MathF.Sqrt(best);
    }

    /// <summary>At the drop: fuel into the stranded tank (and any other stranded tank of the side close by), then the
    /// ammunition, building supplies and rations to the squad and any others near.</summary>
    private void Unload(Truck k)
    {
        var at = k.Vehicle.Position;
        var parts = new List<string>();
        foreach (var t in _soldiers)
        {
            if (k.Fuel <= 0f || t.Side != k.Depot.Side || !Stranded(t) || Vector2.Distance(t.Position, at) > Rules.Supply.DropRadius) continue;
            float give = MathF.Min(k.Fuel, t.Vehicle!.FuelRange);
            Refuel(t, give, k.Group.Name);
            k.Fuel -= give;
            parts.Add($"fuel for {t.Label}");
        }
        var target = k.Target!;
        if (k.TargetTank == null || Supplyable(target))
        {
            float ammo = k.Ammo, stores = k.Stores, rations = k.Rations;
            var (mags, fed) = HandOverLoad(target, at, k.Depot.Side, ref ammo, ref stores, ref rations);
            k.Ammo = ammo; k.Stores = stores; k.Rations = rations;
            if (fed.Count > 0) parts.Add($"{(mags > 0 ? $"{mags} magazines and belts, " : "")}stores and rations for {string.Join(", ", fed)}");
        }
        k.Trips++;
        k.Doing = $"Unloading for {(k.TargetTank != null ? k.TargetTank.Label : target.Name)}";
        Note(k.Group, parts.Count == 0 ? $"{k.Group.Name} reaches {target.Name}, which needs nothing now"
            : $"{k.Group.Name} unloads {string.Join("; ", parts)}");
    }

    private void DriveBack(Truck k, string? why)
    {
        if (why != null) Note(k.Group, $"{k.Group.Name} turns back ({why})", LogKind.Key);
        k.State = TruckState.Back;
        k.Doing = why == null ? "Driving back to the depot" : $"Turned back: {why}";
        if (!SetTankMove(k.Vehicle, k.Home)) k.Doing = "Can't find a way back to the depot";
    }

    private void Wrecked(Truck k)
    {
        k.State = TruckState.Wrecked;
        k.Doing = "Wrecked";
        k.Ammo = k.Stores = k.Rations = k.Fuel = 0f;
        k.Target = null;
        k.TargetTank = null;
    }

    /// <summary>A hit on a truck (from ApplyHit). A bullet may wreck it (WreckChance); a grenade, a shell or tank fire
    /// always does. Either way the driver knows he is being shot at.</summary>
    private void TruckHit(Soldier t, Soldier shooter, bool heavy)
    {
        t.LastShotAtTime = Time;
        t.LastShotFrom = shooter.Position;
        shooter.Hits++;
        if (!heavy && !Rng.Chance(t.Vehicle!.WreckChance))
        {
            Note(t, $"hit by {shooter.Label} at {Vector2.Distance(t.Position, shooter.Position):0} m, still running");
            return;
        }
        var k = TruckOf(t);
        bool loaded = k is { } && (k.Ammo > 0f || k.Fuel > 0f || k.Stores > 0f);
        t.Status = SoldierStatus.Dead;
        t.Thought = "Wrecked";
        StopMoving(t);
        Note(t, $"{t.Group.Name} wrecked by {shooter.Label} at {Vector2.Distance(t.Position, shooter.Position):0} m{(loaded ? ", its load lost" : "")}", LogKind.Casualty);
        _casualties.Add(new CasualtyEvent(t.Id, shooter.Id, true));
        _knowledge[(int)shooter.Side].Forget(t.Id);
        foreach (var g in _groups) if (g.Side == shooter.Side) g.Knowledge.Forget(t.Id);
        if (k != null) Wrecked(k);
    }

    /// <summary>For tests: a hit lands on <paramref name="t"/> from <paramref name="shooter"/>.</summary>
    internal void HitForTest(Soldier t, Soldier shooter, bool grenade) => ApplyHit(t, shooter, grenade);
}
