using System;

namespace XVArena
{
    public enum ArenaInputMode { MouseKeyboard, SimulatedFeet, VICON }
    public enum JumpPhase { Waiting, Ready, Lifting, Flying, Landing }
    public enum JumpResult
    {
        None, Landed, Split, SingleFoot, LiftSkew, Low, Short, LandingSkew,
        ChangedSupport, Timeout, Lost, SampleGap, Outside, SettingsChanged
    }

    // Board-local metres. Height is measured relative to this shoe's standing position.
    public readonly struct FootPoint
    {
        public readonly float X, Height, Z;
        public FootPoint(float x, float height, float z) { X=x; Height=height; Z=z; }
        public bool Valid => IsFinite(X) && IsFinite(Height) && IsFinite(Z);
        private static bool IsFinite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
    }

    public readonly struct FootPair
    {
        public readonly FootPoint Left, Right;
        public readonly bool Tracked;
        public readonly long? Frame;
        public readonly double? CaptureTime;
        public FootPair(FootPoint left, FootPoint right, long? frame=null, double? captureTime=null)
        {
            Left=left; Right=right; Tracked=left.Valid && right.Valid;
            Frame=frame; CaptureTime=captureTime;
        }
    }

    [Serializable]
    public sealed class JumpSettings
    {
        public float groundMetres = .03f;
        public float jumpMetres = .08f;
        public float stableSeconds = .12f;
        public float maxFootSkewSeconds = .12f;
        public float minAirSeconds = .08f;
        public float maxJumpSeconds = .8f;
        public float maxGapSeconds = .12f;
        public float LiftMetres => groundMetres + .01f;

        public void Validate()
        {
            bool Positive(float value) => value>0 && value<float.PositiveInfinity;
            if (!Positive(groundMetres) || !Positive(jumpMetres) || jumpMetres<=LiftMetres ||
                !Positive(stableSeconds) || !Positive(maxFootSkewSeconds) || !Positive(minAirSeconds) ||
                !Positive(maxJumpSeconds) || maxJumpSeconds<=minAirSeconds || !Positive(maxGapSeconds))
                throw new ArgumentOutOfRangeException("Invalid two-foot jump thresholds.");
        }
    }

    // One detector per player. A lost pair, stale frame or invalid gesture disarms until
    // the next stable two-foot stance. Never infer a jump from missing observations.
    public sealed class FootTracker
    {
        public JumpPhase Phase { get; private set; }
        public JumpResult LastJump { get; private set; }
        public float LastPeakMetres { get; private set; }
        public double LastAirSeconds { get; private set; }
        public bool LeftDown => leftDown;
        public bool RightDown => rightDown;
        public bool BothOnBoard { get; private set; }
        private float peak;
        private readonly JumpSettings settings;
        private readonly int columns, rows;
        private readonly float cellSize;
        private double stoodAt, liftAt, airAt, landAt, lastSample;
        private bool leftDown, rightDown, reachedHeight, firstLandingLeft;
        private static readonly GridCell None = new GridCell(-1,-1);
        public GridCell Left { get; private set; }
        public GridCell Right { get; private set; }
        public GridCell Center { get; private set; }
        public FootPair Sample { get; private set; }
        public bool OnBoard => Center.X >= 0;
        public bool SplitLanding { get; private set; }
        public bool Touches(GridCell c) => c.X >= 0 && (Left.Equals(c) || Right.Equals(c));

        public FootTracker(JumpSettings settings, int columns, int rows, float cellSize)
        {
            settings.Validate();
            if (!(cellSize > 0)) throw new ArgumentOutOfRangeException(nameof(cellSize));
            this.settings=settings; this.columns=columns; this.rows=rows; this.cellSize=cellSize;
            Reset();
        }

        public void Reset()
        {
            LastJump=JumpResult.None;
            LastPeakMetres=0;
            LastAirSeconds=0;
            ClearPose();
        }

        // Do not mix thresholds within a jump or fabricate new tile entries by clearing the pose.
        public void SettingsChanged() => Finish(JumpResult.SettingsChanged,lastSample);

        private void ClearPose()
        {
            Sample=default;
            Center=Left=Right=None;
            leftDown=rightDown=SplitLanding=BothOnBoard=false;
            lastSample=double.NegativeInfinity;
            Disarm();
        }

        private void Disarm()
        {
            Phase=JumpPhase.Waiting;
            stoodAt=double.NaN;
            reachedHeight=false;
            peak=0;
        }

        // Keep the last completed attempt visible through subsequent idle / missing frames.
        private void Finish(JumpResult result, double now)
        {
            if (Phase==JumpPhase.Lifting || Phase==JumpPhase.Flying || Phase==JumpPhase.Landing)
            {
                LastJump=result;
                LastPeakMetres=peak;
                LastAirSeconds=Phase==JumpPhase.Lifting ? 0 :
                    Math.Max(0,(Phase==JumpPhase.Landing ? landAt : now)-airAt);
            }
            Disarm();
        }

        private GridCell Cell(float x, float z)
        {
            double cx=x/cellSize+columns*.5, cz=z/cellSize+rows*.5;
            return cx>=0 && cz>=0 && cx<columns && cz<rows ? new GridCell((int)cx,(int)cz) : None;
        }

        // Lobby preview updates contacts without arming a gesture or touching the simulation.
        public void Preview(FootPair pair)
        {
            if (!pair.Tracked) { ClearPose(); return; }
            ReadPose(pair);
        }

        private void ReadPose(FootPair pair)
        {
            Sample=pair;
            SplitLanding=false;
            var l=pair.Left; var r=pair.Right;
            var lc=Cell(l.X,l.Z); var rc=Cell(r.X,r.Z);
            // Hysteresis keeps a resting foot from repeatedly entering the same tile.
            leftDown=l.Height<=(leftDown ? settings.LiftMetres : settings.groundMetres);
            rightDown=r.Height<=(rightDown ? settings.LiftMetres : settings.groundMetres);
            Left=leftDown ? lc : None;
            Right=rightDown ? rc : None;
            Center=Cell((l.X+r.X)*.5f,(l.Z+r.Z)*.5f);
            BothOnBoard=lc.X>=0 && rc.X>=0;
        }

        public bool Update(FootPair pair, double now)
        {
            if (!pair.Tracked) { Finish(JumpResult.Lost,lastSample); ClearPose(); return false; }
            if (now-lastSample > settings.maxGapSeconds || now<lastSample) Finish(JumpResult.SampleGap,lastSample);
            lastSample=now;
            ReadPose(pair);
            var l=pair.Left; var r=pair.Right;
            if (!BothOnBoard) { Finish(JumpResult.Outside,now); return false; }

            bool both=leftDown && rightDown, neither=!leftDown && !rightDown;
            if (Phase==JumpPhase.Waiting)
            {
                if (!both) stoodAt=double.NaN;
                else if (double.IsNaN(stoodAt)) stoodAt=now;
                else if (now-stoodAt>=settings.stableSeconds) Phase=JumpPhase.Ready;
                return false;
            }
            if (Phase==JumpPhase.Ready)
            {
                if (both) return false;
                liftAt=now;
                Phase=JumpPhase.Lifting;
            }
            if (now-liftAt>settings.maxJumpSeconds) { Finish(JumpResult.Timeout,now); return false; }
            if (Phase==JumpPhase.Lifting)
            {
                if (both || now-liftAt>settings.maxFootSkewSeconds)
                { Finish(both || !neither ? JumpResult.SingleFoot : JumpResult.LiftSkew,now); return false; }
                if (!neither) return false;
                airAt=now;
                Phase=JumpPhase.Flying;
            }
            if (Phase==JumpPhase.Flying)
            {
                if (neither)
                {
                    float lower=Math.Min(l.Height,r.Height);
                    peak=Math.Max(peak,lower);
                    if (lower>=settings.jumpMetres) reachedHeight=true;
                    return false;
                }
                if (!reachedHeight || now-airAt<settings.minAirSeconds)
                { Finish(!reachedHeight ? JumpResult.Low : JumpResult.Short,now); return false; }
                landAt=now;
                firstLandingLeft=leftDown;
                Phase=JumpPhase.Landing;
            }
            if (!(firstLandingLeft ? leftDown : rightDown))
            { Finish(JumpResult.ChangedSupport,now); return false; }
            if (now-landAt>settings.maxFootSkewSeconds)
            { Finish(JumpResult.LandingSkew,now); return false; }
            if (!both) return false;
            SplitLanding=!Left.Equals(Right);
            Finish(SplitLanding ? JumpResult.Split : JumpResult.Landed,now);
            stoodAt=now;
            return !SplitLanding;
        }
    }
}
