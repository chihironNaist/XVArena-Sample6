using System;

namespace XVArena
{
    // Synthetic positions only. Contacts and attacks go through the same detector as tracked shoes.
    public sealed class SimulatedFeet
    {
        private readonly float span, limitX, limitZ, startZ;
        private float x, z;
        private double takeoff=double.NegativeInfinity, lastTime;
        private const double Duration=.36;

        public SimulatedFeet(int player,int columns,int rows,float cellMetres,double now,bool approach=false)
        {
            float sign=player==0 ? -1 : 1;
            span=Math.Min(.15f,cellMetres*.2f);
            limitX=columns*cellMetres*.5f-span-.01f;
            limitZ=rows*cellMetres*.5f-.01f;
            startZ=(rows-1)*cellMetres*.5f;
            x=sign*(columns-1)*cellMetres*.5f;
            z=sign*((rows-1)*.5f-(approach ? 1 : 0))*cellMetres;
            lastTime=now;
        }

        public FootPair Sample(double now,int dx,int dz,bool jump,bool liftLeft,bool liftRight,bool approach=false)
        {
            float distance=(float)Math.Min(.05,now-lastTime)*2f;
            lastTime=now;
            if (dx!=0 && dz!=0) distance*=.707107f;
            x=Math.Max(-limitX,Math.Min(limitX,x+dx*distance));
            float bound=approach ? startZ : limitZ;
            z=Math.Max(-bound,Math.Min(bound,z+dz*distance));
            if (jump && now-takeoff>=Duration) takeoff=now;
            double t=(now-takeoff)/Duration;
            float height=t<1 ? (float)(.14*4*t*(1-t)) : 0;
            return new FootPair(new FootPoint(x-span,liftLeft ? .14f : height,z),
                                new FootPoint(x+span,liftRight ? .14f : height,z));
        }
    }
}
