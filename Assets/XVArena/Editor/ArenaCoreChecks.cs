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
            Check(lines[1].Split(',').Length==22 && lines[1].Contains("mouse_keyboard_cross_blink_v0_3"),"CSV schema stable and condition versioned");
            Check(lines[1].Split(',')[19]==""&&lines[1].Split(',')[20]=="","VICON fields remain empty");
            File.Delete(path); Directory.Delete(dir);
            return "PASS: "+assertions+" assertions (cross, center, charge, immunity, penalty, overlap, paths, reset, CSV).";
        }
    }
}
