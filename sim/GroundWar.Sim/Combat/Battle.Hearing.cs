using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>Hearing (gunfire and movement give a rough position) and fire discipline (ambushes, rules of engagement,
/// saving the last rounds). See docs/systems/hearing-and-holding-fire.md.</summary>
public sealed partial class Battle
{
    /// <summary>A shot rings out. Every enemy squad within earshot learns roughly where it came from: a guess that is
    /// further off the further away they are. Never a sighting, and it never replaces one.</summary>
    internal void HearShot(Soldier shooter)
    {
        var hr = Rules.Hearing;
        if (Time - shooter.LastHeardTime < hr.ShotInterval) return;
        shooter.LastHeardTime = Time;
        var w = shooter.Weapon;
        float range = w.IsMachineGun ? hr.MachineGunRange : (w.Backblast || w.CanHurtArmour) ? hr.HeavyRange : hr.RifleRange;
        var enemy = Enemy(shooter.Side);
        foreach (var g in _groups)
        {
            if (g.Side != enemy || g.HasBroken) continue;
            float d = Vector2.Distance(g.Center, shooter.Position);
            if (d > range || g.CountEffective == 0) continue;
            Heard(g, shooter, d);
        }
    }

    /// <summary>A man running close by, or a tank on the move, can be heard even when he can't be seen.</summary>
    internal void HearMovement(Soldier listener, Soldier e, float distance)
    {
        var hr = Rules.Hearing;
        if (!e.IsMoving) return;
        bool loud = e.IsTank ? distance <= hr.TankRange : e.MoveMode == MoveMode.Run && distance <= hr.RunningRange;
        if (loud) Heard(listener.Group, e, distance);
    }

    private void Heard(Group g, Soldier source, float distance)
    {
        var hr = Rules.Hearing;
        var known = g.Knowledge.Get(source.Id);
        // Already watching him: hearing adds nothing.
        if (known != null && known.Confidence >= 0.9f && Time - known.LastSeen < 3f) return;
        float err = hr.ErrorBase + hr.ErrorPerMetre * distance;
        var guess = Map.Clamp(source.Position + new Vector2(Rng.Gaussian(), Rng.Gaussian()) * err, 1f);
        Report(g, source, guess, hr.Confidence);
        Alarm(g); // a shot or a running man nearby: the squad pays full attention
    }

    // ---------------------------------------------------------------- fire discipline

    /// <summary>Should this squad hold its fire right now? Rules of engagement on its order first; then the
    /// spec's ambush Default: a hidden squad holding ground, not yet spotted, waits for the enemy to come close.</summary>
    private void UpdateFireDiscipline(Group g)
    {
        var fd = Rules.FireDiscipline;
        if (g.IsVehicles || g.HasBroken || g.CountEffective == 0) { g.HoldingFire = false; return; }

        float lastShotAt = -999f, nearestSeen = float.MaxValue;
        foreach (var m in g.Members)
        {
            if (!m.IsEffective) continue;
            lastShotAt = MathF.Max(lastShotAt, m.LastShotAtTime);
            foreach (var e in m.VisibleEnemies)
                nearestSeen = MathF.Min(nearestSeen, Vector2.Distance(e.Position, m.Position));
        }
        bool shotAtRecently(float window) => Time - lastShotAt < window;

        switch (g.FireRule)
        {
            case FireRule.HoldFire:
                g.HoldingFire = nearestSeen > fd.SelfDefenceRange;
                g.HoldFireReason = "Holding fire: under orders not to shoot";
                return;
            case FireRule.ReturnFire:
                g.HoldingFire = !shotAtRecently(fd.ReturnFireWindow) && nearestSeen > fd.SelfDefenceRange;
                g.HoldFireReason = "Holding fire: will only return fire";
                return;
        }

        // Fire at will: the ambush. Only a squad holding ground, hidden, and not yet seen by the enemy.
        bool spotted = Spotted(g, fd.SpottedWindow);
        bool newLosses = g.LossShare > g.FireCheckLoss + 0.001f;
        g.FireCheckLoss = g.LossShare;
        if (g.AmbushSprung)
        {
            // Once it has opened up it keeps firing until things have been quiet a good while.
            if (!spotted && !shotAtRecently(fd.ResetQuietTime) && Time - LastFiredBy(g) > fd.ResetQuietTime) g.AmbushSprung = false;
            g.HoldingFire = false;
            return;
        }
        bool ambush = g.Order == GroupOrder.Hold && g.Tactic == Tactic.Defend && !g.IsCompanyHq && !g.IsHqStaff && Concealed(g);
        if (!ambush) { g.HoldingFire = false; return; }
        // Let them walk into the killing ground: open up at point blank, or once they are in range and are past their
        // closest point (getting further away) or have halted there a few seconds.
        bool receding = false;
        if (Time - g.AmbushLastCheck >= 1f)
        {
            bool closing = nearestSeen < g.AmbushLastNearest - 0.5f;
            receding = nearestSeen < float.MaxValue && nearestSeen > g.AmbushLastNearest + 0.5f;
            if (closing || nearestSeen == float.MaxValue) g.AmbushStallSince = -1f;
            else if (g.AmbushStallSince < 0f) g.AmbushStallSince = Time;
            g.AmbushLastNearest = nearestSeen; g.AmbushLastCheck = Time;
        }
        bool stalled = g.AmbushStallSince >= 0f && Time - g.AmbushStallSince >= fd.AmbushStallTime;
        bool inKillingGround = nearestSeen <= fd.AmbushPointBlank || (nearestSeen <= fd.AmbushOpenRange && (receding || stalled));
        if (spotted || shotAtRecently(Rules.Ai.UnderFireWindow) || inKillingGround || newLosses)
        {
            if (g.HoldingFire) Note(g, $"{g.Name}: opens fire{(inKillingGround ? $" at {nearestSeen:0} m" : spotted ? " (spotted)" : newLosses ? " (lost a man)" : " (fired on)")}", LogKind.Key);
            g.AmbushSprung = true;
            g.HoldingFire = false;
            return;
        }
        g.HoldingFire = true;
        g.HoldFireReason = nearestSeen < float.MaxValue
            ? $"Holding fire: hidden, waiting for them to come closer ({nearestSeen:0} m)"
            : "Holding fire: hidden, waiting";
    }

    private float LastFiredBy(Group g)
    {
        float t = -999f;
        foreach (var m in g.Members) if (m.IsActive) t = MathF.Max(t, m.LastFiredTime);
        return t;
    }

    /// <summary>Has the enemy seen one of this squad's men lately?</summary>
    private bool Spotted(Group g, float window)
    {
        var theirs = _knowledge[(int)Enemy(g.Side)];
        foreach (var m in g.Members)
            if (m.IsActive && theirs.SeenRecently(m.Id, Time, window)) return true;
        return false;
    }

    /// <summary>Enough of its men are in woods, a hedgerow or standing crops to stay unseen.</summary>
    private bool Concealed(Group g)
    {
        var fd = Rules.FireDiscipline;
        int n = 0, hidden = 0;
        foreach (var m in g.Members)
        {
            if (!m.IsEffective) continue;
            n++;
            int stance = m.Stance == Stance.Prone ? 2 : m.Stance == Stance.Crouched ? 1 : 0;
            if (Map.Concealment(m.Position, stance) <= fd.ConcealmentAtMost) hidden++;
        }
        return n > 0 && hidden >= n * fd.ConcealedShare;
    }

    /// <summary>Under this share of his rounds left he saves what he has (spec Default on ammunition).</summary>
    internal bool LowOnAmmo(Soldier s) => AmmoShare(s) < Rules.FireDiscipline.LowAmmoShare;

    /// <summary>Holding fire to save ammunition (Core AI Spec, open question 3, docs/systems/saving-ammunition.md): the
    /// furthest he will fire at a man. Full weapon range with more than fireDiscipline.saveAmmoShare of his load left;
    /// below that it shrinks in step with his rounds, down to saveAmmoRange (m) with none left.</summary>
    internal float SavingAmmoRange(Soldier s)
    {
        var fd = Rules.FireDiscipline;
        float range = s.Weapon.Range;
        if (fd.SaveAmmoShare <= 0f) return range;
        float share = AmmoShare(s);
        if (share >= fd.SaveAmmoShare) return range;
        float near = MathF.Min(fd.SaveAmmoRange, range);
        return near + (range - near) * share / fd.SaveAmmoShare;
    }
}
