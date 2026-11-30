using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

public sealed partial class Battle
{
    /// <summary>Suppression fades once the shooting stops. Nerve slowly recovers in safety, faster in cover and
    /// near a calm sergeant, and drains when a man is alone. Then his tolerance and the danger he is in are worked
    /// out, and compared (docs/systems/risk-tolerance.md).</summary>
    private void UpdateMorale(Soldier s)
    {
        var mr = Rules.Morale;
        if (Time - s.LastSuppressedTime > mr.SuppressionDecayDelay)
            s.Suppression = MathF.Max(0f, s.Suppression - mr.SuppressionDecayPerSecond * Dt);

        if (s.UnderFire(Time, Rules.Ai.UnderFireWindow)) s.TimeUnderFire += Dt;
        if (s.InCover) s.TimeInCover += Dt;

        bool alone = !HasFriendNear(s, mr.AloneRadius);
        if (s.Suppression < mr.QuietSuppression)
        {
            float rate = mr.RecoverPerSecond;
            if (s.LastProtection >= 0.5f) rate += mr.RecoverInCoverPerSecond;
            if (s.LeaderNear) rate += mr.RecoverLeaderNearbyPerSecond;
            s.Nerve += rate * Dt;
        }

        if (alone) s.Nerve -= mr.AloneDrainPerSecond * Dt;
        // An enemy tank close by, and nothing in your hands that can stop it.
        bool tankFear = false;
        // Our own tank close by steadies men, above all against enemy tanks (tanks and infantry, vehicle-support.md).
        bool ownTank = FriendlyTankNear(s);
        s.FriendlyTankNear = ownTank;
        if (!s.Weapon.CanHurtArmour)
            foreach (var e in s.VisibleEnemies)
                if (e.IsTank && e.IsActive && Vector2.DistanceSquared(e.Position, s.Position) < mr.TankFearRange * mr.TankFearRange)
                {
                    s.Nerve -= mr.TankFearPerSecond * Dt * (s.LastProtection >= 0.5f ? 0.5f : 1f) // less so in good cover
                               * (ownTank ? Rules.Risk.FriendlyTankEase : 1f);                    // or with our tank here
                    tankFear = true;
                    break;
                }
        bool noAmmo = s.Magazine == 0 && s.SpareMagazines == 0 && s.ReloadTimer <= 0f;
        if (noAmmo) s.Nerve -= mr.NoAmmoDrainPerSecond * Dt;
        s.Nerve = Math.Clamp(s.Nerve, 0f, s.Bravery);

        s.Tolerance = ToleranceOf(s, noAmmo);
        s.Danger = DangerOf(s, alone, tankFear);
        UpdateMoraleState(s);
    }

    /// <summary>How much danger he will take: his nerve, plus a leader nearby, less his squad's losses and
    /// running out of ammunition.</summary>
    internal float ToleranceOf(Soldier s, bool noAmmo)
    {
        var rr = Rules.Risk;
        float t = s.Nerve;
        if (s.LeaderNear) t += rr.LeaderNearby;
        t -= rr.SquadLosses * s.Group.LossShare;
        if (noAmmo) t -= rr.NoAmmo;
        t -= Rules.Fatigue.ToleranceLoss * Tired(s); // worn-out men give up sooner
        return MathF.Max(1f, t);
    }

    /// <summary>How much danger he is in: the fire on him (less what his cover facing it stops, more if it comes
    /// from the flank or behind or from a shooter nobody knew about, less if he is hidden in woods or crops), plus a known enemy close by, being alone, and an enemy tank he can't fight.</summary>
    internal float DangerOf(Soldier s, bool alone, bool tankFear)
    {
        var rr = Rules.Risk;
        float cover = Math.Clamp(s.LastProtection, 0f, 1f);
        float fire = s.Suppression * rr.FireWeight * (1f - rr.CoverEase * cover);
        if (fire > 0f && s.UnderFire(Time, Rules.Ai.UnderFireWindow))
        {
            var front = s.Group.Front ?? s.Group.Facing;
            var from = s.LastShotFrom - s.Position;
            if (from.LengthSquared() > 1f && front.LengthSquared() > 0.01f)
            {
                float cos = Vector2.Dot(Vector2.Normalize(from), Vector2.Normalize(front));
                if (cos < MathF.Cos(rr.FlankAngle * MathF.PI / 180f)) fire *= rr.FlankFactor;
            }
            if (Time < s.SurprisedUntil) fire *= rr.SurpriseFactor;
        }
        if (s.Concealed) fire *= rr.ConcealedFactor;
        float d = fire;
        if (s.ThreatDistance < rr.CloseRange)
            d += rr.CloseDanger * (1f - s.ThreatDistance / rr.CloseRange) * (1f - 0.5f * cover);
        if (alone) d += rr.AloneDanger;
        if (tankFear) d += rr.TankDanger * (cover >= 0.5f ? 0.5f : 1f) * (s.FriendlyTankNear ? rr.FriendlyTankEase : 1f);
        return d;
    }

    /// <summary>One of our tanks within risk.friendlyTankRadius (only looked for on a side that has tanks).</summary>
    private bool FriendlyTankNear(Soldier s)
    {
        if (!_sideHasTanks[(int)s.Side] || s.CrewOf != null) return false;
        foreach (var f in Hash.Near(s.Side, s.Position, Rules.Risk.FriendlyTankRadius))
            if (f.IsTank && f.IsActive) return true;
        return false;
    }
    private readonly bool[] _sideHasTanks = new bool[2];

    private bool HasFriendNear(Soldier s, float radius) => Hash.AnyNear(s.Side, s.Position, radius, s);

    private void UpdateMoraleState(Soldier s)
    {
        var mr = Rules.Morale;
        var old = s.MoraleState;
        MoraleState next;
        if (old == MoraleState.Broken)
        {
            // A man whose whole squad has broken rallies with it (see Battle.Cohesion.cs), not on his own.
            if (s.Group.HasBroken && s.Group.HasCohesion) return;
            if (s.Nerve <= mr.RallyAbove || NearestKnownEnemy(s) < mr.RallySafeDistance) return;
            next = Classify(s);
            Note(s, "rallies");
        }
        else if (s.Nerve < mr.BrokenBelow)
        {
            next = MoraleState.Broken;
            Note(s, $"breaks and runs (nerve {s.Nerve:0})");
        }
        else next = Classify(s);

        if (next == old) return;
        s.MoraleState = next;
        if (next == MoraleState.Broken) s.NextThink = Time; // react now
    }

    /// <summary>Danger against tolerance. Past his tolerance he is pinned (staying alive beats orders) and stays so
    /// until danger drops under resumeRatio x tolerance, so he doesn't flick in and out of it. Fire heavy enough that
    /// nobody can lift his head (morale.suppressionNoFire) pins any man.</summary>
    private MoraleState Classify(Soldier s)
    {
        var rr = Rules.Risk;
        float ratio = s.Danger / MathF.Max(1f, s.Tolerance);
        if (ratio > 1f || (s.MoraleState == MoraleState.Pinned && ratio > rr.ResumeRatio)) return MoraleState.Pinned;
        // So much fire that nobody can lift his head, however brave: physically pinned.
        if (s.Suppression >= Rules.Morale.SuppressionNoFire) return MoraleState.Pinned;
        if (ratio > rr.ShakenRatio || s.Nerve < Rules.Morale.ShakenBelow) return MoraleState.Shaken;
        return MoraleState.Steady;
    }

    internal float NearestKnownEnemy(Soldier s)
    {
        float best = float.MaxValue;
        foreach (var c in s.Group.Knowledge.Contacts)
            best = MathF.Min(best, Vector2.Distance(c.LastPosition, s.Position));
        return best;
    }
}
