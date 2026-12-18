using System;
using System.Collections.Generic;

namespace XVArena
{
    public enum TilePhase { Solid, Armed, Broken }
    public enum StompResult { None, Fired, NoCharge, UnsafeCenter, NoTargets }
    public enum RoundResult { None, P1, P2, Draw }

    [Serializable]
    public sealed class ArenaRules
    {
        public int Columns = 6;
        public int Rows = 8;
        public int CrystalCount = 6;
        public int Seed = 1109;
        public double RoundSeconds = 90;
        public double BreakDelay = 1;
        public double RestoreSeconds = 5;
        public int MaxStompCharges = 2;
        public double RechargeSeconds = 10;
        public double InvulnerabilitySeconds = 2;

        public void Validate()
        {
            if (Columns < 3 || Rows < 3 || Columns > 32 || Rows > 32)
                throw new ArgumentOutOfRangeException("Board dimensions must be 3..32.");
            if (CrystalCount < 1 || CrystalCount > Columns * Rows - 2)
                throw new ArgumentOutOfRangeException("CrystalCount");
            if (!PositiveFinite(RoundSeconds) || !PositiveFinite(BreakDelay) || !PositiveFinite(RestoreSeconds)
                || !PositiveFinite(RechargeSeconds) || !PositiveFinite(InvulnerabilitySeconds))
                throw new ArgumentOutOfRangeException("Timing values must be positive.");
            if (MaxStompCharges < 1 || MaxStompCharges > 10) throw new ArgumentOutOfRangeException("MaxStompCharges");
        }

        private static bool PositiveFinite(double value) { return value > 0 && !double.IsInfinity(value); }
    }

    public struct GridCell : IEquatable<GridCell>
    {
        public int X, Z;
        public GridCell(int x, int z) { X = x; Z = z; }
        public bool Equals(GridCell other) { return X == other.X && Z == other.Z; }
        public override bool Equals(object obj) { return obj is GridCell && Equals((GridCell)obj); }
        public override int GetHashCode() { return X * 397 ^ Z; }
        public override string ToString() { return "C" + X + "_R" + Z; }
    }

    public sealed class TileState
    {
        public TilePhase Phase;
        public bool HasCrystal;
        public int CrystalId;
        public int Owner = -1;
        public long ActionId;
        public double RequestedAt, ScheduledBreakAt, BrokenAt, RestoreAt;
        public double CenterPulseAt, CenterPulseUntil;
        public string Source = "";
    }

    public sealed class ArenaEvent
    {
        public string Type, Source, Detail;
        public int Player, CrystalId;
        public GridCell Cell;
        public long ActionId;
        public double Time, ScheduledAt;
    }

    // Pure C#: authoritative game state. No Unity, VICON, wall clock, or rendering dependencies.
    // The caller supplies a single monotonic clock for all commands and Tick calls.
    public sealed class ArenaSimulation
    {
        public readonly ArenaRules Rules;
        public readonly FootTracker[] Feet;
        private readonly GridCell[] previousLeft = new GridCell[2], previousRight = new GridCell[2];
        private readonly bool[] landed = new bool[2];
        public TileState[,] Tiles { get; private set; }
        public GridCell[] Players { get; private set; }
        public int[] Scores { get; private set; }
        public int[] StompCharges { get; private set; }
        public StompResult[] LastStomp { get; private set; }
        public double[] NextChargeAt { get; private set; }
        public double[] InvulnerableUntil { get; private set; }
        public bool Running { get; private set; }
        public RoundResult Result { get; private set; }
        public double StartedAt { get; private set; }
        public double EndsAt { get { return StartedAt + Rules.RoundSeconds; } }
        public event Action<ArenaEvent> Occurred;
        private Random random;
        private long nextAction;
        private int nextCrystal;
        private double lastTime;

        public ArenaSimulation(ArenaRules rules, JumpSettings jumps=null, float cellMetres=1,bool preview=false)
        {
            rules.Validate();
            Rules = rules;
            if (jumps!=null)
                Feet = new[] { new FootTracker(jumps,rules.Columns,rules.Rows,cellMetres),
                               new FootTracker(jumps,rules.Columns,rules.Rows,cellMetres) };
            Reset(0);
            if (preview) Running=false;
        }

        public void Reset(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) throw new ArgumentOutOfRangeException("now");
            random = new Random(Rules.Seed);
            nextAction = 0; nextCrystal = 0;
            StartedAt = lastTime = now;
            Running = true;
            Result = RoundResult.None;
            Tiles = new TileState[Rules.Columns, Rules.Rows];
            for (int z = 0; z < Rules.Rows; z++)
                for (int x = 0; x < Rules.Columns; x++) Tiles[x, z] = new TileState();
            Players = new[] { new GridCell(0, 0), new GridCell(Rules.Columns - 1, Rules.Rows - 1) };
            if (Feet!=null)
                for(int p=0;p<2;p++) { Feet[p].Reset(); Players[p]=Feet[p].Center; }
            Scores = new int[2];
            StompCharges = new[] { Rules.MaxStompCharges, Rules.MaxStompCharges };
            LastStomp = new StompResult[2];
            NextChargeAt = new[] { double.PositiveInfinity, double.PositiveInfinity };
            InvulnerableUntil = new double[2];
            Emit("round_started", -1, new GridCell(-1, -1), now, "system", "seed=" + Rules.Seed + ";rules=cross_v0_2");
            RefillCrystals(now,true);
        }

        private void CheckTime(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || now < lastTime)
                throw new ArgumentOutOfRangeException("now", "Time must be finite and monotonic.");
            lastTime = now;
        }

        public bool Inside(GridCell c)
        { return c.X >= 0 && c.Z >= 0 && c.X < Rules.Columns && c.Z < Rules.Rows; }

        public TileState At(GridCell c) { return Tiles[c.X, c.Z]; }
        public double Remaining(double now) { return Math.Max(0, EndsAt - now); }
        public double RechargeRemaining(int p, double now)
        { return StompCharges[p] == Rules.MaxStompCharges ? 0 : Math.Max(0, NextChargeAt[p] - now); }
        public bool IsInvulnerable(int p, double now) { return now < InvulnerableUntil[p]; }

        public List<GridCell> CrossNeighbours(GridCell center)
        {
            var cells = new List<GridCell>();
            int[] dx = { 1, 0, -1, 0 }, dz = { 0, 1, 0, -1 };
            for (int i = 0; i < 4; i++)
            {
                var cell = new GridCell(center.X + dx[i], center.Z + dz[i]);
                if (Inside(cell)) cells.Add(cell);
            }
            return cells;
        }

        public void Tick(double now)
        {
            CheckTime(now);
            if (!Running) return;
            // Ending a round cancels pending actions, avoiding invisible post-round scoring.
            if (now >= EndsAt)
            {
                Result = Scores[0]==Scores[1] ? RoundResult.Draw :
                    Scores[0]>Scores[1] ? RoundResult.P1 : RoundResult.P2;
                End(now, "time_limit");
                return;
            }
            for (int p = 0; p < 2; p++)
            {
                while (StompCharges[p] < Rules.MaxStompCharges && now >= NextChargeAt[p])
                {
                    double due = NextChargeAt[p];
                    StompCharges[p]++;
                    NextChargeAt[p] = StompCharges[p] == Rules.MaxStompCharges ? double.PositiveInfinity : due + Rules.RechargeSeconds;
                    Emit("stomp_charge_restored", p, Players[p], now, "system", "charges=" + StompCharges[p], 0, due);
                }
            }
            for (int z = 0; z < Rules.Rows; z++)
            for (int x = 0; x < Rules.Columns; x++)
            {
                GridCell c = new GridCell(x, z);
                TileState t = At(c);
                if (t.Phase == TilePhase.Armed && now >= t.ScheduledBreakAt)
                {
                    t.Phase = TilePhase.Broken;
                    t.BrokenAt = now;
                    t.RestoreAt = now + Rules.RestoreSeconds;
                    Emit("break_state_changed", t.Owner, c, now, t.Source, "software_state_only", t.ActionId, t.ScheduledBreakAt);
                    if (t.HasCrystal)
                    {
                        Emit("crystal_destroyed", t.Owner, c, now, t.Source, "", t.ActionId, 0, t.CrystalId);
                        t.HasCrystal = false;
                    }
                    for (int p = 0; p < 2; p++) if (Occupies(p,c)) ApplyPenalty(p, c, now, "collapse");
                }
                else if (t.Phase == TilePhase.Broken && now >= t.RestoreAt)
                {
                    Emit("tile_restored", t.Owner, c, now, "system", "", t.ActionId, t.RestoreAt);
                    t.Phase = TilePhase.Solid; t.Owner = -1; t.ActionId = 0;
                }
            }
            RefillCrystals(now);
        }

        private void ApplyPenalty(int p, GridCell cell, double now, string reason)
        {
            if (IsInvulnerable(p, now)) return;
            int before = Scores[p];
            Scores[p] /= 2; // Odd totals round down: 7 -> 3.
            InvulnerableUntil[p] = now + Rules.InvulnerabilitySeconds;
            Emit("collapse_penalty", p, cell, now, reason,
                "before=" + before + ";after=" + Scores[p] + ";rule=half_floor", At(cell).ActionId);
        }

        public void End(double now, string reason)
        {
            CheckTime(now);
            if (!Running) return;
            for (int z = 0; z < Rules.Rows; z++) for (int x = 0; x < Rules.Columns; x++)
            {
                TileState t = Tiles[x, z];
                t.CenterPulseUntil = 0;
                if (t.Phase != TilePhase.Armed) continue;
                Emit("stomp_cancelled", t.Owner, new GridCell(x, z), now, "system", reason, t.ActionId, t.ScheduledBreakAt);
                t.Phase = TilePhase.Solid; t.Owner = -1;
            }
            Running = false;
            Emit("round_ended", -1, new GridCell(-1, -1), now, "system", reason + ";p1=" + Scores[0] + ";p2=" + Scores[1]);
        }

        public bool CanEnter(int p, GridCell c)
        {
            return Feet==null && p >= 0 && p < 2 && Inside(c)
                && !Players[1 - p].Equals(c);
        }

        private bool Occupies(int p,GridCell c) => Feet==null ? Players[p].Equals(c) : Feet[p].Touches(c);

        // Publish both players' current contacts before advancing the collapse timers.
        // Real feet can cross, skip cells or share a cell. Never generate a synthetic path.
        public void StepFeet(FootPair first,FootPair second,double now,string source)
        {
            if (Feet==null) throw new InvalidOperationException("Foot input is not enabled.");
            CheckTime(now);
            if (!Running) return;
            for(int p=0;p<2;p++)
            {
                var feet=Feet[p];
                previousLeft[p]=feet.Left; previousRight[p]=feet.Right;
                landed[p]=feet.Update(p==0?first:second,now);
                // Tick may end the round before this landing can start an attack.
                if (landed[p]) LastStomp[p]=StompResult.None;
                Players[p]=feet.Center;
            }
            Tick(now);
            if (!Running) return;
            for(int p=0;p<2;p++)
            {
                var feet=Feet[p];
                EnterFoot(p,feet.Left,now,source);
                if (!feet.Right.Equals(feet.Left)) EnterFoot(p,feet.Right,now,source);
                if (feet.SplitLanding) Emit("split_landing",p,feet.Center,now,source);
                if (landed[p])
                {
                    Emit("jump_landed",p,feet.Center,now,source);
                    if (!StartCross(p,now,source)) Emit("stomp_unavailable",p,feet.Center,now,source);
                }
            }
        }

        private void EnterFoot(int p,GridCell cell,double now,string source)
        {
            if (!Inside(cell) || previousLeft[p].Equals(cell) || previousRight[p].Equals(cell)) return;
            Emit("player_entered",p,cell,now,source,"foot_contact");
            ResolveContact(p,cell,now,source);
        }

        public bool TryMove(int p, GridCell destination, double now, string source)
        {
            Tick(now);
            if (!Running || !CanEnter(p, destination)) return false;
            GridCell from = Players[p];
            if (Math.Abs(from.X - destination.X) + Math.Abs(from.Z - destination.Z) != 1) return false;
            Players[p] = destination;
            Emit("player_entered", p, destination, now, source, "from=" + from);
            ResolveContact(p,destination,now,source);
            return true;
        }

        private void ResolveContact(int p,GridCell destination,double now,string source)
        {
            TileState t = At(destination);
            if (t.Phase == TilePhase.Broken) ApplyPenalty(p, destination, now, "hazard_entry");
            if (t.HasCrystal)
            {
                t.HasCrystal = false; Scores[p]++;
                Emit("crystal_collected", p, destination, now, source, "score=" + Scores[p], 0, 0, t.CrystalId);
                RefillCrystals(now);
            }
        }

        public bool HasActiveStomp(int p)
        {
            for (int z = 0; z < Rules.Rows; z++) for (int x = 0; x < Rules.Columns; x++)
                if (Tiles[x, z].Owner == p && Tiles[x, z].Phase != TilePhase.Solid) return true;
            return false;
        }

        public bool TryStomp(int p, double now, string source)
        {
            if (Feet!=null) return false;
            Tick(now);
            return StartCross(p,now,source);
        }

        private bool StartCross(int p, double now, string source)
        {
            if (!Running || p < 0 || p > 1) return false;
            if (StompCharges[p] == 0) { LastStomp[p]=StompResult.NoCharge; return false; }
            GridCell center = Players[p];
            if (At(center).Phase != TilePhase.Solid) { LastStomp[p]=StompResult.UnsafeCenter; return false; }
            var targets = CrossNeighbours(center);
            targets.RemoveAll(c => At(c).Phase != TilePhase.Solid);
            // Preserve other attacks' owners/timers and do not spend a charge on an empty cross.
            if (targets.Count == 0) { LastStomp[p]=StompResult.NoTargets; return false; }
            LastStomp[p]=StompResult.Fired;
            long action = ++nextAction;
            if (StompCharges[p] == Rules.MaxStompCharges) NextChargeAt[p] = now + Rules.RechargeSeconds;
            StompCharges[p]--;
            At(center).CenterPulseAt = now;
            At(center).CenterPulseUntil = now + Rules.BreakDelay;
            Emit("stomp_requested", p, center, now, source,
                "targets=" + targets.Count + ";charges=" + StompCharges[p] + ";center=retained", action, now + Rules.BreakDelay);
            foreach (var c in targets)
            {
                TileState t = At(c);
                t.Phase = TilePhase.Armed; t.Owner = p; t.ActionId = action;
                t.RequestedAt = now; t.ScheduledBreakAt = now + Rules.BreakDelay; t.Source = source;
                Emit("tile_armed", p, c, now, source, "center=" + center, action, t.ScheduledBreakAt);
            }
            return true;
        }

        public List<GridCell> FindPath(int p, GridCell target)
        {
            // Prefer intact routes; explicit dangerous destinations or trapped players can cross holes.
            var safe = FindPath(p, target, false);
            return safe.Count > 0 ? safe : FindPath(p, target, true);
        }

        private List<GridCell> FindPath(int p, GridCell target, bool allowBroken)
        {
            var result = new List<GridCell>();
            if (!CanEnter(p, target) || target.Equals(Players[p])) return result;
            var queue = new Queue<GridCell>();
            var previous = new Dictionary<GridCell, GridCell>();
            GridCell start = Players[p];
            queue.Enqueue(start); previous[start] = start;
            int[] dx = { 1, 0, -1, 0 }, dz = { 0, 1, 0, -1 };
            while (queue.Count > 0)
            {
                GridCell current = queue.Dequeue();
                if (current.Equals(target))
                {
                    while (!current.Equals(start)) { result.Add(current); current = previous[current]; }
                    result.Reverse(); return result;
                }
                for (int i = 0; i < 4; i++)
                {
                    GridCell next = new GridCell(current.X + dx[i], current.Z + dz[i]);
                    if (!CanEnter(p, next) || previous.ContainsKey(next) || (!allowBroken && At(next).Phase == TilePhase.Broken)) continue;
                    previous[next] = current; queue.Enqueue(next);
                }
            }
            return result;
        }

        private void RefillCrystals(double now,bool initial=false)
        {
            int count = 0;
            var choices = new List<GridCell>();
            for (int z = 0; z < Rules.Rows; z++) for (int x = 0; x < Rules.Columns; x++)
            {
                GridCell c = new GridCell(x, z); TileState t = At(c);
                if (t.HasCrystal) count++;
                else if (t.Phase == TilePhase.Solid && !Occupies(0,c) && !Occupies(1,c) &&
                    (!initial || (!c.Equals(ArenaEntrance.Start(0,Rules.Columns,Rules.Rows)) &&
                    !c.Equals(ArenaEntrance.Start(1,Rules.Columns,Rules.Rows))))) choices.Add(c);
            }
            while (count < Rules.CrystalCount && choices.Count > 0)
            {
                int index = random.Next(choices.Count); GridCell c = choices[index]; choices.RemoveAt(index);
                TileState t = At(c); t.HasCrystal = true; t.CrystalId = ++nextCrystal; count++;
                Emit("crystal_spawned", -1, c, now, "system", "", 0, 0, t.CrystalId);
            }
        }

        private void Emit(string type, int player, GridCell cell, double now, string source,
            string detail = "", long action = 0, double scheduled = 0, int crystal = 0)
        {
            if (Occurred == null) return;
            Occurred(new ArenaEvent { Type = type, Player = player, Cell = cell, Time = now,
                Source = source, Detail = detail, ActionId = action, ScheduledAt = scheduled, CrystalId = crystal });
        }
    }
}
