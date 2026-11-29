using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Hand grenades (squad drill, close assault). A rifleman within throwing range of an enemy he can see lobs one when
/// it is worth it: the enemy is behind cover his rifle can't get through, he is assaulting, or the enemy is close.
/// It lands near where he aimed after a couple of seconds and bursts like a small shell: walls between the burst and
/// a man protect him, but a grenade that lands on his side of the wall doesn't care. See docs/systems/squad-drill.md.
/// </summary>
public sealed partial class Battle
{
    private readonly List<(Vector2 At, Soldier Thrower, float Bang)> _grenades = new();
    private WeaponDef? _grenadeDef;

    /// <summary>Grenades in the air (where each will burst), for the view.</summary>
    public IEnumerable<Vector2> GrenadesInFlight => _grenades.Select(g => g.At);

    private void UpdateGrenades()
    {
        // Bursts first: anything thrown earlier whose fuse has run.
        for (int i = _grenades.Count - 1; i >= 0; i--)
        {
            var (at, thrower, bang) = _grenades[i];
            if (Time < bang) continue;
            _grenades.RemoveAt(i);
            Blast(thrower, at, GrenadeDef);
            _impacts.Add(new ImpactEvent(at, false, thrower.Side));
        }
        var cc = Rules.CloseCombat;
        foreach (var s in _soldiers)
        {
            if (s.Grenades <= 0 || Time < s.NextGrenade || !s.IsEffective || s.IsTank) continue;
            s.NextGrenade = Time + cc.CheckInterval;
            if (s.VisibleEnemies.Count == 0 || s.Group.HoldingFire || s.MoraleState == MoraleState.Broken) continue;
            if (s.Suppression >= Rules.Morale.SuppressionNoFire) continue;
            var target = GrenadeTarget(s);
            if (target == null) continue;
            Throw(s, target);
        }
    }

    private WeaponDef GrenadeDef => _grenadeDef ??= Data.Weapons.TryGetValue("grenade", out var w) ? w
        : new WeaponDef { Id = "grenade", Name = "Hand grenade", BlastRadius = 5f, Suppression = 45f, SuppressionRadius = 12f, IsGrenade = true };

    /// <summary>The enemy most worth a grenade, if any: in range, and in cover, close, or the one he is assaulting.</summary>
    private Soldier? GrenadeTarget(Soldier s)
    {
        var cc = Rules.CloseCombat;
        Soldier? best = null;
        float bestScore = 0f;
        foreach (var e in s.VisibleEnemies)
        {
            if (!e.IsActive || e.IsTank) continue;
            float d = Vector2.Distance(s.Position, e.Position);
            if (d < cc.MinThrowRange || d > cc.ThrowRange) continue;
            float prot = Map.ProtectionAt(e.Position, s.Position);
            if (!(s.TaskAssault || prot >= cc.ThrowAtCover || d <= cc.AlwaysThrowRange)) continue;
            if (FriendNear(s, e.Position, cc.FriendClear)) continue;
            // Behind a wall or in a hole is where a grenade earns its keep; two men together are worth more than one.
            float score = 1f + 2f * prot;
            foreach (var o in Hash.Near(e.Side, e.Position, 4f)) if (o != e && o.IsActive) score += 0.5f;
            if (score > bestScore) { bestScore = score; best = e; }
        }
        return best;
    }

    private void Throw(Soldier s, Soldier target)
    {
        var cc = Rules.CloseCombat;
        float d = Vector2.Distance(s.Position, target.Position);
        float scatter = cc.ScatterBase + cc.ScatterPerMetre * d;
        var at = target.Position + Geo.Rotate(Vector2.UnitX, Rng.Range(0f, MathF.Tau)) * scatter * MathF.Sqrt(Rng.NextFloat());
        at = Map.Clamp(at, 1f);
        s.Grenades--;
        s.NextGrenade = Time + cc.ThrowCooldown;
        s.LastFiredTime = Time; // throwing gives him away like firing does
        Expose(s, 1f, Rules.Perception.ThrowExposure);
        s.Facing = Geo.SafeNormalize(target.Position - s.Position, s.Facing);
        _grenades.Add((at, s, Time + cc.Fuse));
        Note(s, $"throws a grenade at {target.Label}, {d:0} m");
    }
}
