using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

public sealed partial class Battle
{
    /// <summary>A soldier looks around. He only sees what is in range and not behind a high wall,
    /// and spotting a man in cover far away takes luck. What he sees, his side learns.</summary>
    private void Perceive(Soldier s)
    {
        var pr = Rules.Perception;
        s.VisibleEnemies.Clear();
        var enemySide = s.Side == Side.Blue ? Side.Red : Side.Blue;
        // A man lying flat in standing crops is hidden, and blind: he sees only what is almost on top of him.
        bool inTheWheat = !s.IsTank && s.Stance == Stance.Prone && Map.Terrain.HasCrops && Map.Terrain.KindAt(s.Position) == GroundWar.Sim.Map.GroundKind.Crops;
        // Nearest first. A man can only keep track of so many enemies at once.
        foreach (var e in Hash.Near(enemySide, s.Position, pr.ViewRange))
        {
            if (s.VisibleEnemies.Count >= pr.MaxTracked) break;
            float d = Vector2.Distance(s.Position, e.Position);
            if (!TrySee(s, e, d, inTheWheat)) { HearMovement(s, e, d); continue; }
            s.VisibleEnemies.Add(e);
            Report(s.Group, e, e.Position, 1f);
        }
    }

    /// <summary>Does he see this enemy now? Range, luck, sight lines and cover all come into it.</summary>
    private bool TrySee(Soldier s, Soldier e, float d, bool inTheWheat)
    {
        var pr = Rules.Perception;
        var knowledge = s.Group.Knowledge;
        if (inTheWheat && d > Rules.Terrain.CropsProneViewRange) return false;

        // Roll the dice first and only do the (expensive) sight-line check if he might see him.
        float chance;
        if (d <= pr.AutoSpotRange) chance = 1f;
        else if (knowledge.SeenRecently(e.Id, Time, pr.SharedContactWindow)) chance = 0.9f; // a mate shouted it out
        else
        {
            chance = SpotChance(e, d);
            // A man in a quiet squad looks less often, so each look counts for as many as he skipped.
            float looks = PerceiveFactor(s);
            if (looks > 1f) chance = MathF.Min(0.95f, 1f - MathF.Pow(1f - chance, looks));
        }
        // A tank whose commander is gone is buttoned up: it sees much less (milestone 8).
        if (s.IsTank && chance < 1f) chance *= LookoutFactor(s);
        if (chance < 1f && !Rng.Chance(chance)) return false;
        if (Map.SightBlocked(s.Position, e.Position)) return false;
        // A man behind cover is harder to pick out (only for a fresh sighting).
        if (chance < 0.9f && Map.FireProtectionAt(e.Position, s.Position) >= 0.5f && !Rng.Chance(pr.CoverMultiplier)) return false;
        return true;
    }

    private float SpotChance(Soldier target, float distance)
    {
        var pr = Rules.Perception;
        float t = Math.Clamp((distance - pr.AutoSpotRange) / MathF.Max(pr.ViewRange - pr.AutoSpotRange, 1f), 0f, 1f);
        float p = pr.BaseSpotChance + (pr.FarSpotChance - pr.BaseSpotChance) * t;
        if (Time - target.LastFiredTime < pr.FiringWindow) p *= pr.FiringMultiplier;
        if (target.IsMoving && target.MoveMode != MoveMode.Crawl) p *= pr.MovingMultiplier;
        if (target.IsTank) p *= target.Vehicle!.SpotMultiplier;
        else
        {
            if (target.Stance == Stance.Prone) p *= pr.ProneMultiplier;
            // Woods, hedgerows and standing crops hide a man, the more so the lower he keeps.
            float concealment = Map.Concealment(target.Position, target.Stance == Stance.Prone ? 2 : target.Stance == Stance.Crouched ? 1 : 0);
            p *= concealment;
            // Lying still and low in cover like this, he can't be picked out at all from further off.
            if (concealment < 1f && (!target.IsMoving || target.MoveMode == MoveMode.Crawl) && Time - target.LastFiredTime >= pr.FiringWindow && target.Stance == Stance.Prone)
                p = distance > pr.StillHiddenRange ? 0f : p * pr.StillHiddenMultiplier;
        }
        return Math.Clamp(p, 0f, 0.95f);
    }
}
