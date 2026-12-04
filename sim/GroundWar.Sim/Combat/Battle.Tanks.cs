using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>Tanks: spawning, driving, the main gun, and what happens when one is hit.</summary>
public sealed partial class Battle
{
    private void AddVehicle(Group group, VehicleDef v, Vector2 center, Vector2 size)
    {
        if (!Data.Weapons.TryGetValue(v.MachineGun, out var mg))
            throw new InvalidDataException($"Vehicle '{v.Id}' uses unknown weapon '{v.MachineGun}'");
        if (!Data.Weapons.TryGetValue(v.MainGun, out var gun))
            throw new InvalidDataException($"Vehicle '{v.Id}' uses unknown weapon '{v.MainGun}'");
        Vector2 pos = center + new Vector2(Rng.Range(-0.5f, 0.5f) * size.X, Rng.Range(-0.5f, 0.5f) * size.Y);
        pos = Map.TankNav.NearestWalkable(Map.Clamp(pos, 4f), 15f);
        var s = new Soldier
        {
            Id = _soldiers.Count,
            Side = group.Side,
            Group = group,
            Weapon = mg,
            MainGun = gun,
            Vehicle = v,
            Skill = Rng.Range(Rules.Soldier.SkillMin, Rules.Soldier.SkillMax),
            Bravery = 100f,
            Nerve = 100f,
            Position = pos,
            Facing = group.Facing,
            TurretFacing = group.Facing,
            Magazine = mg.MagazineSize,
            SpareMagazines = mg.Magazines,
            MainGunAmmo = gun.Magazines,
            NextThink = Rng.Range(0f, Rules.Ai.ThinkInterval),
            NextPerceive = Rng.Range(0f, Rules.Perception.Interval),
            FireTimer = Rng.Range(0f, mg.FireInterval),
            MainGunTimer = Rng.Range(1f, gun.FireInterval),
            ApAmmo = v.MainGunAp != "" ? v.ApRounds : 0,
        };
        _soldiers.Add(s);
        group.Members.Add(s);
        AddCrew(s, v);
        s.Fuel = v.FuelRange; // made infinite again at the start if its side has no depot (vehicle-supply.md)
        // The crew's nerve is the tank's (crew-nerve.md): the average bravery of the men inside, plus the confidence
        // the armour round them gives (Core AI Spec, Agreed 30 Nov 2026: braver in a tank, not out of it). The men
        // keep their own infantry bravery, which is what they have once they get out.
        if (s.Crew.Count > 0 && Rules.CrewRisk.Enabled)
        {
            s.Bravery = MathF.Min(100f, s.Crew.Average(m => m.Bravery) + Rules.CrewRisk.InsideArmour);
            s.Nerve = s.Bravery;
        }
    }

    /// <summary>Is this tank hull-down to a gun at <paramref name="from"/> (docs/systems/hull-down.md)?</summary>
    internal bool IsHullDown(Soldier tank, Vector2 from) =>
        Rules.HullDown.Enabled && tank.IsTank && Map.HullDown(tank.Position, from, Rules.HullDown.HullHeight);

    /// <summary>The armour-piercing round for a tank's main gun, if it carries any.</summary>
    private WeaponDef? ApGun(Soldier t) => t.Vehicle!.MainGunAp != "" && Data.Weapons.TryGetValue(t.Vehicle.MainGunAp, out var w) ? w : null;

    /// <summary>Send a tank along a path it fits through.</summary>
    internal bool SetTankMove(Soldier t, Vector2 destination, bool reverse = false)
    {
        if (t.Immobilised || DriveFactor(t) <= 0f) return false;
        t.Reversing = reverse;
        // No way was found from this very spot to that very place last time, and the map hasn't changed: there still
        // isn't one. A stuck tank asks every time it thinks (docs/systems/performance.md, speed-up 5).
        if (t.NoWayFrom == t.Position && t.NoWayTo == destination) return false;
        var goal = Map.TankNav.NearestWalkable(destination, 15f);
        // A long drive goes by road when that is quicker (roads-for-vehicles.md); otherwise straight there.
        var path = DrivingRoute(t.Position, goal) is { } via ? RoadTankPath(t.Position, goal, via) : null;
        path ??= Map.TankNav.FindPath(t.Position, goal) ?? LongTankPath(t.Position, goal);
        if (path == null || path.Count == 0) { t.NoWayFrom = t.Position; t.NoWayTo = destination; return false; }
        t.Path = path;
        t.PathIndex = 0;
        t.MoveMode = MoveMode.Walk;
        t.Destination = path[^1];
        return true;
    }

    private Map.Bake.SquadRouter? _tankRouter;

    /// <summary>A long drive, such as back to a depot far behind (docs/systems/vehicle-supply.md). The search on the 1 m
    /// grid gives up after so much searching, a few hundred metres round a walled yard or a wood, so when it fails on a
    /// long drive the way is planned on the map bake's 64 m sectors first and found on the 1 m grid one short leg at a
    /// time. A leg that can't be driven (a waypoint in a wood a tank can't enter) is skipped; the last one can't be.</summary>
    private List<Vector2>? LongTankPath(Vector2 from, Vector2 to)
    {
        if (Vector2.Distance(from, to) < Rules.Routes.PlanBeyond) return null;
        _tankRouter ??= new Map.Bake.SquadRouter(Bake); // its own router: the squads' queue may be part way through a search
        var route = _tankRouter.FindRoute(from, to);
        if (route == null) return null;
        var path = new List<Vector2>();
        var at = from;
        var points = route.Waypoints.Append(to).ToList();
        for (int i = 0; i < points.Count; i++)
        {
            if (Vector2.Distance(at, points[i]) < 1f) continue;
            var leg = Map.TankNav.FindPath(at, points[i]);
            if (leg == null || leg.Count == 0)
            {
                if (i == points.Count - 1) return null;
                continue;
            }
            path.AddRange(leg);
            at = leg[^1];
        }
        return path.Count > 0 ? path : null;
    }

    /// <summary>A tank turns its hull towards the next waypoint and only drives once it is nearly lined up.</summary>
    private void MoveTank(Soldier t)
    {
        var v = t.Vehicle!;
        BurnFuel(t, Rules.VehicleSupply.IdleBurn * Dt); // the engine runs whether it moves or not
        if (t.Path == null || t.MoveMode == MoveMode.None) return;
        if (t.Immobilised || Time < t.HaltUntil) return;
        var target = t.Path[t.PathIndex];
        var delta = target - t.Position;
        float dist = delta.Length();
        if (dist < 0.5f)
        {
            t.PathIndex++;
            if (t.PathIndex >= t.Path.Count) StopMoving(t);
            return;
        }
        var want = delta / dist;
        // Reversing (backing out of a threat's sight, crew-nerve.md): the hull points away from the way it goes.
        var hullWant = t.Reversing ? -want : want;
        t.Facing = TurnTowards(t.Facing, hullWant, v.TurnRate * Dt);
        float align = Vector2.Dot(t.Facing, hullWant);
        if (align < 0.85f) return; // turning on the spot
        float drive = DriveFactor(t); // the driver, or the bow gunner in his seat
        if (drive <= 0f) return;
        float speed = v.Speed * drive * (Map.InCrater(t.Position) ? 0.6f : 1f) * Map.VehicleSpeedFactor(t.Position, want)
                      * (t.Reversing ? Rules.CrewRisk.ReverseSpeed : 1f);
        float step = MathF.Min(speed * Dt, dist);
        t.Position += want * step;
        BurnFuel(t, step);
    }

    internal static Vector2 TurnTowards(Vector2 from, Vector2 to, float maxDegrees)
    {
        float a = MathF.Atan2(from.Y, from.X), b = MathF.Atan2(to.Y, to.X);
        float diff = b - a;
        while (diff > MathF.PI) diff -= 2 * MathF.PI;
        while (diff < -MathF.PI) diff += 2 * MathF.PI;
        float max = maxDegrees * MathF.PI / 180f;
        diff = Math.Clamp(diff, -max, max);
        return new Vector2(MathF.Cos(a + diff), MathF.Sin(a + diff));
    }

    /// <summary>Turn the turret onto the gun's target and fire when it is lined up and loaded.
    /// The tank stops for a few seconds to fire: shooting on the move would miss.</summary>
    private void UpdateMainGun(Soldier t)
    {
        var gun = t.MainGun!;
        t.MainGunTimer -= Dt;
        Vector2? aim = null;
        if (t.GunTarget != null)
        {
            if (!t.GunTarget.IsActive || !t.VisibleEnemies.Contains(t.GunTarget)) t.GunTarget = null;
            else aim = t.GunTarget.Position;
        }
        aim ??= t.GunAim;
        if (aim == null) { t.TurretFacing = TurnTowards(t.TurretFacing, t.Facing, t.Vehicle!.TurretTurnRate * Dt); return; }
        var dir = Geo.SafeNormalize(aim.Value - t.Position, t.TurretFacing);
        t.TurretFacing = TurnTowards(t.TurretFacing, dir, t.Vehicle!.TurretTurnRate * Dt);
        // Armour-piercing for an enemy tank (while it lasts), high explosive for everything else.
        var ap = t.GunTarget?.IsTank == true && t.ApAmmo > 0 ? ApGun(t) : null;
        var round = ap ?? gun;
        var (crewAim, crewLoad) = GunCrew(t);
        if (crewAim <= 0f) return; // nobody left to work the gun
        if (Vector2.Dot(t.TurretFacing, dir) < 0.995f || t.MainGunTimer > 0f || (ap == null && t.MainGunAmmo <= 0)) return;
        if (Vector2.Distance(t.Position, aim.Value) > round.Range) return;
        if (t.GunTarget == null && FriendNear(t, aim.Value, gun.BlastRadius + 4f)) return;
        if (t.BackingOff && t.IsMoving) return; // backing out of sight: no halting to fire
        if (t.IsMoving && !t.Immobilised && Time >= t.HaltUntil)
        {
            // Short halt: stop, then fire next time round.
            t.HaltUntil = Time + 4f;
            if (t.MainGunTimer < 1f) t.MainGunTimer = 1f;
            return;
        }
        FireShell(t, t.GunTarget, aim.Value, round, crewAim);
        if (ap != null) t.ApAmmo--; else t.MainGunAmmo--;
        // A gun short of its loader (or gunner) is slower to load.
        t.MainGunTimer = (round.FireInterval + round.FireIntervalJitter * Rng.Range(-1f, 1f)) * crewLoad;
        t.HaltUntil = MathF.Max(t.HaltUntil, Time + 1.5f);
    }

    /// <summary>A high-explosive shell. It lands on the aim point or somewhere around it, then blasts
    /// everyone close by (cover between the burst and a man protects him). A direct hit on a tank tests its armour.</summary>
    private void FireShell(Soldier t, Soldier? target, Vector2 aim, WeaponDef gun, float crewAim)
    {
        t.ShotsFired++;
        t.LastFiredTime = Time;
        Expose(t, gun.Signature, gun.MarkedTime);
        float d = Vector2.Distance(t.Position, aim);
        float p = gun.HitChanceAt(d) * t.Skill * crewAim;
        if (target?.IsTank == true)
        {
            p *= target.Vehicle!.SizeHitMultiplier * 0.5f;
            if (IsHullDown(target, t.Position)) p *= Rules.HullDown.HitFactor; // only the turret shows
        }
        bool onTarget = Rng.Chance(MathF.Min(p, 0.95f));
        var dir = Geo.SafeNormalize(aim - t.Position, Vector2.UnitX);
        // Even a good shot lands a little short or to one side of a man (a wall in front of him catches it).
        var impact = target?.IsTank == true ? aim : aim - dir * Rng.Range(0.5f, 3f) + Geo.Perp(dir) * (Rng.Gaussian() * 1.2f);
        if (!onTarget)
        {
            float spread = gun.Spread * MathF.Max(0.5f, d / 100f);
            impact = aim + Geo.Perp(dir) * (Rng.Gaussian() * spread * 0.6f) + dir * (Rng.Gaussian() * spread);
        }
        impact = Map.Clamp(impact, 0.5f);
        bool directTankHit = onTarget && target?.IsTank == true;
        _shots.Add(new ShotEvent(t.Id, t.Position, impact, directTankHit, false, true));
        if (FirstShotTime < 0f) FirstShot(t);

        if (directTankHit) ArmourHit(target!, t, gun);
        if (gun.IsShell) Blast(t, impact, gun); // an armour-piercing shot has no burst

        // The flash and bang give the tank away to everyone near the burst.
        foreach (var u in Hash.Near(Enemy(t.Side), impact, gun.SuppressionRadius))
        {
            Report(u.Group, t, t.Position, 1f);
            break;
        }
    }

    private void Blast(Soldier shooter, Vector2 at, WeaponDef gun)
    {
        CutLinesNear(at);
        var mr = Rules.Morale;
        float r = gun.BlastRadius;
        // Friends too: a shell doesn't care whose men are near it.
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            _blastScratch.Clear();
            _blastScratch.AddRange(Hash.Near(side, at, gun.SuppressionRadius));
            foreach (var u in _blastScratch)
            {
                if (!u.IsActive || u.IsTank) continue;
                float dist = Vector2.Distance(u.Position, at);
                if (dist >= gun.SuppressionRadius) continue;
                float prot = Map.ProtectionAt(u.Position, at);
                if (Map.InCrater(u.Position) && Map.InCrater(at) && Vector2.Distance(u.Position, at) < 3f) prot = 0f;
                if (dist < r)
                {
                    float k = 1f - dist / r;
                    // Most of a burst's fragments fly up and out: lying flat or behind a wall saves most men.
                    float pHit = 0.6f * k * k * (u.Stance == Stance.Prone ? 0.5f : 1f) * (1f - prot);
                    if (Rng.Chance(pHit)) { ApplyHit(u, shooter, gun.IsGrenade); continue; }
                }
                float fear = gun.Suppression * (1f - dist / gun.SuppressionRadius) * (1f - Rules.Combat.CoverSuppressionShield * prot);
                if (u.Side != shooter.Side) AddSuppression(u, fear, shooter);
                else { u.Suppression = MathF.Min(mr.SuppressionMax, u.Suppression + fear); u.LastSuppressedTime = Time; }
            }
        }
    }
    private readonly List<Soldier> _blastScratch = new();

    /// <summary>Which armour a shot from <paramref name="from"/> meets: front, side or rear.</summary>
    internal static float ArmourFacing(Soldier tank, Vector2 from)
    {
        var v = tank.Vehicle!;
        var toShooter = Geo.SafeNormalize(from - tank.Position, tank.Facing);
        float c = Vector2.Dot(toShooter, tank.Facing);
        return c > 0.5f ? v.ArmourFront : c < -0.5f ? v.ArmourRear : v.ArmourSide;
    }

    /// <summary>A round that can hurt armour has hit a tank. Through the armour: knocked out, tracks broken,
    /// or the crew shaken. Bounced off: maybe a broken track.</summary>
    private void ArmourHit(Soldier tank, Soldier shooter, WeaponDef weapon)
    {
        var v = tank.Vehicle!;
        // Hull-down, only the front of the turret shows (counted as the front armour), and the tracks are hidden.
        bool hullDown = IsHullDown(tank, shooter.Position);
        float armour = hullDown ? v.ArmourFront : ArmourFacing(tank, shooter.Position);
        string side = hullDown ? "turret front, hull-down" : armour == v.ArmourFront ? "front" : armour == v.ArmourRear ? "rear" : "side";
        shooter.Hits++;
        if (weapon.PenetrationAt(Vector2.Distance(tank.Position, shooter.Position)) > armour)
        {
            float roll = Rng.NextFloat();
            if (roll < v.KnockOutChance)
            {
                Note(tank, $"knocked out by {shooter.Label} at {Vector2.Distance(tank.Position, shooter.Position):0} m (hit in the {side})", LogKind.Casualty);
                tank.Status = SoldierStatus.Dead;
                tank.Thought = "Knocked out";
                StopMoving(tank);
                _casualties.Add(new CasualtyEvent(tank.Id, shooter.Id, true));
                _knowledge[(int)shooter.Side].Forget(tank.Id);
                foreach (var g in _groups) if (g.Side == shooter.Side) g.Knowledge.Forget(tank.Id);
                // Seeing your tank brew up is a blow; seeing theirs is a lift.
                foreach (var f in Hash.Near(tank.Side, tank.Position, 60f)) if (f.IsActive) f.Nerve -= Rules.Morale.FriendKilled;
                foreach (var f in Hash.Near(shooter.Side, tank.Position, 150f)) if (f.IsActive) f.Nerve = MathF.Min(f.Bravery, f.Nerve + 10f);
                BailOut(tank, brewedUp: true);
            }
            else if (roll < v.KnockOutChance + v.ImmobiliseChance && !tank.Immobilised)
            {
                CrewShaken(tank, shooter, penetrated: true);
                ImmobiliseHit(tank, shooter, side);
            }
            else if (tank.Crew.Count > 0)
            {
                CrewShaken(tank, shooter, penetrated: true);
                Note(tank, $"hit by {shooter.Label}, through the armour into the crew (hit in the {side})", LogKind.Casualty);
                tank.MainGunTimer += 4f; // the shock of it
                HitCrew(tank, shooter, Rng.Chance(0.35f) ? 2 : 1);
            }
            else
            {
                CrewShaken(tank, shooter, penetrated: true);
                Note(tank, $"hit by {shooter.Label}: crew wounded, gun slowed (hit in the {side})", LogKind.Casualty);
                tank.Skill *= 0.8f;
                tank.MainGunTimer += 6f;
            }
        }
        else
        {
            CrewShaken(tank, shooter, penetrated: false);
            if (!hullDown && Rng.Chance(weapon.TrackBreakChance > 0f ? weapon.TrackBreakChance : v.TrackHitChance) && !tank.Immobilised)
            {
                Note(tank, $"track broken by {shooter.Label}", LogKind.Casualty);
                tank.Immobilised = true;
                StopMoving(tank);
            }
        }
    }

    private void ImmobiliseHit(Soldier tank, Soldier shooter, string side)
    {
        Note(tank, $"immobilised by {shooter.Label} (hit in the {side})", LogKind.Casualty);
        tank.Immobilised = true;
        StopMoving(tank);
        if (Rng.Chance(0.5f)) HitCrew(tank, shooter, 1);
    }

    /// <summary>An anti-tank round has hit the tank: through the armour or bounced off. The crew remember it (danger)
    /// and lose nerve, more if nobody had seen the gun that fired (crew-nerve.md).</summary>
    private void CrewShaken(Soldier tank, Soldier shooter, bool penetrated)
    {
        var cr = Rules.CrewRisk;
        if (!cr.Enabled || !tank.IsActive) return;
        bool surprise = tank.Group.Knowledge.Get(shooter.Id) == null;
        float k = surprise ? cr.SurpriseFactor : 1f;
        if (penetrated) { tank.LastPenetrated = Time; tank.PenetratedBySurprise = surprise; tank.Nerve -= cr.PenetratedNerve * k; }
        else { tank.LastStruck = Time; tank.StruckBySurprise = surprise; tank.Nerve -= cr.StruckNerve * k; }
        tank.Nerve = MathF.Max(0f, tank.Nerve);
        // The crew now know where that came from.
        Report(tank.Group, shooter, shooter.Position, 1f);
    }
}
