using UnityEngine;
using XVArena;

namespace XVArenaIntegration
{
    // Put RBScript on four dedicated transforms. The plugin supplies Unity axes and metres.
    // This adapter is the sole consumer of Transform.hasChanged on these four objects.
    public sealed class ViconInputManager : ArenaFootSource
    {
        [Tooltip("Board centre in the tracking space. Local +Z points toward increasing rows. Unit scale.")]
        public Transform floorOrigin;
        public Transform p1Left, p1Right, p2Left, p2Right;
        [Min(.01f)] public float staleSeconds = .10f;
        [Tooltip("Enable when the receiver also calls ReportFrame with visibility and capture metadata.")]
        public bool requireFrameReport;

        private readonly Vector3[] points = new Vector3[4];
        private readonly float[] zero = new float[4];
        private readonly Transform[] lastTargets = new Transform[4];
        private readonly double[] updated = new double[4];
        private readonly FootSignal[] signals = new FootSignal[4];
        private readonly double?[] ages = new double?[4];
        private long? frame;
        private double? captureTime;
        private int visible;
        private double receivedAt = double.NegativeInfinity;
        private bool calibrated;

        public override bool? Calibrated => calibrated;
        public override long? ReportedFrame => requireFrameReport ? frame : null;
        public override ShoeReading GetReading(int index)
        {
            var signal=signals[index];
            return signal==FootSignal.Live
                ? new ShoeReading(signal,points[index],calibrated ? (float?)Shoe(index).Height : null,ages[index])
                : new ShoeReading(signal,age:ages[index]);
        }

        // Optional receiver hook. Bits 0..3 = P1L, P1R, P2L, P2R. Call after updating
        // transforms on the main thread for each fresh frame, including occluded frames.
        public void ReportFrame(long frameNumber, double? seconds, int visibleMask)
        {
            if (frame==frameNumber) return;
            frame=frameNumber; captureTime=seconds; visible=visibleMask;
            receivedAt=Time.realtimeSinceStartupAsDouble;
        }

        private void OnDisable()
        {
            calibrated=false;
            frame=null; captureTime=null; receivedAt=double.NegativeInfinity;
            System.Array.Clear(lastTargets,0,lastTargets.Length);
            System.Array.Clear(signals,0,signals.Length);
            System.Array.Clear(ages,0,ages.Length);
        }

        private FootSignal ReadPoint(int index, Transform target, double now, bool duplicate)
        {
            ages[index]=null;
            if (!floorOrigin) return FootSignal.MissingOrigin;
            if (!target) return FootSignal.Unassigned;
            if (duplicate) return FootSignal.Duplicate;
            if (!target.gameObject.activeInHierarchy) return FootSignal.Disabled;
            if (target!=lastTargets[index])
            {
                lastTargets[index]=target;
                updated[index]=double.NegativeInfinity;
                target.hasChanged=false;
                calibrated=false;
                return FootSignal.Waiting;
            }
            if (requireFrameReport)
            {
                if (!frame.HasValue) return FootSignal.Waiting;
                ages[index]=System.Math.Max(0,now-receivedAt);
                if (now-receivedAt>staleSeconds) return FootSignal.Stale;
                if ((visible & (1<<index))==0) return FootSignal.Occluded;
            }
            else
            {
                if (target.hasChanged)
                {
                    updated[index]=now;
                    target.hasChanged=false;
                }
                if (double.IsNegativeInfinity(updated[index])) return FootSignal.Waiting;
                ages[index]=System.Math.Max(0,now-updated[index]);
                if (now-updated[index]>staleSeconds) return FootSignal.Stale;
            }
            points[index]=floorOrigin.InverseTransformPoint(target.position);
            return float.IsFinite(points[index].sqrMagnitude) ? FootSignal.Live : FootSignal.Invalid;
        }

        private int Poll(double now)
        {
            signals[0]=ReadPoint(0,p1Left,now,p1Left==p1Right || p1Left==p2Left || p1Left==p2Right);
            signals[1]=ReadPoint(1,p1Right,now,p1Right==p1Left || p1Right==p2Left || p1Right==p2Right);
            signals[2]=ReadPoint(2,p2Left,now,p2Left==p1Left || p2Left==p1Right || p2Left==p2Right);
            signals[3]=ReadPoint(3,p2Right,now,p2Right==p1Left || p2Right==p1Right || p2Right==p2Left);
            // Bad wiring still blocks both pairs, but the operator can identify the bad slot.
            foreach (var signal in signals)
                if (signal==FootSignal.Unassigned || signal==FootSignal.Duplicate) return 0;
            int valid=0;
            if (signals[0]==FootSignal.Live && signals[1]==FootSignal.Live) valid|=1;
            if (signals[2]==FootSignal.Live && signals[3]==FootSignal.Live) valid|=2;
            return valid;
        }

        public override bool Calibrate(double now)
        {
            if (Poll(now)!=3) return false;
            // Distinct objects can all report the same placeholder pose before tracking starts.
            for(int i=0;i<4;i++)
                for(int j=0;j<i;j++)
                    if ((points[i]-points[j]).sqrMagnitude<.0001f) return false;
            for(int i=0;i<4;i++) zero[i]=points[i].y;
            calibrated=true;
            return true;
        }

        private FootPoint Shoe(int i) => new FootPoint(points[i].x,points[i].y-zero[i],points[i].z);
        private FootPair Pair(int i) => new FootPair(Shoe(i),Shoe(i+1),
            requireFrameReport ? frame : null, requireFrameReport ? captureTime : null);

        public override void ReadFeet(double now, out FootPair first, out FootPair second)
        {
            int valid=Poll(now);
            first=calibrated && (valid&1)!=0 ? Pair(0) : default;
            second=calibrated && (valid&2)!=0 ? Pair(2) : default;
        }
    }
}
