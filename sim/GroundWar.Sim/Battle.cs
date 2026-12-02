using System.Numerics;
using GroundWar.Sim.AI;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// One battle. Runs in fixed ticks of <see cref="Dt"/> seconds and knows nothing about Godot.
/// Godot (or the headless runner) calls <see cref="Step"/> and reads the soldiers and this tick's events.
/// </summary>
public sealed partial class Battle
{
    public const float Dt = 0.1f;

    public GameData Data { get; }
    public Rules Rules => Data.Rules;
    public ScenarioDef Scenario { get; }
    public BattleMap Map { get; }
    public BattleGrid Grid { get; }
    public ulong Seed { get; }
    public float Time { get; private set; }
    public int Tick { get; private set; }

    public IReadOnlyList<Soldier> Soldiers => _soldiers;
    public IReadOnlyList<Group> Groups => _groups;
    /// <summary>What a side's commander knows about the enemy (what the player is shown). With an HQ and
    /// comms.playerSeesReportsOnly, that's HQ's picture, built from reports; otherwise every sighting at once.</summary>
    public SideKnowledge Knowledge(Side side) =>
        _hq[(int)side] is { } hq && Rules.Comms.PlayerSeesReportsOnly ? hq.Knowledge : _knowledge[(int)side];

    /// <summary>Shots fired during the last <see cref="Step"/>.</summary>
    public IReadOnlyList<ShotEvent> Shots => _shots;
    /// <summary>Men hit during the last <see cref="Step"/>.</summary>
    public IReadOnlyList<CasualtyEvent> Casualties => _casualties;
    public BattleLog Log { get; } = new();
    /// <summary>Set once one side can no longer fight, or time runs out. The battle can keep running after.</summary>
    public BattleResult? Result { get; private set; }

    internal Rng Rng { get; }
    private readonly List<Soldier> _soldiers = new();
    private readonly List<Group> _groups = new();
    private readonly SideKnowledge[] _knowledge = { new(Side.Blue), new(Side.Red) };
    private readonly List<ShotEvent> _shots = new();
    private readonly List<CasualtyEvent> _casualties = new();
    private readonly SoldierBrain _brain;
    internal SoldierBrain SoldierBrain => _brain;
    private readonly SquadBrain _squadBrain;
    private readonly TankBrain _tankBrain;
    internal SoldierHash Hash { get; }
    private readonly MapDef _mapDef;

    public Battle(GameData data, ScenarioDef scenario, MapDef mapDef, ulong seed)
    {
        Data = data;
        Scenario = scenario;
        Seed = seed;
        Rng = new Rng(seed);
        _traitRng = new Rng(seed ^ 0x5645544552414E53UL);
        _mapDef = mapDef;
        Map = new BattleMap(mapDef, data.Rules.Combat, data.Rules.Terrain);
        Grid = new BattleGrid(Map);
        SetUpRoutes(mapDef);
        _brain = new SoldierBrain(this);
        _squadBrain = new SquadBrain(this);
        _tankBrain = new TankBrain(this, _squadBrain);
        Hash = new SoldierHash(Map.Width, Map.Height);
        SetUpRailHubs(mapDef); // before Spawn: groups coming by train wait at the hub
        Spawn();
        SetUpCompanies();
        SetUpComms();
        SetUpTrains();
        SetUpSupply();
        SetUpVehicleFuel();
        SetUpBattalions();
        Hash.Rebuild(_soldiers);
        UpdateGridControl();
    }

    /// <summary>Load a scenario file (and the map it names, unless <paramref name="mapOverride"/> names another) and set up the battle.</summary>
    public static Battle Load(IDataSource source, string scenarioPath, ulong seed, string? mapOverride = null)
    {
        var data = GameData.Load(source);
        var scenario = GameData.LoadScenario(source, scenarioPath);
        if (mapOverride != null) scenario.Map = mapOverride;
        var map = GameData.LoadMap(source, scenario.Map);
        return new Battle(data, scenario, map, seed);
    }

    public Soldier? GetSoldier(int id) => id >= 0 && id < _soldiers.Count ? _soldiers[id] : null;

    /// <summary>A sighting goes into the squad's picture and the side's picture (what the player sees).
    /// From milestone 4 the side's picture will only be updated when a report reaches HQ.</summary>
    internal void Report(Group g, Soldier enemy, Vector2 position, float confidence)
    {
        g.Knowledge.Report(enemy, position, Time, confidence);
        _knowledge[(int)g.Side].Report(enemy, position, Time, confidence);
    }

    internal static Side Enemy(Side side) => side == Side.Blue ? Side.Red : Side.Blue;

    internal void Note(Soldier? s, string text, LogKind kind = LogKind.Event) =>
        Log.Add(Time, s?.Id ?? -1, s == null ? text : $"{s.Label} {text}", s?.Side, kind);
    internal void Note(Group g, string text, LogKind kind = LogKind.Event) => Log.Add(Time, -1, text, g.Side, kind);

    private void Spawn()
    {
        foreach (var sideDef in Scenario.Sides)
        {
            var side = Enum.Parse<Side>(sideDef.Side, ignoreCase: true);
            var groupDefs = sideDef.Groups.ToList();
            // The battalion HQ's own men (milestone 7) are a group like any other, holding at the HQ.
            // On a map with main bases they stand at the rail hub, which is the HQ.
            if (sideDef.Hq is { Staff.Count: > 0 } hd)
            {
                var at = HqPosition(side, hd);
                var hqAt = new[] { at.X, at.Y };
                groupDefs.Add(new GroupDef
                {
                    Name = hd.Name, Order = "Hold", Objective = hqAt, ObjectiveRadius = 12f, Facing = new[] { -sideDef.Rear[0], -sideDef.Rear[1] },
                    SpawnCenter = hqAt, SpawnSize = new[] { 8f, 8f }, Weapons = hd.Staff, MoraleBonus = 10f, Radio = true,
                });
            }
            var staffDef = sideDef.Hq is { Staff.Count: > 0 } ? groupDefs[^1] : null;
            var byTrain = TrainGroupNames(sideDef);
            foreach (var gd in groupDefs)
            {
                var group = new Group(side)
                {
                    IsHqStaff = gd == staffDef,
                    Id = _groups.Count,
                    Name = gd.Name,
                    Order = Enum.Parse<GroupOrder>(gd.Order, ignoreCase: true),
                    Objective = BattleMap.V(gd.Objective),
                    ObjectiveRadius = gd.ObjectiveRadius,
                    Facing = Geo.SafeNormalize(BattleMap.V(gd.Facing), Vector2.UnitX),
                    Rear = Geo.SafeNormalize(BattleMap.V(sideDef.Rear), -Vector2.UnitX),
                    SupportPosition = gd.SupportPosition != null ? BattleMap.V(gd.SupportPosition) : null,
                    HasRadio = gd.Radio,
                    Mortars = gd.Mortars > 0 ? new MortarSection { Tubes = gd.Mortars, AmmoHe = gd.MortarHe, AmmoSmoke = gd.MortarSmoke } : null,
                    IsAsset = gd.Asset || gd.Mortars > 0,
                    FireRule = Enum.Parse<FireRule>(gd.Fire, ignoreCase: true),
                };
                group.OriginalOrder = group.Order;
                group.HoldOrdered = group.Order == GroupOrder.Hold; // the scenario's hold is a commander's order
                _groups.Add(group);
                var center = BattleMap.V(gd.SpawnCenter);
                var size = BattleMap.V(gd.SpawnSize);
                // Coming by train: the men wait at the rail hub, out of the battle, until it is in (Battle.RailHubs.cs).
                if (byTrain.Contains(gd.Name) && _hubs[(int)side] is { } hub) { center = hub.Position; size = new Vector2(30f, 30f); }
                // Sorted so the same scenario always spawns in the same order.
                // The sergeant of a rifle squad carries a submachine gun (he is the first rifleman, see MakeLeader below).
                int menInGroup = gd.Weapons.Values.Sum();
                bool leaderSmg = Rules.CloseCombat.LeaderSmg && menInGroup >= 3 && gd != staffDef && gd.Mortars == 0
                                 && gd.Weapons.GetValueOrDefault("rifle") > 0 && Data.Weapons.ContainsKey("smg");
                foreach (var (weaponId, count) in gd.Weapons.OrderBy(kv => kv.Key == "rifle" ? 0 : 1).ThenBy(kv => kv.Key))
                {
                    if (!Data.Weapons.TryGetValue(weaponId, out var weapon))
                        throw new InvalidDataException($"Scenario uses unknown weapon '{weaponId}'");
                    for (int i = 0; i < count; i++)
                    {
                        var w = leaderSmg && weaponId == "rifle" && i == 0 ? Data.Weapons["smg"] : weapon;
                        AddSoldier(group, w, center, size, gd.MoraleBonus);
                    }
                }
                foreach (var (vehicleId, count) in gd.Vehicles.OrderBy(kv => kv.Key))
                {
                    if (!Data.Vehicles.TryGetValue(vehicleId, out var vehicle))
                        throw new InvalidDataException($"Scenario uses unknown vehicle '{vehicleId}'");
                    for (int i = 0; i < count; i++) AddVehicle(group, vehicle, center, size);
                }
                if (gd.Fuel < 1f)
                    foreach (var m in group.Members)
                        if (m.IsTank) m.Fuel = m.Vehicle!.FuelRange * Math.Clamp(gd.Fuel, 0f, 1f);
                var leader = group.Members.FirstOrDefault(m => !m.Weapon.IsMachineGun) ?? group.Members.FirstOrDefault();
                if (leader != null) MakeLeader(group, leader, initial: true);
                SplitIntoTeams(group);
                group.StartStrength = group.Members.Count;
                group.HoldPosition = group.Objective;
                if (group.Order == GroupOrder.Hold) { group.Post = group.Objective; group.PostOrdered = true; }
                group.NextResite = Rules.Standing.ResiteInterval;
                group.NextThink = Rng.Range(0f, Rules.Squad.ThinkInterval);
                // A squad holding ground at the start is already in position: its sergeant settles it at once, and
                // its men are down, not standing about (lying flat where there is something to hide in).
                bool inPosition = group.Order == GroupOrder.Hold && !group.IsVehicles;
                if (inPosition) group.NextThink = 0f;
                foreach (var m in group.Members)
                {
                    if (inPosition && !m.IsTank) m.Stance = Map.Concealment(m.Position, 2) < 1f ? Stance.Prone : Stance.Crouched;
                    m.Task = TaskMode.Hold;
                    m.TaskPosition = m.Position;
                    m.TaskRadius = Rules.Squad.TeamRadius;
                }
            }
        }
    }

    /// <summary>Random numbers for soldier traits (veterans) only, apart from the battle's stream, so adding a trait
    /// never shifts any other draw in a battle (docs/systems/leaders-and-veterans.md).</summary>
    private readonly Rng _traitRng;

    private void AddSoldier(Group group, WeaponDef weapon, Vector2 center, Vector2 size, float moraleBonus)
    {
        var sr = Rules.Soldier;
        Vector2 pos = center + new Vector2(Rng.Range(-0.5f, 0.5f) * size.X, Rng.Range(-0.5f, 0.5f) * size.Y);
        pos = Map.Nav.NearestWalkable(Map.Clamp(pos, 2f));
        float bravery = Math.Clamp(sr.BraveryMean + sr.BraverySpread * Rng.Bell(), sr.BraveryMin, sr.BraveryMax);
        bravery = Math.Clamp(bravery + moraleBonus, 1f, 100f);
        var s = new Soldier
        {
            Id = _soldiers.Count,
            Side = group.Side,
            Group = group,
            Weapon = weapon,
            Skill = Rng.Range(sr.SkillMin, sr.SkillMax),
            Bravery = bravery,
            Nerve = bravery,
            Position = pos,
            Facing = group.Facing,
            Magazine = weapon.MagazineSize,
            SpareMagazines = weapon.Magazines,
            NextThink = Rng.Range(0f, Rules.Ai.ThinkInterval),
            NextPerceive = Rng.Range(0f, Rules.Perception.Interval),
            FireTimer = Rng.Range(0f, weapon.FireInterval),
            Grenades = weapon.IsMachineGun || weapon.AntiTankOnly || weapon.IsShell ? 0 : Rules.CloseCombat.GrenadesPerMan,
        };
        // About one man in ten is a veteran: braver, and a steadying hand for the men round him.
        if (_traitRng.Chance(sr.VeteranShare))
        {
            s.IsVeteran = true;
            s.Bravery = s.Nerve = MathF.Max(s.Bravery, MathF.Min(s.Bravery + sr.VeteranBraveryBonus, sr.BraveryMax));
        }
        _soldiers.Add(s);
        group.Members.Add(s);
    }

    /// <summary>Gun team: the machine guns plus enough riflemen to carry ammunition (about 40% of the squad).
    /// Rifle team: the rest, with the sergeant.</summary>
    private static void SplitIntoTeams(Group group)
    {
        var gun = new Team { Id = 0, Role = TeamRole.Gun };
        var rifles = new Team { Id = 1, Role = TeamRole.Rifle };
        int gunSize = Math.Max(1, (int)MathF.Round(group.Members.Count * 0.4f));
        foreach (var m in group.Members.Where(m => m.Weapon.IsMachineGun)) gun.Members.Add(m);
        foreach (var m in group.Members.Where(m => !m.Weapon.IsMachineGun && !m.IsLeader).Reverse())
        {
            if (gun.Members.Count >= gunSize) break;
            gun.Members.Add(m);
        }
        foreach (var m in group.Members) if (!gun.Members.Contains(m)) rifles.Members.Add(m);
        if (rifles.Members.Count == 0) { group.Teams.Add(gun); }
        else { group.Teams.Add(gun); group.Teams.Add(rifles); }
        foreach (var t in group.Teams) foreach (var m in t.Members) m.Team = t;
    }

    private void MakeLeader(Group group, Soldier s, bool initial)
    {
        if (group.Leader != null) group.Leader.IsLeader = false;
        group.Leader = s;
        s.IsLeader = true;
        if (initial)
        {
            // The sergeant is a little steadier than his men.
            s.Bravery = Math.Min(100f, s.Nerve + Rules.Soldier.LeaderBraveryBonus);
            s.Nerve = s.Bravery;
        }
        else
        {
            Note(s, $"takes command of {group.Name}");
        }
    }

    /// <summary>Advance the battle by one tick.</summary>
    public void Step()
    {
        if (_replay.Count > 0) PlayReplay();
        Tick++;
        Time = Tick * Dt;
        _shots.Clear();
        _casualties.Clear();
        _impacts.Clear();

        long t0 = Profile.Start();
        Hash.Rebuild(_soldiers);
        Routes.Tick(); // squad routes asked for earlier, a fixed amount of searching per tick
        UpdateActivity(); // how much each squad thinks this tick (activity LOD)
        foreach (var g in _groups)
        {
            if (Time < g.NextThink) continue;
            // Each tank thinks for itself; a platoon leader places his tanks every 2 s (milestone 8).
            if (g.IsTrucks) { g.NextThink = float.MaxValue; continue; } // driven by its job (Battle.Trucks.cs)
            if (g.IsVehicles) { _tankBrain.ThinkPlatoon(g); g.NextThink = Time + 2f; continue; }
            _squadBrain.Think(g);
            UpdateFireDiscipline(g); // so his men know at once whether they are lying in wait
            g.NextThink = Time + Rules.Squad.ThinkInterval * (g.Activity == Activity.Quiet ? Rules.Activity.QuietSquadThinkFactor : 1f) * Rng.Range(0.85f, 1.15f);
        }
        UpdateCompanies();
        UpdateBattalions();
        t0 = Profile.Lap("squads", t0);
        PerceiveAll();
        t0 = Profile.Lap("perceive", t0);
        ThinkAll();
        t0 = Profile.Lap("think", t0);
        foreach (var s in _soldiers)
        {
            if (!s.IsActive) continue;
            if (Time < s.FlatUntil) s.Stance = Stance.Prone; // whatever he was thinking, a shell is coming in
            UpdateWeapon(s);
            if (s.IsTank) UpdateMainGun(s);
        }
        UpdateGrenades();
        foreach (var s in _soldiers) if (s.IsActive && s.Action == SoldierAction.Dig) Dig(s);
        UpdatePositions();
        UpdateTrains();
        UpdateSupply();
        if (_trucks.Count > 0) UpdateTrucks();
        UpdateWorks();
        t0 = Profile.Lap("weapons", t0);
        foreach (var s in _soldiers)
        {
            if (!s.IsActive)
            {
                if (s.InBlock) { s.InBlock = false; if (s.Path == s.BlockPath) { s.Path = null; s.MoveMode = MoveMode.None; } }
                if (s.Status == SoldierStatus.Wounded && s.Path != null && !s.IsTank) Move(s); // crawling into cover
                continue;
            }
            if (s.IsTank || s.IsTruck) MoveTank(s);
            else { if (s.InBlock) MoveInBlock(s); else Move(s); UpdateFatigue(s); }
        }
        if (Tick % 5 == 0) CarryCrews();
        t0 = Profile.Lap("move", t0);
        foreach (var g in _groups)
        {
            int fit = 0;
            Vector2 sum = Vector2.Zero;
            float tired = 0f;
            foreach (var m in g.Members) if (m.IsEffective) { fit++; sum += m.Position; tired += m.Fatigue; }
            if (fit > 0) { g.Center = sum / fit; g.Fatigue = tired / fit; }
            UpdateFireDiscipline(g);
            g.LossShare = g.StartStrength > 0 ? Math.Clamp(1f - fit / (float)g.StartStrength, 0f, 1f) : 0f;
        }
        foreach (var s in _soldiers) if (s.IsActive && !s.IsTank && !s.IsTruck) UpdateMorale(s);
        t0 = Profile.Lap("morale", t0);
        UpdateGroups();
        UpdateComms();
        UpdateSupport();

        if (Tick % 10 == 0)
        {
            UpdateGridControl();
            foreach (var k in _knowledge) k.Expire(Time, Rules.Perception.ContactMemory);
            foreach (var hq in _hq) hq?.Knowledge.Expire(Time, Rules.Comms.HqContactMemory);
            foreach (var g in _groups) g.Knowledge.Expire(Time, Rules.Perception.ContactMemory);
        }
        CheckEnd();
        Profile.Lap("other", t0);
    }

    /// <summary>Run until a result or the time limit (used by tests and the headless runner).</summary>
    public BattleResult RunToEnd(float extraSeconds = 0f)
    {
        while (Result == null) Step();
        float until = Time + extraSeconds;
        while (Time < until) Step();
        return Result;
    }

    /// <summary>A man digging in: once he has dug long enough, there's a foxhole where he stands and he's in it.</summary>
    private void Dig(Soldier s)
    {
        var have = s.InCover && s.Cover!.Kind == CoverKind.Foxhole ? s.Cover.Hole : null;
        if (have is { CavedIn: false }) { Deepen(s, have); return; }
        s.DigProgress += Dt;
        if (s.DigProgress < Rules.Ai.DigTime) return;
        s.DigProgress = 0f;
        if (have != null)
        {
            // His hole had caved in: dug out again, a fresh scrape.
            have.CavedIn = false; have.Depth = 0f; have.BareFor = 0f;
            s.Action = SoldierAction.Idle;
            s.Thought = "Dug in";
            Note(s, "dug out a caved-in foxhole", LogKind.Thought);
            return;
        }
        ReleaseCover(s);
        var hole = Map.AddFoxhole(s.Position);
        hole.ClaimedBy = s.Id;
        s.Cover = hole;
        s.Action = SoldierAction.Idle;
        s.Thought = "Dug in";
        Note(s, "dug a foxhole", LogKind.Thought);
    }

    private void UpdateGridControl() =>
        Grid.UpdateControl(_soldiers.Where(s => s.IsEffective).Select(s => (s.Position, s.Side == Side.Blue ? -1 : 1)));

    private void UpdateGroups()
    {
        foreach (var g in _groups)
        {
            if (g.Leader != null && !g.Leader.IsActive)
            {
                var next = g.Members.Where(m => m.IsEffective).OrderByDescending(m => m.Skill).FirstOrDefault();
                if (next != null) MakeLeader(g, next, initial: false);
                else g.Leader = null;
            }
            if (g.HasBroken || g.IsCrew) continue; // bailed-out crews are already going back
            int active = 0, broken = 0;
            foreach (var m in g.Members)
            {
                if (!m.IsActive) continue;
                active++;
                if (m.MoraleState == MoraleState.Broken) broken++;
            }
            if (active > 0 && broken >= active * Rules.Morale.GroupBrokenFraction && broken > 0)
            {
                // Half the men have run: the squad goes with them.
                if (g.HasCohesion) { BreakSquad(g, "half its men have run"); continue; }
                g.HasBroken = true;
                Note(g, $"{g.Name} ({g.Side}) is breaking!", LogKind.Key);
                foreach (var m in g.Members)
                    if (m.IsActive && m.MoraleState != MoraleState.Broken) m.Nerve -= Rules.Morale.GroupBrokenShock;
            }
        }
        UpdateCohesion();
    }

    private float LastShotTime()
    {
        float t = 0f;
        foreach (var s in _soldiers) if (s.LastFiredTime > t) t = s.LastFiredTime;
        return t;
    }

    /// <summary>Nobody is attacking any more and the guns have gone quiet: whoever holds the ground has won.</summary>
    /// <summary>Which side holds the objective it took: the one with more fighting men still on it.</summary>
    private Side? Holder()
    {
        int MenOn(Side side)
        {
            int n = 0;
            foreach (var g in _groups)
            {
                if (g.Side != side || !g.TookObjective) continue;
                foreach (var s in _soldiers)
                    if (s.Side == side && s.IsEffective && Vector2.Distance(s.Position, g.Objective) <= g.ObjectiveRadius + 10f) n++;
            }
            return n;
        }
        int blue = MenOn(Side.Blue), red = MenOn(Side.Red);
        if (blue == red) return null;
        return blue > red ? Side.Blue : Side.Red;
    }

    private BattleResult QuietResult()
    {
        if (Holder() is Side holder)
            return new BattleResult { Winner = holder, Time = Time, Reason = $"{holder} took the objective" };
        foreach (var side in new[] { Side.Blue, Side.Red })
            if (_groups.Any(g => g.Side == side && g.AttackFailed))
                return new BattleResult { Winner = Enemy(side), Time = Time, Reason = $"{side}'s attack failed" };
        // A company commander who called the attack a death trap and was never sent in again: the defender held.
        foreach (var side in new[] { Side.Blue, Side.Red })
            if (_companies.Any(c => c.Side == side && c.RefusedOrder is { Kind: Comms.OrderKind.Attack }))
                return new BattleResult { Winner = Enemy(side), Time = Time, Reason = $"{side}'s attack stalled (called a death trap)" };
        return new BattleResult { Winner = null, Time = Time, Reason = "The fighting died down" };
    }

    /// <summary>Out of time: whoever holds the objective wins; otherwise the defender held. If both sides attacked,
    /// the side left clearly stronger (20 points more of its men still fighting) wins.</summary>
    private BattleResult TimeLimitResult()
    {
        if (Holder() is Side holder)
            return new BattleResult { Winner = holder, Time = Time, Reason = $"Time up: {holder} holds the objective" };
        bool blueAttacked = _groups.Any(g => g.Side == Side.Blue && (g.OriginalOrder != GroupOrder.Hold || g.EverAttacked));
        bool redAttacked = _groups.Any(g => g.Side == Side.Red && (g.OriginalOrder != GroupOrder.Hold || g.EverAttacked));
        if (blueAttacked != redAttacked)
        {
            var defender = blueAttacked ? Side.Red : Side.Blue;
            return new BattleResult { Winner = defender, Time = Time, Reason = $"Time up: {defender} held on" };
        }
        // Both sides attacked and nobody holds the ground: the side left clearly stronger came off better.
        float Fit(Side side)
        {
            int all = 0, fit = 0;
            foreach (var s in _soldiers)
            {
                if (s.Side != side || s.Group.IsCarriers) continue;
                all++;
                if (s.IsEffective) fit++;
            }
            return all == 0 ? 0f : fit / (float)all;
        }
        float blueFit = Fit(Side.Blue), redFit = Fit(Side.Red);
        if (MathF.Abs(blueFit - redFit) >= 0.2f)
        {
            var better = blueFit > redFit ? Side.Blue : Side.Red;
            return new BattleResult { Winner = better, Time = Time, Reason = $"Time up: {better} came off better" };
        }
        return new BattleResult { Winner = null, Time = Time, Reason = "Time up: neither side got the upper hand" };
    }

    private void CheckEnd()
    {
        if (Result != null) return;
        foreach (var hq in _hq)
            if (hq is { Destroyed: true } && (HqVictory || hq.Hub != null)) // a lost hub always loses: it is the HQ
            {
                string what = hq.Hub is { } hub ? $"{hub.Name} ({hq.Name})" : hq.Name;
                Result = new BattleResult { Winner = Enemy(hq.Side), Time = Time, Reason = $"{Enemy(hq.Side)} overran {what}" };
                Log.Add(Time, -1, $"Battle over: {Result.Reason}", null, LogKind.Key);
                return;
            }
        int blue = 0, red = 0;
        foreach (var s in _soldiers)
        {
            if (!s.IsEffective || s.Group.IsCarriers) continue; // carrying parties are not a fighting force
            if (s.Side == Side.Blue) blue++; else red++;
        }
        if (blue == 0 && red == 0) Result = new BattleResult { Winner = null, Time = Time, Reason = "Both sides broke" };
        else if (blue == 0) Result = new BattleResult { Winner = Side.Red, Time = Time, Reason = "Blue can no longer fight" };
        else if (red == 0) Result = new BattleResult { Winner = Side.Blue, Time = Time, Reason = "Red can no longer fight" };
        else if (Scenario.EndWhenQuiet && !_groups.Any(g => g.IsAttacking && !g.IsCarriers && g.CountEffective > 0) && Time - LastShotTime() > Rules.Squad.QuietEndTime && !CommandBusy()
            && !_battalions.Any(b => b.Active && b.Busy))
            Result = HqVictory ? NoHqResult("The fighting died down") : QuietResult();
        else if (Time >= Scenario.TimeLimit) Result = HqVictory ? NoHqResult("Time up") : TimeLimitResult();
        if (Result != null) Log.Add(Time, -1, $"Battle over: {Result.Reason}", null, LogKind.Key);
    }
}
