using UnityEngine;

namespace XVArena
{
    public enum FootSignal
    {
        Unknown, Live, Waiting, Stale, Occluded, Unassigned, Disabled,
        MissingOrigin, Duplicate, Invalid
    }

    // Raw is board-local in metres, before subtracting the standing shoe offset.
    public readonly struct ShoeReading
    {
        public readonly FootSignal Signal;
        public readonly Vector3 Raw;
        public readonly float? Height;
        public readonly double? Age;
        public ShoeReading(FootSignal signal, Vector3 raw=default, float? height=null, double? age=null)
        { Signal=signal; Raw=raw; Height=height; Age=age; }
    }

    // Equipment lives outside the portable game assembly. Invalid pairs are default(FootPair).
    public abstract class ArenaFootSource : MonoBehaviour
    {
        public abstract bool Calibrate(double now);
        public abstract void ReadFeet(double now, out FootPair first, out FootPair second);

        // Optional, read-only snapshots of the last poll. Order: P1 L/R, P2 L/R.
        public virtual ShoeReading GetReading(int index) => default;
        public virtual bool? Calibrated => null;
        public virtual long? ReportedFrame => null;
    }
}
