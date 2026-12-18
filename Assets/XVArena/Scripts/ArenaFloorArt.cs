using System;
using System.Collections.Generic;
using UnityEngine;

namespace XVArena
{
    // The two edges meeting the blue start cell (C0_R0) in board coordinates.
    public enum TitleEntrance { BlueLeftEdge, BlueBottomEdge }

    // One ordered vertex-colour mesh in the floor camera, also visible through Floor Output.
    // All drawing coordinates are board-local metres. The second coordinate is Unity Z.
    internal sealed class ArenaFloorArt : IDisposable
    {
        private const float Tau=6.2831853f;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly MeshRenderer surface;
        private readonly List<Vector3> points=new List<Vector3>(24000);
        private readonly List<Color32> colors=new List<Color32>(24000);
        private readonly List<int> indices=new List<int>(48000);
        private readonly float width,height,unit;
        private readonly Color[] team;
        private readonly Vector2[] pads=new Vector2[2];
        private Vector2 origin,up=V(0,1);
        private static readonly Color Ice=new Color(.59f,.94f,1);
        private static readonly Color Gold=new Color(1,.78f,.35f);
        private static readonly Color White=Color.white;
        private static readonly Color Night=new Color(.02f,.03f,.12f);
        private static readonly Color Iris=new Color(.52f,.42f,1);
        private readonly WalkEmitter[] feet={new WalkEmitter(),new WalkEmitter(),new WalkEmitter(),new WalkEmitter()};
        private struct Wave { public Vector2 origin; public double time; public int player; }
        private readonly Wave[] waves=new Wave[16];
        private int cursor;
        private readonly Vector2[] stars=new Vector2[380];

        public ArenaFloorArt(Transform root,int columns,int rows,float cell,Color[] team)
        {
            this.team=team;
            unit=cell; width=columns*cell; height=rows*cell;
            pads[1]=new Vector2((width-cell)*.5f,(height-cell)*.5f);
            pads[0]=-pads[1];
            var random=new System.Random(6241);
            for(int i=0;i<stars.Length;i++)
                stars[i]=new Vector2((float)random.NextDouble()-.5f,(float)random.NextDouble()-.5f);
            mesh=new Mesh { name="Star Harvest - floor graphics" };
            mesh.MarkDynamic();
            material=new Material(Resources.Load<Shader>("XVArenaLight"));
            surface=ArenaGeometry.Make("Title, countdown and footsteps",root,mesh,material,
                new Vector3(0,.32f,0),Vector3.one);
            surface.enabled=false;
        }

        public void Reset()
        {
            foreach (var foot in feet) foot.Clear();
            for(int i=0;i<waves.Length;i++) waves[i].time=double.NegativeInfinity;
            surface.enabled=false;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(surface.gameObject);
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(mesh);
        }

        private static Color Alpha(Color color,float opacity)
        { color.a=opacity; return color; }
        private static Vector2 V(float x,float y) => new Vector2(x,y);
        private static Vector2 Radial(float angle) => V(Mathf.Cos(angle),Mathf.Sin(angle));
        // The horizontal axis is the viewer's right. A half turn never mirrors text.
        private void View(Vector2 anchor,Vector2 forward)
        { origin=anchor; up=forward; }
        private void Point(Vector2 point,Color color)
        {
            points.Add(new Vector3(origin.x+up.y*point.x+up.x*point.y,0,
                origin.y-up.x*point.x+up.y*point.y));
            colors.Add(color);
        }
        private void Triangle(int i,int j,int k)
        { indices.Add(i);indices.Add(j);indices.Add(k); }
        private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color from,Color to)
        {
            int k=points.Count;
            Point(a,from);Point(b,from);Point(c,to);Point(d,to);
            Triangle(k,k+1,k+2); Triangle(k,k+2,k+3);
        }
        private void Line(Vector2 a,Vector2 b,float thickness,Color color)
        {
            Vector2 d=(b-a).normalized;
            Vector2 n=V(-d.y,d.x)*(thickness*.5f);
            Quad(a-n,a+n,b+n,b-n,color,color);
        }
        private void Disk(Vector2 center,float size,Color inside,Color outside,int count=20)
        {
            int k=points.Count;
            Point(center,inside);
            for(int i=0;i<=count;i++)
            {
                Point(center+Radial(Tau*i/count)*size,outside);
                if(i>0) Triangle(k,k+i,k+i+1);
            }
        }
        private void Glow(Vector2 center,float radius,Color light,float opacity,int count=20)
        { Disk(center,radius,Alpha(light,opacity),Alpha(light,0),count); }

        private void Arc(Vector2 center,float radius,float thickness,Color color,float fraction=1,float start=0)
        {
            int count=Math.Max(2,(int)(64*fraction));
            for(int i=0;i<=count;i++)
            {
                Vector2 v=Radial(start+Tau*fraction*i/count);
                int k=points.Count;
                Point(center+v*radius,color);
                Point(center+v*(radius-thickness),color);
                if (i>0) { Triangle(k-2,k-1,k); Triangle(k-1,k,k+1); }
            }
        }
        private void Spark(Vector2 pos,float radius,Color tint)
        {
            Glow(pos,radius*1.4f,tint,.32f,12);
            Vector2 u=V(radius,0),v=V(0,radius);
            Quad(pos-u,pos+v*.15f,pos+u,pos-v*.15f,tint,tint);
            Quad(pos-v,pos+u*.15f,pos+v,pos-u*.15f,White,tint);
            Disk(pos,radius*.1f,White,White,8);
        }

        private void Sky(float w,float h,float t)
        {
            Quad(V(-w,-h),V(w,-h),V(w,h),V(-w,h),new Color(.015f,.05f,.14f),new Color(.045f,.035f,.15f));
            // Overlapping halos form a tilted, irregular band behind the logo.
            for(int i=0;i<17;i++)
            {
                float q=i/16f-.5f;
                Vector2 at=V(w*q,h*(q*.58f+.08f*Mathf.Sin(17*q)));
                Glow(at,h*(.22f+.12f*Mathf.Cos(i*4)),i%3==0 ? new Color(.08f,.45f,.76f) : Iris,.13f);
            }
            Glow(V(-.30f*w,.33f*h),.4f*h,new Color(.1f,.39f,.87f),.15f);
            Glow(V(.32f*w,-.33f*h),.46f*h,new Color(.72f,.19f,.78f),.15f);
            float scale=Math.Min(w,h);
            for (int i=0;i<stars.Length;i++)
            {
                var p=V(stars[i].x*w,stars[i].y*h);
                float b=.62f+.3f*Mathf.Sin(t*(.8f+.1f*(i%7))+i*3.89f);
                var hue=i%6==0 ? Gold : i%3==1 ? Ice : White;
                float r=scale*(.00055f+(i%7)*.00020f);
                if (i%19==0) Spark(p,scale*.009f*b,hue);
                else Disk(p,r,Alpha(hue,b),Alpha(hue,b*.35f),6);
            }
            // Each streak has a different path, length and quiet interval.
            for (int i=0;i<7;i++)
            {
                float age=t/(3.6f+.43f*i)+i*.377f;
                float pass=Mathf.Floor(age);
                float f=(age-pass)*2.2f;
                if(f>=1) continue;
                float slope=.44f+.07f*(i%4);
                float x=w*(.55f-f*1.25f);
                float z=h*(.42f*Mathf.Sin(1.8f*pass+4.9f*i+.7f))+x*slope;
                var head=V(x,z);
                var tail=head+V(1,slope)*scale*(.10f+.027f*i);
                Color hue=i%3==0 ? Gold : i%3==1 ? Ice : new Color(.83f,.71f,1);
                Vector2 cross=V(-slope,1)*scale;
                for (int j=0;j<3;j++)
                {
                    float d=j==0 ? .009f : j==1 ? .003f : .0012f;
                    Quad(head-cross*d,head+cross*d,tail,tail,Alpha(hue,j==0 ? .1f : j==1 ? .38f : .95f),Alpha(hue,0));
                }
                Spark(head,.013f*scale,hue);
            }
        }

        // A small monoline alphabet, defined as connected paths in an 8 x 10 grid.
        private static string Glyph(char c) => c switch
        {
            'A'=>"003A5A80 1373", 'B'=>"000A7A89867505 7584817000",
            'C'=>"8A1A09011080", 'D'=>"000A6A88826000", 'E'=>"8A0A0080 0575",
            'F'=>"000A8A 0575", 'G'=>"8A1A09011070818444", 'H'=>"0A00 8A80 0585",
            'I'=>"2A6A 4A40 2060", 'J'=>"0A8A 7A71601001", 'K'=>"0A00 8A04 3580",
            'L'=>"0A0080", 'M'=>"000A458A80", 'N'=>"000A808A",
            'O'=>"1A7A8981701001091A", 'P'=>"000A7A89867505",
            'Q'=>"1A7A8981701001091A 4380", 'R'=>"000A7A89867505 4480",
            'S'=>"8A1A0906157584817000", 'T'=>"0A8A 4A40", 'U'=>"0A011070818A",
            'V'=>"0A30508A", 'W'=>"0A2045608A", 'X'=>"0A80 008A", 'Y'=>"0A458A 4540",
            'Z'=>"0A8A0080", '1'=>"184A40 1070", '2'=>"091A7A89867515040080",
            '3'=>"0A7A898675 257584817000", '/'=>"108A", '+'=>"4149 1585",
            _=>""
        };
        private static Vector2 GlyphPoint(string path,int i)
        {
            int Decode(char c) => c=='A' ? 10 : c-'0';
            return V(Decode(path[i])*.10f,Decode(path[i+1])*.10f);
        }
        private static Vector2 Normal(Vector2 d) => V(-d.y,d.x).normalized;
        private static Vector2 Join(Vector2 a,Vector2 b)
        {
            var n=(a+b).normalized;
            return n/Math.Max(.48f,Vector2.Dot(n,a));
        }
        private void Word(string word,Vector2 center,float size,float weight,Color bottom,Color top,
                          float spacing=1.18f,float slant=0)
        {
            Vector2 baseLine=center-V(((word.Length-1)*spacing+.8f)*.5f,.5f)*size;
            for(int ch=0;ch<word.Length;ch++)
            {
                var path=Glyph(word[ch]);
                var origin=baseLine+V(ch*spacing*size,0);
                bool begin=true;
                Vector2 joint=default;
                for(int i=0;i+1<path.Length;)
                {
                    if (path[i]==' ') { i++; begin=true; continue; }
                    var a=GlyphPoint(path,i);
                    i+=2;
                    if (i>=path.Length || path[i]==' ') continue;
                    var b=GlyphPoint(path,i);
                    bool end=i+2>=path.Length || path[i+2]==' ';
                    var d=(b-a).normalized;
                    var n=Normal(d);
                    var startJoint=begin ? n : joint;
                    joint=end ? n : Join(n,Normal(GlyphPoint(path,i+2)-b));
                    float half=weight*.5f;
                    if (begin) a-=d*half;
                    if (end) b+=d*half;
                    var tintA=Color.Lerp(bottom,top,a.y);
                    var tintB=Color.Lerp(bottom,top,b.y);
                    Vector2 Map(Vector2 v) => origin+V(v.x+slant*(v.y-.5f),v.y)*size;
                    Quad(Map(a-startJoint*half),Map(a+startJoint*half),
                        Map(b+joint*half),Map(b-joint*half),tintA,tintB);
                    begin=false;
                }
            }
        }

        private void Headline(string text,float y,float size,float spacing,Color baseTint)
        {
            Word(text,V(0,y-size*.085f),size,.254f,Night,Night,spacing,.14f);
            Word(text,V(0,y-size*.047f),size,.205f,new Color(.13f,.20f,.68f),Iris,spacing,.14f);
            Word(text,V(0,y),size,.175f,baseTint,White,spacing,.14f);
        }

        private void Title(float span,float t,ArenaInputMode mode,bool calibrating)
        {
            // Open orbital arcs, a gold star and a two-line, slanted wordmark.
            Glow(Vector2.zero,span*.52f,Night,.7f);
            for(int j=0;j<2;j++)
            {
                Vector2 prev=default;
                for(int i=0;i<=112;i++)
                {
                    float a=Tau*(.025f+.93f*i/112f)+j*3.12f;
                    float x=Mathf.Cos(a)*(.514f-.023f*j);
                    var p=V(x,Mathf.Sin(a)*(.154f-.024f*j)+x*.24f)*span;
                    if (i>0) Line(prev,p,span*.00135f,Alpha(j==0 ? Ice : Iris,.38f*Mathf.Sin(i*Tau/224)));
                    prev=p;
                }
            }
            Headline("STAR",span*.070f,span*.144f,1.29f,Ice);
            Headline("HARVEST",-span*.095f,span*.108f,1.205f,new Color(.55f,.66f,1));
            Spark(V(.345f,.152f)*span,span*(.048f+.004f*Mathf.Sin(t*1.9f)),Gold);
            Spark(V(-.447f,-.036f)*span,span*.024f,Ice);
            Spark(V(.45f,-.147f)*span,span*.014f,White);
            string prompt=calibrating ? "STAND STILL ON YOUR COLOR" :
                mode==ArenaInputMode.VICON ? "BOTH FEET ON YOUR COLOR" :
                mode==ArenaInputMode.SimulatedFeet ? "P1  HOLD S   /   P2  HOLD UP" : "CLICK PADS   /   S + UP";
            float y=-span*.214f;
            Word(prompt,V(0,y),span*.020f,.119f,Ice,White);
            for(int side=-1;side<=1;side+=2)
                Line(V(.36f*side,-.214f)*span,V(.45f*side,-.214f)*span,span*.0017f,Alpha(Ice,.55f));
        }

        private void Pad(int p,float progress,float t)
        {
            Vector2 center=Vector2.zero;
            var color=team[p];
            bool ready=progress>=1;
            float half=unit*.46f;
            Glow(center,.79f*unit,color,ready ? .58f : .29f);
            Quad(center+V(-half,-half),center+V(half,-half),center+V(half,half),center+V(-half,half),
                Alpha(color,ready ? .66f : .12f),Alpha(color,ready ? .32f : .04f));
            for(int i=0;i<4;i++)
            {
                Vector2 d=Radial(Tau*i/4);
                Vector2 n=V(-d.y,d.x);
                Vector2 corner=center+(n+d)*half;
                Line(corner,corner-n*unit*.25f,unit*.044f,color);
                Line(corner,corner-d*unit*.25f,unit*.044f,color);
            }
            float radius=unit*(ready ? .39f : .352f+.014f*Mathf.Sin(t*3));
            Arc(center,radius,.022f*unit,Alpha(color,.74f));
            if(progress>0) Arc(center,radius,.044f*unit,White,progress,Tau*.25f);
            if (!ready)
            {
                for(int i=-1;i<=1;i+=2)
                {
                    var pos=center+V(i*.13f*unit,0);
                    Line(pos-V(0,.124f*unit),pos+V(0,.063f*unit),.08f*unit,Alpha(color,.63f));
                    Disk(pos+V(0,.13f*unit),.062f*unit,Alpha(color,.7f),Alpha(color,.45f));
                }
            }
        }

        private void Marker(FootPoint point,int player,bool down)
        {
            if(Math.Abs(point.X)>width*.5f || Math.Abs(point.Z)>height*.5f) return;
            var at=V(point.X,point.Z);
            var tint=down ? team[player] : White;
            Glow(at,.22f*unit,tint,.45f);
            Disk(at,.108f*unit,Night,Night);
            Disk(at,(down ? .085f : .048f)*unit,White,tint);
        }

        private void Countdown(ArenaEntrance entrance)
        {
            float r=.164f*Math.Min(width,height);
            Disk(Vector2.zero,r*1.32f,Alpha(Night,.97f),Alpha(Night,.84f),64);
            Arc(Vector2.zero,r,r*.028f,Alpha(Ice,.32f));
            Arc(Vector2.zero,r,r*.067f,Ice,1-entrance.Fraction,Tau*.25f);
            Spark(Radial((.25f-entrance.Fraction)*Tau)*r,.099f*r,Gold);
            string number=entrance.Number==3 ? "3" : entrance.Number==2 ? "2" : "1";
            Word(number,Vector2.zero,r*(1.0f+.18f*(1-entrance.Fraction)),.17f,Gold,White,1.2f,.08f);
        }

        private void ResultBanner(RoundResult result,float span)
        {
            bool draw=result==RoundResult.Draw;
            Color color=draw ? Gold : result==RoundResult.P1 ? team[0] : team[1];
            string text=draw ? "DRAW" : result==RoundResult.P1 ? "WINNER P1" : "WINNER P2";
            float halfWidth=(draw ? .34f : .5f)*span;
            float halfHeight=.118f*span;
            // Leave the final board visible around the text, with a dark backing over the tiles.
            void Plate(float w,float h,Color bottom,Color top)
            {
                float inset=h*.48f;
                Color middle=Color.Lerp(bottom,top,.5f);
                Quad(V(-w+inset,-h),V(w-inset,-h),V(w,0),V(-w,0),bottom,middle);
                Quad(V(-w,0),V(w,0),V(w-inset,h),V(-w+inset,h),middle,top);
            }
            Plate(halfWidth,halfHeight,color,Color.Lerp(color,White,.45f));
            Plate(halfWidth-span*.006f,halfHeight-span*.005f,Night,new Color(.065f,.10f,.23f));
            Headline(text,0,span*(draw ? .109f : .081f),1.20f,color);
            Spark(V(0,halfHeight),span*.038f,Gold);
        }

        private void Step(int shoe,FootPoint sample,bool down,double now)
        {
            if (Math.Abs(sample.X)>width*.5f || Math.Abs(sample.Z)>height*.5f)
            { feet[shoe].Clear(); return; }
            if (!feet[shoe].Step(sample,down,now,unit)) return;
            waves[cursor]=new Wave{ origin=V(sample.X,sample.Z),time=now,player=shoe/2 };
            cursor=(cursor+1)%waves.Length;
        }

        private void Walking(double now,ArenaSimulation game,Vector3[] drawn)
        {
            for(int p=0;p<2;p++)
            {
                if (game.Feet==null)
                {
                    for(int s=0;s<2;s++)
                        Step(2*p+s,new FootPoint(drawn[p].x+(s==0 ? -.14f : .14f)*unit,0,drawn[p].z),true,now);
                    continue;
                }
                var tracker=game.Feet[p];
                if(!tracker.Sample.Tracked) { feet[2*p].Clear(); feet[2*p+1].Clear(); continue; }
                Step(2*p,tracker.Sample.Left,tracker.Left.X>=0,now);
                Step(2*p+1,tracker.Sample.Right,tracker.Right.X>=0,now);
            }
            foreach(var wave in waves)
            {
                float t=(float)((now-wave.time)/.40);
                if (t<0 || t>=1) continue;
                float opacity=(1-t)*(1-t);
                float r=unit*(.11f+.34f*(1-opacity));
                var color=team[wave.player];
                Arc(wave.origin,r+unit*.016f,unit*.062f,Alpha(color,.26f*opacity));
                Arc(wave.origin,r,unit*(.014f+.015f*opacity),Alpha(Color.Lerp(color,White,.30f),.96f*opacity));
            }
        }

        public void Draw(double now,ArenaEntrance entrance,ArenaInputMode mode,bool calibrating,
                         ArenaSimulation game,Vector3[] drawn,float halfHeight,float aspect,bool confined,
                         TitleEntrance entranceSide)
        {
            points.Clear(); colors.Clear(); indices.Clear();
            float t=(float)(now%3600);
            bool sideways=entranceSide==TitleEntrance.BlueLeftEdge;
            Vector2 fromBlue=sideways ? V(1,0) : V(0,1);
            if (entrance.Phase==RoundPhase.Title)
            {
                float viewWidth=2*halfHeight*(sideways ? 1 : aspect);
                float viewHeight=2*halfHeight*(sideways ? aspect : 1);
                float span=Math.Min((confined ? (sideways ? height : width) : viewWidth)*.92f,
                    (sideways ? width : height)*1.22f);
                View(Vector2.zero,fromBlue);
                Sky(viewWidth,viewHeight,t);
                Title(span,t,mode,calibrating);
                for(int p=0;p<2;p++)
                {
                    View(pads[p],p==0 ? fromBlue : -fromBlue);
                    Pad(p,entrance.Progress(p),t);
                    View(Vector2.zero,V(0,1));
                    if (game.Feet==null)
                    {
                        GridCell c=game.Players[p];
                        Marker(new FootPoint((c.X+.5f)*unit-width*.5f,0,(c.Z+.5f)*unit-height*.5f),p,true);
                    }
                    else if (game.Feet[p].Sample.Tracked)
                    {
                        var pair=game.Feet[p];
                        Marker(pair.Sample.Left,p,calibrating || pair.LeftDown);
                        Marker(pair.Sample.Right,p,calibrating || pair.RightDown);
                    }
                }
            }
            else if (entrance.Phase==RoundPhase.Countdown || game.Result!=RoundResult.None)
            {
                View(Vector2.zero,fromBlue);
                if (entrance.Phase==RoundPhase.Countdown) Countdown(entrance);
                else ResultBanner(game.Result,Math.Min((sideways ? height : width)*.91f,
                                                      (sideways ? width : height)*1.22f));
            }
            else if (game.Running)
            {
                View(Vector2.zero,V(0,1));
                Walking(now,game,drawn);
            }
            surface.enabled=points.Count>0;
            if (!surface.enabled) return;
            mesh.Clear();
            mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
        }
    }
}
