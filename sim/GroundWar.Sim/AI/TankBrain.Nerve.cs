using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Crew nerve (Core AI Spec "Vehicles"; docs/systems/crew-nerve.md). The soldier's rule, read through the crew:
/// staying alive is the baseline. Every think the tank commander weighs the danger the tank is in, counting only
/// what can get through its armour, against the crew's tolerance (their nerve, less the men lost inside, more with
/// the platoon leader near). Past it, the crew stop following orders and back out of the threat's sight, front armour
/// kept towards it. Once the danger has dropped they carry on with the order from where they are.
/// </summary>
public sealed partial class TankBrain
{
    private readonly List<(float Danger, Vector2 At)> _threats = new();

    /// <summary>Work out danger and tolerance, and decide whether the crew back off. True while they are backing off.</summary>
    internal bool CrewNerve(Soldier t)
    {
        var cr = _b.Rules.CrewRisk;
        if (!cr.Enabled || t.Crew.Count == 0) { t.BackingOff = false; return false; }
        var g = t.Group;
        float now = _b.Time;

        // Nerve comes back only once nothing has hit the tank for a while.
        if (now - MathF.Max(t.LastPenetrated, t.LastStruck) > cr.QuietTime)
            t.Nerve += cr.RecoverPerSecond * _b.Rules.Ai.ThinkInterval;
        t.Nerve = Math.Clamp(t.Nerve, 0f, t.Bravery);

        // Tolerance: the crew's nerve, less the men lost inside, more with the platoon leader close by.
        float tolerance = t.Nerve - cr.CrewLosses * Battle.CrewLost(t) / t.Crew.Count;
        if (g.Leader is { } lead && lead != t && lead.IsActive &&
            Vector2.DistanceSquared(lead.Position, t.Position) < cr.LeaderRadius * cr.LeaderRadius)
            tolerance += cr.LeaderNearby;

        // Danger: recent hits, then every known gun that can get through the armour facing it.
        float danger = Fade(now - t.LastPenetrated, cr.PenetratedTime) * cr.PenetratedDanger * (t.PenetratedBySurprise ? cr.SurpriseFactor : 1f)
                     + Fade(now - t.LastStruck, cr.StruckTime) * cr.StruckDanger * (t.StruckBySurprise ? cr.SurpriseFactor : 1f);
        Threats(t, cr);
        _threats.Sort((a, b) => b.Danger.CompareTo(a.Danger));
        for (int i = 0; i < _threats.Count; i++) danger += _threats[i].Danger * (i == 0 ? 1f : cr.ExtraThreatShare);
        float nearestInfantry = NearestEnemyInfantry(g, t.Position);
        bool support = FriendlyInfantryNear(t, InfantrySupportRadius);
        if (nearestInfantry < t.Vehicle!.StandOff && !support) danger += cr.HunterDanger;
        if (Alone(t, cr.AloneRadius)) danger += cr.AloneDanger;
        t.CrewDanger = danger;
        t.CrewTolerance = tolerance;

        if (!t.BackingOff && danger > tolerance && !t.Immobilised && Battle.DriveFactor(t) > 0f)
        {
            t.BackingOff = true;
            t.BackOffSince = now;
            t.BackOffSpot = null;
            _b.Note(g, $"{t.Label}: crew backing out of sight (danger {danger:0} > nerve {tolerance:0})");
        }
        else if (t.BackingOff && (danger < tolerance * cr.ResumeRatio && now - t.BackOffSince > cr.MinBackOffTime
                                  || t.Immobilised || Battle.DriveFactor(t) <= 0f))
        {
            t.BackingOff = false;
            t.BackOffSpot = null;
            if (t.IsMoving && t.Reversing) _b.StopMoving(t);
            t.Reversing = false;
            _b.Note(g, $"{t.Label}: crew steadier, carrying on");
        }
        return t.BackingOff;
    }

    /// <summary>Hull-down to a threat, the crew feel safer from it (spec: being unseen eases danger).</summary>
    private float Unseen(Soldier t, Vector2 from) => _b.IsHullDown(t, from) ? _b.Rules.HullDown.DangerFactor : 1f;

    private static float Fade(float since, float over) => since < over ? 1f - since / over : 0f;

    /// <summary>Every enemy the platoon knows of that can get through the armour this tank shows it.</summary>
    private void Threats(Soldier t, Data.CrewRiskRules cr)
    {
        _threats.Clear();
        foreach (var c in t.Group.Knowledge.Contacts)
        {
            if (_b.Time - c.LastSeen > cr.ThreatMemory) continue;
            var e = _b.GetSoldier(c.EnemyId);
            if (e == null || !e.IsActive) continue;
            float d = Vector2.Distance(c.LastPosition, t.Position);
            float armour = Battle.ArmourFacing(t, c.LastPosition);
            if (e.IsTank)
            {
                var gun = e.ApAmmo > 0 && e.Vehicle!.MainGunAp != "" && _b.Data.Weapons.TryGetValue(e.Vehicle.MainGunAp, out var ap) ? ap : e.MainGun;
                if (gun == null || d > gun.Range || gun.PenetrationAt(d) <= armour) continue;
                _threats.Add((cr.GunThreat * (1f - 0.5f * d / gun.Range) * Unseen(t, c.LastPosition), c.LastPosition));
            }
            else if (e.Weapon.CanHurtArmour && d < e.Weapon.Range + cr.CloseAtMargin && e.Weapon.PenetrationAt(MathF.Min(d, e.Weapon.Range)) > armour)
                _threats.Add((cr.CloseAtThreat * Unseen(t, c.LastPosition), c.LastPosition));
        }
    }

    private bool Alone(Soldier t, float radius)
    {
        foreach (var f in _b.Hash.Near(t.Side, t.Position, radius))
            if (f != t && f.IsActive && f.CrewOf == null) return false;
        return true;
    }

    /// <summary>Back out of sight: reverse (front kept to the threat) to the nearest spot within reach that none of
    /// the known threats can see; failing that, back to our own infantry behind; failing that, straight back.</summary>
    private void BackOff(Soldier t)
    {
        var g = t.Group;
        var cr = _b.Rules.CrewRisk;
        // Where the danger comes from: the worst threat, else the way the platoon faces.
        Vector2 from = _threats.Count > 0 ? _threats[0].At : t.Position + g.Facing * 100f;
        var away = Geo.SafeNormalize(t.Position - from, -g.Facing);
        if (t.BackOffSpot is { } spot && Vector2.Distance(t.Position, spot) < 4f)
        {
            // There. Still seen? Look again (a new threat may have shown up); otherwise sit tight.
            if (_threats.Count > 0 && Seen(spot)) t.BackOffSpot = null;
            else { g.Status = "Backed off out of sight, waiting for the crew to steady"; return; }
        }
        if (t.BackOffSpot == null)
        {
            t.BackOffSpot = HiddenSpot(t, away, cr) ?? InfantryBehind(t, from) ??
                            _b.Map.TankNav.NearestWalkable(_b.Map.Clamp(t.Position + away * (cr.BackOffMax * 0.5f), 6f), 15f);
            // Reverse while the threat is in front; a tank already showing it its back just drives away.
            bool reverse = Vector2.Dot(t.Facing, -away) > -0.2f;
            if (!_b.SetTankMove(t, t.BackOffSpot.Value, reverse)) t.BackOffSpot = null;
            t.HaltUntil = 0f;
        }
        else if (!t.IsMoving && _b.Time >= t.HaltUntil)
            _b.SetTankMove(t, t.BackOffSpot.Value, Vector2.Dot(t.Facing, -away) > -0.2f);
        g.Status = $"Crew backing out of sight (danger {t.CrewDanger:0} > nerve {t.CrewTolerance:0})";
    }

    private bool Seen(Vector2 p)
    {
        foreach (var (_, at) in _threats) if (!_b.Map.SightBlocked(at, p)) return true;
        return false;
    }

    private Vector2? HiddenSpot(Soldier t, Vector2 away, Data.CrewRiskRules cr)
    {
        if (_threats.Count == 0) return null;
        var perp = Geo.Perp(away);
        for (float d = cr.BackOffMin; d <= cr.BackOffMax; d += 15f)
            foreach (float side in Sides)
            {
                var dir = Geo.SafeNormalize(away + perp * side, away);
                var p = _b.Map.TankNav.NearestWalkable(_b.Map.Clamp(t.Position + dir * d, 6f), 10f);
                if (Vector2.Distance(p, t.Position) < cr.BackOffMin * 0.5f) continue;
                if (!Seen(p)) return p;
            }
        return null;
    }
    private static readonly float[] Sides = { 0f, 0.45f, -0.45f, 1f, -1f };

    /// <summary>Our own infantry further from the threat than we are, within 150 m: pull back next to them.</summary>
    private Vector2? InfantryBehind(Soldier t, Vector2 from)
    {
        float mine = Vector2.Distance(t.Position, from);
        Soldier? best = null;
        float bd = float.MaxValue;
        foreach (var f in _b.Hash.Near(t.Side, t.Position, 150f))
        {
            if (f.IsTank || f.CrewOf != null || !f.IsEffective) continue;
            if (Vector2.Distance(f.Position, from) < mine + 15f) continue;
            float d = Vector2.Distance(f.Position, t.Position);
            if (d < bd) { bd = d; best = f; }
        }
        return best == null ? null : _b.Map.TankNav.NearestWalkable(_b.Map.Clamp(best.Position, 6f), 15f);
    }
}
