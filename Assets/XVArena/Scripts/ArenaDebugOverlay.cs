using System;
using UnityEngine;

namespace XVArena
{
    // Game view diagnostics and live tuning. Never poll the receiver or step the game here.
    internal sealed class ArenaDebugOverlay
    {
        private const float Width=512, Top=130, Margin=32;
        public const float BoardWidthFraction=1f-2f*(Margin+Width+16)/1920f;
        private static readonly Color Background=new Color(.029f,.059f,.098f,.98f);
        private static readonly Color Inset=new Color(.065f,.113f,.168f);
        private static readonly Color Muted=new Color(.65f,.76f,.85f);
        private static readonly Color Good=new Color(.43f,.94f,.70f);
        private static readonly Color Alert=new Color(1,.72f,.35f);
        private static readonly Color Missing=new Color(1,.46f,.48f);
        private GUIStyle label;
        private readonly GUIContent content=new GUIContent();
        private float x;
        private Color accent;

        private static float Origin(int p) => p==0 ? Margin : 1920-Margin-Width;
        private static float Height(bool feet) => feet ? 780 : 318;
        public static bool Contains(float px,float py,bool feet) =>
            py>=Top && py<=Top+Height(feet) &&
            ((px>=Origin(0) && px<=Origin(0)+Width) || (px>=Origin(1) && px<=Origin(1)+Width));

        private void Box(float left,float top,float width,float height,Color color)
        {
            Color old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(new Rect(x+left,Top+top,width,height),Texture2D.whiteTexture);
            GUI.color=old;
        }

        private void Text(float left,float top,float width,string text,Color color,int size=20,bool bold=false,bool right=false,bool center=false)
        {
            if (label==null) label=new GUIStyle { clipping=TextClipping.Clip, wordWrap=false };
            label.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment=center ? TextAnchor.MiddleCenter : right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            label.normal.textColor=color;
            label.fontSize=size;
            content.text=text;
            float full=label.CalcSize(content).x;
            if (full>width) label.fontSize=Math.Max(13,(int)(size*width/full));
            GUI.Label(new Rect(x+left,Top+top,width,34),content,label);
        }

        public void Draw(ArenaSimulation game,ArenaInputMode mode,ArenaFootSource source,
                         bool waiting,JumpTuning tuning,Color[] colors,bool lobby=false)
        {
            var settings=tuning.Values;
            bool feet=game.Feet!=null;
            bool sim=mode==ArenaInputMode.SimulatedFeet;
            for(int p=0;p<2;p++)
            {
                x=Origin(p);
                accent=colors[p];
                Box(0,0,Width,Height(feet),Background);
                Box(0,0,Width,5,accent);
                Text(24,19,190,p==0 ? "P1   BLUE" : "P2   ORANGE",accent,26,true);
                if (!feet)
                {
                    Desktop(game,p);
                    continue;
                }

                var tracker=game.Feet[p];
                bool enabled=source!=null && source.isActiveAndEnabled;
                ShoeReading Read(int side)
                {
                    if (!sim)
                        return enabled ? source.GetReading(2*p+side) :
                            new ShoeReading(source==null ? FootSignal.Unassigned : FootSignal.Disabled);
                    if (!tracker.Sample.Tracked) return new ShoeReading(FootSignal.Waiting);
                    var foot=side==0 ? tracker.Sample.Left : tracker.Sample.Right;
                    return new ShoeReading(FootSignal.Live,new Vector3(foot.X,foot.Height,foot.Z),foot.Height);
                }
                var left=Read(0);
                var right=Read(1);
                int live=(left.Signal==FootSignal.Live ? 1 : 0)+(right.Signal==FootSignal.Live ? 1 : 0);
                string input=sim ? "SIMULATED FEET" : !enabled ? (source==null ? "NO SOURCE" : "SOURCE OFF") :
                    "VICON    "+live+" / 2 LIVE";
                Text(218,19,270,game.Running || lobby ? input : "ROUND ENDED",live==2 ? Good : Missing,19,true,true);
                string hint=sim ? (p==0 ? "WASD   Move     Space   Jump     Q / E   Lift" :
                    "Arrows   Move     R Ctrl   Jump     , / .   Lift") :
                    !enabled ? "Assign and enable Foot Source" :
                    waiting ? "Stand on pads    /    C   Manual calibration" :
                    source.Calibrated==false ? "R then C   Recalibrate" : "Calibrated";
                if (!sim && enabled && source.ReportedFrame.HasValue) hint+="     #"+source.ReportedFrame;
                Text(24,58,464,game.Running || lobby ? hint : "Last sample    /    R   New round",Muted,18);

                Foot(108,"LEFT",left,tracker.LeftDown,tracker.Left,tracker.Sample.Tracked,waiting,settings);
                Foot(266,"RIGHT",right,tracker.RightDown,tracker.Right,tracker.Sample.Tracked,waiting,settings);
                string phase=waiting && enabled ? "CALIBRATION" : !tracker.Sample.Tracked ? "NO PAIR" :
                    !tracker.BothOnBoard ? "OUTSIDE BOARD" : lobby ? "START POSITION" : PhaseName(tracker.Phase);
                Text(24,432,114,"JUMP",Muted,18,true);
                Text(144,432,344,phase,tracker.Phase==JumpPhase.Ready ? Good : accent,24,true,true);
                var last=tracker.LastJump;
                bool fired=last==JumpResult.Landed && game.LastStomp[p]==StompResult.Fired;
                Text(24,475,114,"LAST",Muted,18,true);
                Text(144,475,344,JumpName(last,game.LastStomp[p]),
                    fired ? Good : last==JumpResult.None ? Muted : Alert,21,true,true);
                string stats=last==JumpResult.None ? "Both feet must land on one tile" :
                    "Both feet peak   "+Cm(tracker.LastPeakMetres)+"       Air   "+Ms(tracker.LastAirSeconds);
                Text(24,510,464,stats,Muted,19);
                Box(20,546,472,1,Inset);
                Limits(tuning,p);
            }
        }

        private void Desktop(ArenaSimulation game,int p)
        {
            Text(215,19,273,"MOUSE / KEYBOARD",Muted,19,true,true);
            var cell=game.Players[p];
            Text(24,68,464,"Tile   "+cell+"     /     "+game.At(cell).Phase+"     /     Charges   "+
                game.StompCharges[p]+" of "+game.Rules.MaxStompCharges,Color.white);
            Text(24,111,464,"Last stomp     "+StompName(game.LastStomp[p]),accent,21,true);
            Box(16,170,480,130,Inset);
            Text(32,182,448,"NO FOOT INPUT",Muted,17,true);
            Text(32,218,448,"StarHarvestRoot  /  Input Mode",Color.white);
            Text(32,253,448,"Select Simulated Feet or VICON",Color.white);
        }

        private void Foot(float y,string side,ShoeReading reading,bool down,GridCell cell,bool pair,bool waiting,JumpSettings settings)
        {
            Box(16,y,480,146,Inset);
            Text(32,y+9,85,side,accent,20,true);
            bool live=reading.Signal==FootSignal.Live;
            string state=!live ? SignalName(reading.Signal) : waiting ? "LIVE" : !pair ? "LIVE / NO PAIR" :
                !down ? "IN AIR" : cell.X<0 ? "OUTSIDE" : "GROUND   "+cell;
            Text(121,y+9,252,state,!live ? Missing : pair && down && cell.X>=0 ? Good : Color.white,19,true);
            Text(380,y+9,100,reading.Age.HasValue ? "Age "+Ms(reading.Age.Value) : "",Muted,17,false,true);
            if (!live)
            {
                Text(32,y+62,448,"Position unavailable",Muted);
                return;
            }
            var v=reading.Raw;
            Text(32,y+52,142,"X  "+v.x.ToString("F3"),Color.white,21);
            Text(188,y+52,142,"Y  "+v.y.ToString("F3"),Color.white,21);
            Text(344,y+52,136,"Z  "+v.z.ToString("F3"),Color.white,21);
            if (waiting || !reading.Height.HasValue)
            {
                Text(32,y+96,448,"XYZ in metres    /    Height not calibrated",Muted,18);
                return;
            }
            float metres=reading.Height.Value;
            float scale=300/Math.Max(.16f,settings.jumpMetres*2);
            Box(32,y+109,300,10,Background);
            if (metres>0) Box(32,y+109,Math.Min(300,metres*scale),10,accent);
            Tick(32+settings.groundMetres*scale,y+104,Good);
            Tick(32+settings.jumpMetres*scale,y+104,Alert);
            Text(338,y+97,142,Cm(metres),Color.white,22,true,true);
        }

        private void Tick(float left,float top,Color color)
        {
            Box(left-2,top-1,7,22,Background);
            Box(left,top,3,20,color);
        }

        private static string Cm(float metres) => (100*metres).ToString("0.#")+" cm";
        private static string Ms(double seconds) => (1000*seconds).ToString("0")+" ms";

        private static readonly JumpParameter[][] Keys={
            new[]{JumpParameter.Ground,JumpParameter.Height,JumpParameter.Stance},
            new[]{JumpParameter.Skew,JumpParameter.Air,JumpParameter.Duration,JumpParameter.Gap}
        };
        private static readonly string[] Names={
            "Ground / lift","Jump height","Stable stance","Lift / land skew","Min air time","Max jump","Sample gap"
        };
        private const float ThumbWidth=14;
        private GUIStyle trackStyle, thumbStyle;
        private static float Row(int index) => 591+index*45;
        private static Rect Control(int p,int row,float left,float width) =>
            new Rect(Origin(p)+left,Top+Row(row),width,37);
        private static Rect ActionRect(int i) => Control(0,3,20+160*i,152);
        private static Rect Minus(int p,int row) => Control(p,row,166,38);
        private static Rect Slider(int p,int row) => Control(p,row,211,130);
        private static Rect Plus(int p,int row) => Control(p,row,348,38);

        // Native IMGUI controls own pointer capture. The display pass below paints the same rects.
        public bool Edit(JumpTuning tuning)
        {
            if (trackStyle==null)
            {
                trackStyle=new GUIStyle { fixedHeight=37 };
                thumbStyle=new GUIStyle { fixedWidth=ThumbWidth, fixedHeight=37 };
            }
            bool changed=false;
            for(int p=0;p<Keys.Length;p++)
            for(int row=0;row<Keys[p].Length;row++)
            {
                var key=Keys[p][row];
                var range=tuning.Range(key);
                bool minus=GUI.Button(Minus(p,row),GUIContent.none,GUIStyle.none);
                float fraction=GUI.HorizontalSlider(Slider(p,row),range.Fraction,0,1,trackStyle,thumbStyle);
                bool plus=GUI.Button(Plus(p,row),GUIContent.none,GUIStyle.none);
                int target=minus ? range.Value-range.Step : plus ? range.Value+range.Step : range.At(fraction);
                if (minus || plus || target!=range.Snap(range.Value))
                    changed|=tuning.Set(key,target);
            }
            if (GUI.Button(ActionRect(0),GUIContent.none,GUIStyle.none)) tuning.Save();
            if (GUI.Button(ActionRect(1),GUIContent.none,GUIStyle.none)) changed|=tuning.Load();
            if (GUI.Button(ActionRect(2),GUIContent.none,GUIStyle.none)) changed|=tuning.Defaults();
            return changed;
        }

        private void ButtonFace(Rect r,string caption,Color color,bool enabled=true)
        {
            float left=r.x-x, top=r.y-Top;
            bool hover=enabled && r.Contains(Event.current.mousePosition);
            Box(left,top,r.width,r.height,hover ? new Color(.15f,.26f,.34f) : Inset);
            if (hover) Box(left,top+r.height-2,r.width,2,color);
            float width=r.width;
            if (caption.Length==1)
            {
                // Draw the step controls at the same weight on either side of the track.
                Color ink=enabled ? color : new Color(.32f,.40f,.48f);
                Box(left+width/2-8,top+17,16,3,ink);
                if (caption=="+") Box(left+width/2-1.5f,top+10.5f,3,16,ink);
                return;
            }
            Text(left,top+1,width,caption,color,18,true,center:true);
        }

        private void Limits(JumpTuning tuning,int p)
        {
            if (p==0)
            {
                Text(20,550,238,"SHARED SETTINGS",accent,17,true);
                Text(258,550,234,tuning.Notice,tuning.Failed ? Missing : tuning.Unsaved ? Alert : Good,18,true,true);
                ButtonFace(ActionRect(0),"SAVE",Good);
                ButtonFace(ActionRect(1),"LOAD",Color.white);
                ButtonFace(ActionRect(2),"DEFAULTS",Muted);
            }
            else Text(20,550,472,"TIMING LIMITS     /     BOTH PLAYERS",accent,17,true);

            for(int row=0;row<Keys[p].Length;row++)
            {
                var key=Keys[p][row];
                var range=tuning.Range(key);
                float y=Row(row);
                Text(20,y+1,140,Names[(int)key],Muted,19);
                ButtonFace(Minus(p,row),"-",accent,range.Value>range.Min);
                ButtonFace(Plus(p,row),"+",accent,range.Value<range.Max);
                Rect track=Slider(p,row);
                float start=track.x-x+ThumbWidth/2, span=track.width-ThumbWidth;
                float length=range.Fraction*span;
                Box(start,y+16,span,5,Inset);
                if (length>0) Box(start,y+16,length,5,accent);
                Box(start+length-ThumbWidth/2,y+7,ThumbWidth,23,track.Contains(Event.current.mousePosition) ? Color.white : accent);
                bool ground=key==JumpParameter.Ground, height=key==JumpParameter.Height;
                string value=ground ? (100*tuning.Values.groundMetres).ToString("0.#")+" / "+Cm(tuning.Values.LiftMetres) :
                    height ? Cm(tuning.Values.jumpMetres) : range.Value+" ms";
                Text(391,y+1,101,value,ground ? Good : height ? Alert : Color.white,19,true,true);
            }
        }

        private static string PhaseName(JumpPhase phase) => phase switch
        {
            JumpPhase.Ready => "READY",
            JumpPhase.Lifting => "LIFTING",
            JumpPhase.Flying => "IN AIR",
            JumpPhase.Landing => "LANDING",
            _ => "WAIT FOR STANCE"
        };

        private static string StompName(StompResult result) => result switch
        {
            StompResult.Fired => "STOMP FIRED",
            StompResult.NoCharge => "NO CHARGE",
            StompResult.UnsafeCenter => "CENTER NOT SOLID",
            StompResult.NoTargets => "NO SOLID TARGETS",
            _ => "NONE"
        };

        private static string JumpName(JumpResult result,StompResult stomp) => result switch
        {
            JumpResult.Landed => stomp==StompResult.None ? "LANDED / ROUND ENDED" : "LANDED / "+StompName(stomp),
            JumpResult.Split => "SPLIT LANDING",
            JumpResult.SingleFoot => "ONE FOOT ONLY",
            JumpResult.LiftSkew => "LATE SECOND LIFT",
            JumpResult.Low => "TOO LOW",
            JumpResult.Short => "AIR TIME TOO SHORT",
            JumpResult.LandingSkew => "LATE SECOND LANDING",
            JumpResult.ChangedSupport => "SUPPORT FOOT CHANGED",
            JumpResult.Timeout => "JUMP TIMEOUT",
            JumpResult.Lost => "TRACKING LOST",
            JumpResult.SampleGap => "SAMPLE GAP",
            JumpResult.Outside => "OUTSIDE BOARD",
            JumpResult.SettingsChanged => "SETTINGS CHANGED",
            _ => "NO ATTEMPT"
        };

        private static string SignalName(FootSignal signal) => signal switch
        {
            FootSignal.Waiting => "WAITING FOR DATA",
            FootSignal.Stale => "STALE",
            FootSignal.Occluded => "OCCLUDED",
            FootSignal.Unassigned => "UNASSIGNED",
            FootSignal.Disabled => "DISABLED",
            FootSignal.MissingOrigin => "NO FLOOR ORIGIN",
            FootSignal.Duplicate => "DUPLICATE TARGET",
            FootSignal.Invalid => "INVALID POSITION",
            _ => "NO SIGNAL INFO"
        };
    }
}
