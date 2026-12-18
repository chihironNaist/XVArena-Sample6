using System;

namespace XVArena
{
    public enum RoundPhase { Title, Countdown, Playing }

    // The lobby has its own clock. Neither waiting nor the countdown spends round time.
    public sealed class ArenaEntrance
    {
        public const double HoldSeconds=.5;
        private readonly double[] arrived={double.NaN,double.NaN};
        private double countdownAt,last=double.NaN;
        public RoundPhase Phase { get; private set; }
        public bool IsRematchCountdown { get; private set; }
        public int Number { get; private set; }
        public float Fraction { get; private set; }
        public float Progress(int player) => double.IsNaN(arrived[player]) ? 0 :
            (float)Math.Min(1,(last-arrived[player])/HoldSeconds);

        public static GridCell Start(int p,int columns,int rows) =>
            p==0 ? new GridCell(0,0) : new GridCell(columns-1,rows-1);

        public static bool OnPad(FootTracker tracker,GridCell pad) =>
            tracker.Sample.Tracked && tracker.Left.Equals(pad) && tracker.Right.Equals(pad);

        // The operator has already requested a new round. Skip the two-pad hold.
        public static ArenaEntrance Rematch(double now) => new ArenaEntrance
        {
            Phase=RoundPhase.Countdown, IsRematchCountdown=true, countdownAt=now, Number=3
        };

        // Until calibration Height is the raw marker Y. Require four distinct, quiet
        // shoes at the correct pads. C remains available for asymmetric marker mounts.
        private readonly FootPoint[] reference=new FootPoint[4];
        private double quietSince=double.NaN,observedAt=double.NaN;
        public bool CanCalibrate(double now,FootPair blue,FootPair orange,int columns,int rows,float cell)
        {
            bool Inside(FootPoint p,int player)
            {
                var c=Start(player,columns,rows);
                double x=p.X/cell+columns*.5,z=p.Z/cell+rows*.5;
                return x>=c.X && x<c.X+1 && z>=c.Z && z<c.Z+1;
            }
            float Distance2(FootPoint a,FootPoint b)
            {
                float x=a.X-b.X,y=a.Height-b.Height,z=a.Z-b.Z;
                return x*x+y*y+z*z;
            }
            bool Present(FootPair pair,int p) => pair.Tracked && Inside(pair.Left,p) && Inside(pair.Right,p) &&
                Math.Abs(pair.Left.Height-pair.Right.Height)<=.06f && Distance2(pair.Left,pair.Right)>=.0001f;
            if (!Present(blue,0) || !Present(orange,1))
            { quietSince=double.NaN; return false; }
            bool restart=double.IsNaN(quietSince) || now<observedAt || now-observedAt>.20 ||
                Distance2(blue.Left,reference[0])>.0004f || Distance2(blue.Right,reference[1])>.0004f ||
                Distance2(orange.Left,reference[2])>.0004f || Distance2(orange.Right,reference[3])>.0004f;
            observedAt=now;
            if (restart)
            {
                reference[0]=blue.Left; reference[1]=blue.Right;
                reference[2]=orange.Left; reference[3]=orange.Right;
                quietSince=now;
            }
            return now-quietSince>=HoldSeconds;
        }

        public void Update(double now,bool first,bool second)
        {
            if (Phase==RoundPhase.Playing) return;
            if (IsRematchCountdown)
            {
                if (first && second) { AdvanceCountdown(now); return; }
                // Tracking was lost. Fall back to the normal start procedure.
                IsRematchCountdown=false;
                Phase=RoundPhase.Title;
            }
            if (now<last || now-last>1.1)
            {
                arrived[0]=arrived[1]=double.NaN;
                Phase=RoundPhase.Title;
            }
            last=now;
            for(int p=0;p<2;p++)
            {
                if (!(p==0 ? first : second)) arrived[p]=double.NaN;
                else if (double.IsNaN(arrived[p])) arrived[p]=now;
            }
            if (Progress(0)<1 || Progress(1)<1)
            {
                Phase=RoundPhase.Title;
                Number=0;
                Fraction=0;
                return;
            }
            if (Phase==RoundPhase.Title)
            {
                Phase=RoundPhase.Countdown;
                countdownAt=now;
            }
            AdvanceCountdown(now);
        }

        private void AdvanceCountdown(double now)
        {
            double elapsed=now-countdownAt;
            if (elapsed>=3)
            {
                Phase=RoundPhase.Playing;
                IsRematchCountdown=false;
                Number=0;
                return;
            }
            Number=3-(int)elapsed;
            Fraction=(float)(elapsed-(int)elapsed);
        }
    }

    // Measure horizontal travel separately for each shoe. Ignore standing jitter and
    // vertical-only jumps. A foot carried through the air emits only on contact.
    public sealed class WalkEmitter
    {
        private FootPoint anchor;
        private bool valid;
        private double lastSeen, lastPulse;
        public void Clear() { valid=false; }

        public bool Step(FootPoint point,bool down,double now,float cellSize)
        {
            if (!point.Valid) { Clear(); return false; }
            if (!valid || now-lastSeen>.25 || now<lastSeen)
            {
                valid=down;
                anchor=point;
                lastSeen=now;
                lastPulse=double.NegativeInfinity;
                return false;
            }
            lastSeen=now;
            if (!down) return false;
            float x=point.X-anchor.X, z=point.Z-anchor.Z;
            float distance=Math.Min(.14f,cellSize*.2f);
            if (x*x+z*z<distance*distance) return false;
            anchor=point;
            if (now-lastPulse<.16) return false;
            lastPulse=now;
            return true;
        }
    }
}
