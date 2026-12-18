using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XVArena;

namespace XVArena.Diagnostics
{
    public static class ArenaCoreChecks
    {
        private static int assertions;
        private static void Check(bool condition, string message)
        { assertions++; if(!condition) throw new Exception("FAILED: "+message); }
        private static ArenaSimulation New(double duration=90)
        { return new ArenaSimulation(new ArenaRules { RoundSeconds=duration }); }
        private static List<ArenaEvent> Watch(ArenaSimulation m)
        { var events=new List<ArenaEvent>(); m.Occurred+=events.Add; return events; }
        private static void ClearCrystals(ArenaSimulation m)
        { foreach(var tile in m.Tiles) tile.HasCrystal=false; }
        private static bool Rejects(Action action)
        { try { action(); return false; } catch(ArgumentOutOfRangeException) { return true; } }

        private static FootPair Pair(float left=0,float right=0,float x=-.5f,float z=-.5f)
        { return new FootPair(new FootPoint(x-.14f,left,z),new FootPoint(x+.14f,right,z)); }

        private static void TuningChecks(string dir)
        {
            var settings=new JumpSettings();
            var panel=new JumpTuning(settings,dir);
            var game=new ArenaSimulation(new ArenaRules(),settings);
            Check(!panel.Load(true) && !panel.Failed,"first launch uses Inspector settings");
            Check(!panel.Load() && panel.Failed && settings.jumpMetres==.08f,"missing file keeps active settings");
            foreach (JumpParameter key in Enum.GetValues(typeof(JumpParameter)))
            {
                var range=panel.Range(key);
                Check(range.At(0)==range.Min && range.At(1)==range.Max && range.At(range.Fraction)==range.Value,
                    key+" slider and endpoints");
                Check(panel.Set(key,range.Value+range.Step) && panel.Range(key).Value==range.Value+range.Step &&
                    panel.Set(key,range.Value) && panel.Range(key).Value==range.Value,key+" one step up and down");
            }
            panel.Set(JumpParameter.Ground,100);
            Check(settings.groundMetres==.065f && settings.LiftMetres<settings.jumpMetres,"lift threshold below jump");
            panel.Set(JumpParameter.Height,0);
            Check(settings.jumpMetres==.08f,"jump threshold clamps at one step above lift");
            panel.Set(JumpParameter.Air,500); panel.Set(JumpParameter.Duration,100);
            Check(settings.maxJumpSeconds==.51f,"jump duration exceeds minimum air time");
            panel.Set(JumpParameter.Air,600);
            Check(settings.minAirSeconds==.5f,"minimum air time below jump duration");
            panel.Set(JumpParameter.Stance,140); panel.Set(JumpParameter.Skew,130); panel.Set(JumpParameter.Gap,180);
            Check(panel.Save() && !panel.Unsaved,"save full profile");
            panel.Set(JumpParameter.Height,155);
            Check(panel.Save(),"replace existing profile");
            Check(panel.Defaults() && panel.Unsaved && settings.jumpMetres==.08f,"defaults without overwriting save");
            Check(panel.Load() && !panel.Failed && !panel.Unsaved && settings.groundMetres==.065f &&
                settings.jumpMetres==.155f && settings.stableSeconds==.14f && settings.maxFootSkewSeconds==.13f &&
                settings.minAirSeconds==.5f && settings.maxJumpSeconds==.51f && settings.maxGapSeconds==.18f,
                "load all seven live fields");
            Check(!panel.Load() && !panel.Failed,"unchanged load does not disarm");
            var restart=new JumpTuning(new JumpSettings(),dir);
            Check(restart.Load(true) && restart.Values.jumpMetres==.155f,"new play session loads explicit save");
            string valid=File.ReadAllText(panel.FilePath);
            foreach (var data in new[]{"{broken","null","{}",valid.Replace("0.155","0.01"),valid.Replace("0.155","20")})
            {
                File.WriteAllText(panel.FilePath,data);
                Check(!panel.Load() && panel.Failed && settings.jumpMetres==.155f && settings.minAirSeconds==.5f,
                    "broken, missing or invalid values do not partly apply");
            }
            File.Delete(panel.FilePath);
            Check(Rejects(()=>new JumpSettings { maxGapSeconds=float.PositiveInfinity }.Validate()),"infinite setting rejected");
            panel.Defaults();
            void Step(double t,float h)
            { game.StepFeet(Pair(h,h),Pair(h,h,1.5f,2.5f),t,"simulated_feet"); }
            void EditHeight(int mm)
            {
                if (panel.Set(JumpParameter.Height,mm))
                    foreach(var tracker in game.Feet) tracker.SettingsChanged();
            }
            Step(0,0); Step(.07,0); Step(.14,0);
            var before=game.Feet[0].Left;
            EditHeight(80);
            Check(game.Feet[0].Phase==JumpPhase.Ready,"no-op does not cancel ready state");
            EditHeight(85);
            Check(game.Feet[0].Left.Equals(before) && game.Feet[0].LeftDown && game.Feet[0].Sample.Tracked,
                "tuning preserves contact and pose");
            Step(.17,0); Step(.24,0); Step(.31,0); Step(.35,.14f); Step(.45,.14f);
            int score=game.Scores[0];
            EditHeight(150);
            Step(.5,0);
            Check(game.Feet.All(t=>t.LastJump==JumpResult.SettingsChanged) && game.StompCharges.All(n=>n==2) &&
                game.Scores[0]==score && game.StartedAt==0,"midair edit cancels both jumps without restarting");
            Step(.57,0); Step(.64,0); Step(.7,.14f); Step(.8,.14f); Step(.85,0);
            Check(game.Feet.All(t=>t.LastJump==JumpResult.Low),"15 cm rejects both 14 cm jumps");
            EditHeight(80);
            Step(.9,0); Step(.97,0); Step(1.04,0); Step(1.1,.14f); Step(1.2,.14f); Step(1.25,0);
            Check(game.LastStomp.All(r=>r==StompResult.Fired) && game.StompCharges.All(n=>n==1),
                "8 cm accepts both jumps in the same round");
        }

        private static void ResultChecks()
        {
            var game=New();
            void Finish(int blue,int orange,RoundResult expected)
            {
                game.Reset(10);
                game.Scores[0]=blue; game.Scores[1]=orange;
                game.Tick(99.99);
                Check(game.Running && game.Result==RoundResult.None,"no winner before time limit");
                game.Tick(100);
                Check(!game.Running && game.Result==expected,"winner at exactly 90 seconds");
                game.Tick(105);
                Check(game.Result==expected && game.Scores[0]==blue && game.Scores[1]==orange,"final scores persist");
            }
            Finish(7,3,RoundResult.P1);
            Finish(2,6,RoundResult.P2);
            Finish(0,0,RoundResult.Draw);
            Finish(8,8,RoundResult.Draw);
            game.Reset(110);
            Check(game.Result==RoundResult.None && game.Scores.Sum()==0 && game.Remaining(110)==90,"reset clears result");
            game.End(111,"restart");
            Check(game.Result==RoundResult.None,"manual reset does not award a win");

            var gate=ArenaEntrance.Rematch(120);
            Check(gate.IsRematchCountdown && gate.Phase==RoundPhase.Countdown && gate.Number==3,"instant replay countdown");
            gate.Update(120.99,true,true); Check(gate.Number==3,"first second of rematch");
            gate.Update(121,true,true); Check(gate.Number==2,"rematch count 2");
            gate.Update(122,true,true); Check(gate.Number==1,"rematch count 1");
            gate.Update(123,true,true);
            Check(!gate.IsRematchCountdown && gate.Phase==RoundPhase.Playing,"rematch starts after three seconds");
            gate=ArenaEntrance.Rematch(130);
            gate.Update(130.1,false,true);
            Check(!gate.IsRematchCountdown && gate.Phase==RoundPhase.Title && gate.Number==0,"tracking loss cancels rematch");
        }

        private static void EntranceChecks()
        {
            var gate=new ArenaEntrance();
            var game=new ArenaSimulation(new ArenaRules(),new JumpSettings(),1,preview:true);
            var blue=game.Feet[0]; var orange=game.Feet[1];
            var bl=Pair(0,0,-2.5f,-3.5f); var or=Pair(0,0,2.5f,3.5f);
            bool Ready(int player) => ArenaEntrance.OnPad(game.Feet[player],ArenaEntrance.Start(player,6,8));
            void Sample(double now,FootPair a,FootPair b)
            {
                blue.Preview(a); orange.Preview(b);
                gate.Update(now,Ready(0),Ready(1));
            }
            Sample(0,or,bl);
            Check(!Ready(0) && !Ready(1),"cannot swap starting pads");
            Sample(.2,bl,Pair(0,.12f,2.5f,3.5f)); Sample(.8,bl,default);
            Check(gate.Phase==RoundPhase.Title && gate.Progress(0)==1 && gate.Progress(1)==0,"wait for second player");
            Sample(1,bl,Pair(0,0,2,3.5f));
            Check(!Ready(1),"both feet must be inside one pad");
            Sample(1.1,bl,or); Sample(1.55,bl,or);
            Check(gate.Phase==RoundPhase.Title,"brief visit does not start");
            Sample(1.7,bl,or);
            Check(gate.Number==3 && gate.Phase==RoundPhase.Countdown,"both ready reveal board");
            Sample(2.2,default,or);
            Check(gate.Phase==RoundPhase.Title && gate.Number==0,"tracking loss cancels countdown");
            Sample(2.3,bl,or); Sample(2.9,bl,or); Sample(3,Pair(0,.11f,-2.5f,-3.5f),or);
            Check(gate.Phase==RoundPhase.Title,"one raised foot cancels countdown");
            Sample(4,bl,or); Sample(4.5,bl,or); Sample(5.49,bl,or);
            Check(gate.Number==3 && !game.Running,"3 for one second");
            Sample(5.5,bl,or); Check(gate.Number==2,"count 2");
            Sample(6.5,bl,or); Check(gate.Number==1,"count 1");
            Sample(7.49,bl,or);
            Check(!game.Running && gate.Number==1 && game.Scores.Sum()==0 && game.StompCharges.Sum()==4,
                "preview consumes no score, time or charges");
            Sample(7.5,bl,or); Check(gate.Phase==RoundPhase.Playing,"play starts after three seconds");
            game.Reset(7.5); game.StepFeet(bl,or,7.5,"simulated");
            Check(game.Remaining(7.5)==90 && game.Scores.Sum()==0 && !game.At(new GridCell(0,0)).HasCrystal &&
                !game.At(new GridCell(5,7)).HasCrystal,"full round and empty start cells");
            var sim=new SimulatedFeet(0,6,8,1,0,true);
            blue.Preview(sim.Sample(0,0,0,false,false,false,true));
            Check(!Ready(0),"simulated player begins off pad");
            for(int k=1;k<=15;k++) blue.Preview(sim.Sample(k*.05,0,-1,false,false,false,true));
            Check(Ready(0) && blue.Sample.Left.Z==-3.5f,"simulated approach stops at center");

            gate=new ArenaEntrance();
            bool Auto(double t,FootPair b) => gate.CanCalibrate(t,b,or,6,8,1);
            Check(!Auto(0,bl) && !Auto(.1,bl) && !Auto(.2,Pair(0,.15f,-2.5f,-3.5f)),"do not zero raised foot");
            Check(!Auto(.3,bl) && !Auto(.4,default) && !Auto(.5,bl),"lost marker interrupts calibration");
            for(int i=6;i<=9;i++) Auto(i*.1,bl);
            Check(!Auto(1,Pair(0,0,-2.4f,-3.5f)),"moving marker restarts stable window");
            for(int i=11;i<=15;i++) Auto(i*.1,bl);
            Check(Auto(1.61,bl),"calibration after four stable shoes");
            var wave=new WalkEmitter();
            bool Walk(double t,float x,bool down=true) => wave.Step(new FootPoint(x,down ? 0 : .1f,0),down,t,1);
            Check(!Walk(0,0) && !Walk(.15,.01f) && !Walk(.3,0),"no idle or jitter waves");
            Check(!Walk(.4,0,false) && !Walk(.5,0),"vertical jump creates no wave");
            Check(!Walk(.6,.4f,false) && Walk(.7,.45f),"footstep on contact only");
            Check(!Walk(.75,.6f) && !Walk(.9,.6f),"no delayed wave after stopping");
            Check(Walk(1,.9f) && !Walk(1.5,1.6f),"continuous walking and pause recovery");
            wave.Clear();
            Check(!Walk(1.6,-1),"reacquiring a shoe does not draw a step");
        }

        private static void JumpChecks()
        {
            var ground=Pair(); var up=Pair(.12f,.12f); var one=Pair(.12f,0);
            var center=new GridCell(2,3);
            var m=new ArenaSimulation(new ArenaRules(),new JumpSettings());
            var events=Watch(m);
            void Step(double t,FootPair feet) => m.StepFeet(feet,default,t,"feet");
            void Stand()
            {
                m.Reset(0); events.Clear();
                Step(0,ground); Step(.07,ground); Step(.14,ground);
            }
            Stand();
            var tracker=m.Feet[0];
            Check(tracker.Phase==JumpPhase.Ready && tracker.LeftDown && tracker.RightDown &&
                tracker.BothOnBoard && tracker.LastJump==JumpResult.None,"debug ready after stable stance");
            Check(!m.TryStomp(0,.14,"key") && !m.TryMove(0,new GridCell(3,3),.14,"key"),"desktop commands blocked in foot mode");
            Step(.2,one);
            Check(tracker.Phase==JumpPhase.Lifting && !tracker.LeftDown && tracker.RightDown,"left shoe lift");
            Step(.24,up); Step(.32,up);
            Check(tracker.Phase==JumpPhase.Flying && !tracker.LeftDown && !tracker.RightDown,"both shoes airborne");
            Step(.37,one);
            Check(tracker.Phase==JumpPhase.Landing && tracker.RightDown,"first foot landed");
            Check(m.StompCharges[0]==2,"no request at lift, in flight or on first landing");
            Step(.42,ground); Step(.45,ground);
            Check(tracker.LastJump==JumpResult.Landed && m.LastStomp[0]==StompResult.Fired &&
                Math.Abs(tracker.LastAirSeconds-.13)<.0001 && tracker.LastPeakMetres==.12f,
                "last result, peak and overlap time persist after landing");
            Check(events.Count(e=>e.Type=="stomp_requested" && e.Time==.42 && e.Cell.Equals(center))==1 &&
                m.StompCharges[0]==1,"staggered two-foot jump fires once on second contact");
            Step(.47,up); Step(.57,up); Step(.6,Pair(0,0,1.5f));
            Check(events.Count(e=>e.Type=="jump_landed")==1,"landing bounce cannot retrigger");
            Step(1.419,ground); Check(m.At(new GridCell(3,3)).Phase==TilePhase.Armed,"warning measured from landing");
            Step(1.421,ground); Check(m.At(new GridCell(3,3)).Phase==TilePhase.Broken &&
                m.At(center).Phase==TilePhase.Solid,"collapse after landing keeps the centre");

            Stand(); Step(.2,one); Step(.3,one); Step(.4,ground);
            Check(tracker.LastJump==JumpResult.SingleFoot,"one shoe reason");
            Check(m.StompCharges[0]==2,"raising one foot is not a jump");
            Stand(); Step(.2,one); Step(.3,one); Step(.36,up); Step(.46,up); Step(.52,ground);
            Check(tracker.LastJump==JumpResult.LiftSkew,"late second lift reason");
            Check(m.StompCharges[0]==2,"walking with delayed second lift rejected");
            Stand(); Step(.2,up); Step(.23,ground);
            Check(tracker.LastJump==JumpResult.Short,"short flight reason");
            Check(m.StompCharges[0]==2,"single spike rejected");
            Stand(); Step(.2,Pair(.06f,.06f)); Step(.3,Pair(.06f,.06f)); Step(.35,ground);
            Check(tracker.LastJump==JumpResult.Low && tracker.LastPeakMetres==.06f,"low jump reason");
            Check(m.StompCharges[0]==2,"small simultaneous jitter rejected");
            Stand(); Step(.2,up); Step(.3,up); Step(.34,one); Step(.44,one); Step(.5,ground);
            Check(tracker.LastJump==JumpResult.LandingSkew,"late second contact reason");
            Check(m.StompCharges[0]==2,"late second landing rejected");
            Stand(); Step(.2,up); Step(.3,up); Step(.34,one); Step(.38,Pair(0,.12f)); Step(.42,ground);
            Check(tracker.LastJump==JumpResult.ChangedSupport,"support foot change reason");
            Check(m.StompCharges[0]==2,"switching support foot is not a two-foot landing");
            Stand(); Step(.2,up); Step(.3,up); Step(.34,Pair(0,0,0));
            Check(tracker.LastJump==JumpResult.Split,"split landing reason");
            Check(m.StompCharges[0]==2 && events.Any(e=>e.Type=="split_landing"),"split landing keeps both tiles and charges");
            Stand(); Step(.2,up); Step(.3,up); Step(.32,default); Step(.34,default);
            Check(!tracker.Sample.Tracked && !tracker.LeftDown && !tracker.RightDown &&
                tracker.LastJump==JumpResult.Lost,"lost pair clears pose but keeps reason");
            Step(.36,ground);
            Check(m.StompCharges[0]==2,"tracking loss cancels flight");
            Stand(); Step(.2,up); Step(.3,up); Step(.6,ground);
            Check(tracker.LastJump==JumpResult.SampleGap,"gap reason");
            Check(m.StompCharges[0]==2,"long sample gap cancels flight");
            Stand(); Step(.2,up); Step(.3,up); Step(.34,Pair(0,0,3.6f));
            Check(tracker.LastJump==JumpResult.Outside && !tracker.BothOnBoard,"outside reason");
            Check(!m.Feet[0].OnBoard && m.StompCharges[0]==2,"no clamping an off-board landing");
            Stand(); Step(.2,up); Step(.3,up); m.Reset(.31); Step(.35,ground);
            Check(tracker.LastJump==JumpResult.None && m.LastStomp[0]==StompResult.None &&
                tracker.LastPeakMetres==0 && tracker.LastAirSeconds==0,"reset clears jump readout");
            Check(m.StompCharges[0]==2,"round reset cancels flight");
            Stand();
            for(int i=0;i<10;i++) Step(.2+i*.08,up);
            Step(1.01,ground);
            Check(tracker.LastJump==JumpResult.Timeout,"timeout reason");
            Check(m.StompCharges[0]==2,"prolonged elevated markers are not a jump");

            Stand(); m.StompCharges[0]=0;
            Step(.2,up); Step(.3,up); Step(.35,ground);
            Check(tracker.LastJump==JumpResult.Landed && m.LastStomp[0]==StompResult.NoCharge,
                "a valid landing with no charges is distinct from a failed jump");
            Stand(); m.At(center).Phase=TilePhase.Armed; m.At(center).ScheduledBreakAt=1;
            Step(.2,up); Step(.3,up); Step(.35,ground);
            Check(m.LastStomp[0]==StompResult.UnsafeCenter,"armed center reason");
            Stand();
            foreach(var c in m.CrossNeighbours(center))
            { m.At(c).Phase=TilePhase.Broken; m.At(c).RestoreAt=5; }
            Step(.2,up); Step(.3,up); Step(.35,ground);
            Check(m.LastStomp[0]==StompResult.NoTargets && m.LastStomp[1]==StompResult.None,
                "empty cross, independent player diagnostics");

            Stand(); Step(.2,up); Step(.3,up); Step(.35,ground);
            for (double t=89.6;t<89.8;t+=.07) Step(t,ground);
            Step(89.81,up); Step(89.91,up); Step(90,ground);
            Check(!m.Running && tracker.LastJump==JumpResult.Landed && m.LastStomp[0]==StompResult.None,
                "landing at timeout cannot inherit a previous attack");

            m.Reset(0);
            foreach (double t in new[]{0,.07,.14,.2,.3,.35})
            {
                float height=t>=.2 && t<.35 ? .12f : 0;
                m.StepFeet(Pair(height,height),Pair(height,height,1.5f,2.5f),t,"feet");
            }
            Check(m.StompCharges.All(n=>n==1),"two independent simultaneous landings");

            Stand(); ClearCrystals(m);
            var neighbour=new GridCell(3,3);
            m.At(neighbour).HasCrystal=true;
            int before=m.Scores[0];
            Step(.2,Pair(0,.12f,0));
            Check(m.Scores[0]==before,"airborne foot cannot collect");
            Step(.3,Pair(0,0,0)); Step(.4,Pair(0,0,0));
            Check(m.Scores[0]==before+1 && !m.At(neighbour).HasCrystal,"one foot collects once on adjacent tile");
            m.Scores[0]=8;
            var tile=m.At(center); tile.Phase=TilePhase.Armed; tile.ScheduledBreakAt=.5;
            Step(.5,Pair(0,0,0));
            Check(m.Scores[0]==4,"collapse checks both contacts, not just midpoint");
            Step(2.6,Pair(0,0,0));
            Check(m.Scores[0]==4,"staying on one broken tile is not repeat entry");
            Stand(); m.Scores[0]=8;
            tile=m.At(center); tile.Phase=TilePhase.Armed; tile.ScheduledBreakAt=.3;
            Step(.2,up); Step(.3,up);
            Check(m.Scores[0]==8,"airborne on collapse is not a contact");
            Step(.35,ground);
            Check(m.Scores[0]==4 && m.StompCharges[0]==2,"landing on broken tile hits once, no attack");

            foreach(int hz in new[] { 30,60,120 })
            {
                m.Reset(0);
                var sim=new SimulatedFeet(1,6,8,1,0);
                for(int i=0;i<=hz;i++)
                    m.StepFeet(default,sim.Sample((double)i/hz,0,0,i==hz/3,false,false),(double)i/hz,"simulated_feet");
                Check(m.StompCharges[1]==1 && m.StompCharges[0]==2,"P2 simulated jump at "+hz+" Hz");
            }
        }

        public static string RunAll()
        {
            assertions=0;
            var center=new GridCell(2,3);
            var m=New(); m.Reset(100); m.Players[0]=center; m.Scores[0]=9;
            var events=Watch(m);
            Check(m.TryStomp(0,100,"test"),"cross accepted immediately");
            Check(m.At(center).Phase==TilePhase.Solid,"center remains solid");
            Check(m.At(center).CenterPulseAt==100 && m.At(center).CenterPulseUntil==101,"center animates immediately for one second");
            var arms=m.CrossNeighbours(center);
            Check(arms.Count==4,"four adjacent arms, no diagonal or full row");
            long action=m.At(arms[0]).ActionId;
            foreach(var c in arms)
            {
                Check(m.At(c).Phase==TilePhase.Armed,"all four arms armed immediately");
                Check(m.At(c).ActionId==action && m.At(c).ScheduledBreakAt==101,"shared action and deadline");
            }
            Check(events.Count(e=>e.Type=="stomp_requested")==1 && events.Count(e=>e.Type=="tile_armed")==4,"one input, four target events");
            Check(m.StompCharges[0]==1,"one charge consumed per cross");
            m.Tick(100.999); Check(arms.All(c=>m.At(c).Phase==TilePhase.Armed),"no early collapse");
            m.Tick(101); Check(arms.All(c=>m.At(c).Phase==TilePhase.Broken),"four arms collapse at one second");
            Check(m.Scores[0]==9 && m.At(center).Phase==TilePhase.Solid,"caster safe at own center");
            Check(events.Count(e=>e.Type=="break_state_changed")==4,"four break events");
            m.Tick(105.999); Check(m.At(arms[0]).Phase==TilePhase.Broken,"five-second hazard");
            m.Tick(106); Check(arms.All(c=>m.At(c).Phase==TilePhase.Solid),"all arms restore");

            m=New(); events=Watch(m); m.TryStomp(0,0,"corner");
            Check(events.Count(e=>e.Type=="tile_armed")==2,"corner clipped to two neighbours");
            Check(!m.TryStomp(0,.1,"repeat") && m.StompCharges[0]==1,"no available targets does not waste charge");
            m.Players[0]=new GridCell(0,3); m.TryStomp(0,.2,"edge");
            Check(events.Count(e=>e.Type=="tile_armed")==5,"edge adds three neighbours");
            Check(m.StompCharges[0]==0,"second attack available before first restores");
            m.Players[0]=new GridCell(3,4);
            Check(!m.TryStomp(0,.3,"empty"),"third attack rejected at zero charges");
            Check(Math.Abs(m.RechargeRemaining(0,.3)-9.7)<1e-8,"second attack does not restart recharge");
            m.Tick(9.999); Check(m.StompCharges[0]==0,"no early recharge");
            m.Tick(10); Check(m.StompCharges[0]==1,"first charge at ten seconds");
            m.Tick(20); Check(m.StompCharges[0]==2,"second charge at twenty seconds");
            m.Tick(40); Check(m.StompCharges[0]==2 && m.RechargeRemaining(0,40)==0,"recharge capped at two");
            Check(m.TryStomp(0,40,"full"),"full charge can be used again");
            Check(m.NextChargeAt[0]==50,"new recharge begins when leaving full capacity");

            m=New(); m.Players[0]=center; m.Players[1]=new GridCell(3,3); m.Scores[1]=7;
            events=Watch(m); m.TryStomp(0,0,"hit");
            Check(!m.TryStomp(1,.2,"counter") && m.StompCharges[1]==2,"cannot cancel an armed tile by stomping it");
            m.Tick(1); Check(m.Scores[1]==3,"collapse halves odd total rounding down");
            Check(m.IsInvulnerable(1,2.999) && !m.IsInvulnerable(1,3),"two-second damage protection");
            m.Tick(3.1); Check(m.Scores[1]==3,"standing in one hole does not repeatedly halve score");
            ClearCrystals(m);
            Check(m.TryMove(1,new GridCell(3,4),3.2,"exit"),"can leave a hole");
            Check(m.TryMove(1,new GridCell(3,3),3.3,"entry") && m.Scores[1]==1,"later re-entry halves again");
            Check(events.Count(e=>e.Type=="collapse_penalty")==2,"one hit per eligible entry or collapse");

            m=New(); m.Players[0]=center; m.Scores[0]=8; m.TryStomp(0,0,"self"); m.Tick(1);
            Check(m.TryMove(0,new GridCell(3,3),1.1,"self_entry") && m.Scores[0]==4,"own cross arms are dangerous, own center is not");
            ClearCrystals(m); m.TryMove(0,new GridCell(3,4),1.2,"leave");
            m.TryMove(0,new GridCell(2,4),1.3,"next_hole"); Check(m.Scores[0]==4,"moving between holes during immunity does not halve repeatedly");
            m.Scores[0]=0; m.Tick(3.2); m.TryMove(0,center,3.3,"leave"); m.TryMove(0,new GridCell(3,3),3.4,"zero");
            Check(m.Scores[0]==0,"zero never becomes negative");

            m=New(); m.Players[0]=center; m.Players[1]=new GridCell(3,3); m.Scores[1]=8;
            m.TryStomp(0,0,"escape"); ClearCrystals(m); m.TryMove(1,new GridCell(3,4),.5,"escape"); m.Tick(1);
            Check(m.Scores[1]==8,"leaving warning before collapse avoids damage");

            m=New(); m.Players[0]=new GridCell(1,2); m.Players[1]=new GridCell(3,2);
            m.TryStomp(0,0,"first"); var shared=m.At(new GridCell(2,2)); long firstAction=shared.ActionId;
            m.TryStomp(1,.4,"overlap");
            Check(shared.ActionId==firstAction && shared.Owner==0 && shared.ScheduledBreakAt==1,"overlap preserves first warning and owner");
            Check(m.At(m.Players[0]).Phase==TilePhase.Solid && m.At(m.Players[1]).Phase==TilePhase.Solid,"each attack excludes its own center");
            Check(m.StompCharges[0]==1 && m.StompCharges[1]==1,"independent player charges");
            m.Tick(1); Check(shared.Phase==TilePhase.Broken && m.At(new GridCell(4,2)).Phase==TilePhase.Armed,"independent deadlines");
            m.Tick(1.4); Check(m.At(new GridCell(4,2)).Phase==TilePhase.Broken,"later attack collapses separately");

            m=New(); m.TryStomp(0,0,"first"); m.Tick(1); m.Players[1]=new GridCell(2,0);
            m.TryStomp(1,2,"overlap_broken");
            Check(m.At(new GridCell(1,0)).RestoreAt==6,"overlap does not extend existing hole");
            m.Tick(25); Check(m.StompCharges[0]==2 && m.StompCharges[1]==2,"large time jump catches up recharge");

            m=New(); var target=new GridCell(1,0); ClearCrystals(m);
            m.At(target).HasCrystal=true; m.At(target).CrystalId=42; events=Watch(m);
            m.TryMove(0,target,0,"collect"); Check(m.Scores[0]==1,"crystal collection increments score");
            Check(!m.At(target).HasCrystal,"crystal not respawned under player");
            m.TryMove(0,new GridCell(0,0),.1,"leave");m.TryMove(0,target,.2,"return");
            Check(events.Count(e=>e.Type=="crystal_collected"&&e.CrystalId==42)==1,"crystal awarded once");
            Check(m.Tiles.Cast<TileState>().Count(t=>t.HasCrystal)==6,"six crystals replenished");

            m=New(); m.Players[1]=new GridCell(1,0);
            Check(!m.TryMove(0,new GridCell(1,0),0,"occupied"),"players do not overlap");
            Check(!m.TryMove(0,new GridCell(-1,0),0,"bounds"),"board bounds enforced");
            Check(!m.TryMove(0,new GridCell(0,3),0,"teleport"),"only adjacent movement");
            Check(m.FindPath(0,new GridCell(2,0)).Count==4,"route avoids opponent");
            m.Tiles[0,1].Phase=TilePhase.Broken;
            Check(m.FindPath(0,new GridCell(2,0)).Count==4,"can escape through hazard when no safe route");
            m.Players[1]=new GridCell(5,7); m.Tiles[0,1].Phase=TilePhase.Solid; m.Tiles[1,0].Phase=TilePhase.Broken;
            Check(m.FindPath(0,new GridCell(2,0)).Count==4,"mouse prefers intact detour");
            Check(m.FindPath(0,new GridCell(1,0)).Count==1,"explicit hole destination is reachable");
            Check(m.FindPath(-1,new GridCell(1,0)).Count==0,"invalid path player rejected");

            m=New(duration:2); events=Watch(m);m.TryStomp(0,1.5,"end");m.Tick(2);
            Check(!m.Running && events.Count(e=>e.Type=="stomp_cancelled")==2,"end cancels pending cross arms");
            m.Tick(30);Check(!events.Any(e=>e.Type=="break_state_changed") && m.StompCharges[0]==1,"no late damage or recharge after round");
            Check(!m.TryMove(0,target,30,"ended") && !m.TryStomp(0,30,"ended"),"commands ignored after round");
            Check(Rejects(()=>m.Tick(29)),"backwards clock rejected");
            Check(Rejects(()=>m.Reset(double.NaN)),"invalid reset time rejected");
            Check(Rejects(()=>new ArenaSimulation(new ArenaRules { RechargeSeconds=0 })),"zero recharge rejected");
            Check(Rejects(()=>new ArenaSimulation(new ArenaRules { BreakDelay=double.PositiveInfinity })),"infinite timing rejected");

            var a=New();var b=New();
            for(int x=0;x<a.Rules.Columns;x++)for(int z=0;z<a.Rules.Rows;z++)Check(a.Tiles[x,z].HasCrystal==b.Tiles[x,z].HasCrystal,"reproducible seed");
            a.TryStomp(0,0,"reset");a.Tick(1);a.TryMove(0,target,1.1,"hit");a.Reset(5);
            Check(a.Running&&a.Scores[0]==0&&a.StompCharges[0]==2&&!a.IsInvulnerable(0,5),"reset clears score, charges, immunity");
            Check(a.Tiles.Cast<TileState>().All(t=>t.Phase==TilePhase.Solid && t.CenterPulseUntil==0),"reset clears all cross state");
            Check(a.Players[0].Equals(new GridCell(0,0)) && a.Players[1].Equals(new GridCell(5,7)),"reset restores player starts");

            Check(ArenaCsvLog.Escape("a,\"b\"")=="\"a,\"\"b\"\"\"","CSV escaping");
            string dir=Path.Combine(Path.GetTempPath(),"xv_cross_check_"+Guid.NewGuid().ToString("N"));
            string path;
            using(var log=new ArenaCsvLog(dir,20))
            {
                path=log.FilePath;
                log.Record(new ArenaEvent { Type="stomp_requested",Player=0,Cell=new GridCell(1,2),ActionId=1,
                    Time=20,ScheduledAt=21,Source="mouse",Detail="test" },10,1,2,0,0);
            }
            var lines=File.ReadAllLines(path);
            Check(lines.Length==2,"CSV flushed");
            Check(lines[1].Split(',').Length==22 && lines[1].Contains("mouse_keyboard_red_cracks_v0_5"),"CSV schema stable and condition versioned");
            Check(lines[1].Split(',')[19]==""&&lines[1].Split(',')[20]=="","VICON fields remain empty");
            File.Delete(path);
            using(var log=new ArenaCsvLog(dir,0,"vicon_jump_v1"))
            {
                path=log.FilePath;
                log.Record(new ArenaEvent { Type="foot_sample",Source="vicon",Time=1 },5,.1,.2,0,0,725,3.125);
            }
            var sample=File.ReadAllLines(path)[1].Split(',');
            Check(sample.Length==22 && sample[1]=="vicon_jump_v1" && sample[19]=="725" && sample[20]=="3.125000","capture metadata and source condition");
            File.Delete(path);
            TuningChecks(dir);
            Directory.Delete(dir);
            JumpChecks();
            EntranceChecks();
            ResultChecks();
            return "PASS: "+assertions+" assertions (cross, center, charge, immunity, penalty, overlap, paths, reset, CSV, feet, jumps, tuning, entrance, waves, results, rematch).";
        }
    }
}
