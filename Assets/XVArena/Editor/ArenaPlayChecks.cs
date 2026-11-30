using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace XVArena.Editor
{
    // Explicit Play-mode check using public APIs and real Update, not physical hardware.
    public static class ArenaPlayChecks
    {
        private static ArenaPrototype game;
        private static ArenaSimulation observedModel;
        private static GridCell center, hazard;
        private static List<GridCell> arms;
        private static int stage, centerScore, hitScore;
        private static double started, stageTime, firstStomp;
        private static bool warningCaptured;
        private static bool dimWarningCaptured;
        private static float minimumWarningRed, maximumWarningRed;
        private static Vector3 hazardPosition, centerPosition;
        private static string directory;
        private static readonly List<string> checks=new List<string>();
        private static readonly List<string> errors=new List<string>();
        private static readonly List<ArenaEvent> events=new List<ArenaEvent>();
        private static readonly string[] images={"01_movement_score.png","04_cross_warning.png","04b_warning_dim.png","02_break.png","05_half_penalty.png","06_recharge.png","03_reset.png"};

        [MenuItem("XV Arena/Run Play Checks")]
        public static void Run()
        {
            if(!EditorApplication.isPlaying || EditorApplication.isPaused)
                throw new InvalidOperationException("Start unpaused Play in the standalone scene first.");
            if(game!=null) throw new InvalidOperationException("Play checks already running.");
            var candidates=UnityEngine.Object.FindObjectsByType<ArenaPrototype>(FindObjectsSortMode.None);
            if(candidates.Length!=1 || candidates[0].gameObject.scene.path!=ArenaEditorMenu.ScenePath)
                throw new InvalidOperationException("Run only in standalone StarHarvest with one root.");
            game=candidates[0];
            directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../README/Reports",DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff")+"_play"));
            Directory.CreateDirectory(directory);
            checks.Clear(); errors.Clear(); events.Clear(); stage=0; warningCaptured=false; dimWarningCaptured=false;
            minimumWarningRed=float.MaxValue; maximumWarningRed=float.MinValue;
            started=stageTime=Time.realtimeSinceStartupAsDouble;
            Application.logMessageReceived+=OnLog; EditorApplication.update+=Tick;
            Debug.Log("Cross Play checks started; do not operate the game. Report: "+directory);
        }
        private static void OnLog(string message,string trace,LogType type)
        { if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) errors.Add(type+": "+message); }
        private static void Observe(ArenaEvent e) { events.Add(e); }
        private static void Require(bool condition,string message) { if(!condition) throw new Exception(message); }
        private static void Capture(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(directory,name)); }
        private static Transform Tile(GridCell c) { return game.transform.Find("Floor content - XZ/Tile "+c); }
        private static Color TileColor(GridCell c)
        {
            var block=new MaterialPropertyBlock(); Tile(c).GetComponent<MeshRenderer>().GetPropertyBlock(block);
            return block.GetColor("_Color");
        }
        private static int DetailInt(ArenaEvent e,string key)
        { return int.Parse(e.Detail.Split(';').Single(s=>s.StartsWith(key+"=",StringComparison.Ordinal)).Substring(key.Length+1)); }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.isPlaying && game!=null,"Play stopped during check.");
                double now=Time.realtimeSinceStartupAsDouble;
                Require(now-started<45,"Cross Play checks timed out.");
                if(game.Simulation==null) return;
                var model=game.Simulation;
                if(stage==0)
                {
                    game.NewRound(); model=game.Simulation;
                    Require(model.Rules.MaxStompCharges==2 && model.Rules.RechargeSeconds==10 && model.Rules.BreakDelay==1,"Use default cross rules for this check.");
                    observedModel=model; observedModel.Occurred+=Observe;
                    int shortest=int.MaxValue;
                    for(int z=1;z<model.Rules.Rows-1;z++) for(int x=1;x<model.Rules.Columns-1;x++)
                    {
                        var c=new GridCell(x,z); if(!model.At(c).HasCrystal) continue;
                        var path=model.FindPath(0,c);
                        if(path.Count>0 && path.Count<shortest) { shortest=path.Count; center=c; }
                    }
                    Require(shortest<int.MaxValue,"No reachable interior crystal.");
                    game.SetDestination(0,center); stage=1;
                }
                else if(stage==1 && model.Players[0].Equals(center))
                {
                    Require(model.Scores[0]>0,"Crystal collection failed.");
                    checks.Add("PASS movement via real Update and crystal collection."); Capture("01_movement_score.png");
                    centerScore=model.Scores[0];
                    Require(game.RequestStomp(0,"play_validation"),"Cross request rejected.");
                    arms=model.CrossNeighbours(center); hazard=arms[0]; firstStomp=model.At(hazard).RequestedAt;
                    hazardPosition=Tile(hazard).localPosition; centerPosition=Tile(center).localPosition;
                    Require(arms.Count==4 && arms.All(c=>model.At(c).Phase==TilePhase.Armed),"Four arms not armed immediately.");
                    Require(model.At(center).Phase==TilePhase.Solid && model.StompCharges[0]==1,"Center or charge invalid.");
                    stage=2;
                }
                else if(stage==2)
                {
                    var tile=model.At(hazard);
                    if(now<tile.ScheduledBreakAt)
                    {
                        Require(arms.All(c=>model.At(c).Phase==TilePhase.Armed),"An arm collapsed early.");
                        if(now-firstStomp>.08)
                        {
                            Require(Quaternion.Angle(Tile(hazard).localRotation,Quaternion.identity)<.01f && Quaternion.Angle(Tile(center).localRotation,Quaternion.identity)<.01f,"Warning tiles must not wobble.");
                            Require((Tile(hazard).localPosition-hazardPosition).sqrMagnitude<.000001f && (Tile(center).localPosition-centerPosition).sqrMagnitude<.000001f,"Warning tiles must not move.");
                            var color=TileColor(hazard);
                            Require(color.r>color.g && color.g>color.b,"Warning is not orange.");
                            Require(TileColor(center).g>TileColor(center).r,"Safe center not green.");
                            minimumWarningRed=Mathf.Min(minimumWarningRed,color.r); maximumWarningRed=Mathf.Max(maximumWarningRed,color.r);
                            if(!warningCaptured) { Capture("04_cross_warning.png"); warningCaptured=true; }
                            if(now-firstStomp>.45 && !dimWarningCaptured) { Capture("04b_warning_dim.png"); dimWarningCaptured=true; }
                        }
                    }
                    if(tile.Phase!=TilePhase.Broken) return;
                    Require(warningCaptured && dimWarningCaptured && maximumWarningRed-minimumWarningRed>.25f,"Orange brightness cycle not observed.");
                    Require(arms.All(c=>model.At(c).Phase==TilePhase.Broken),"Not all arms collapsed.");
                    Require(tile.BrokenAt>=tile.ScheduledBreakAt && tile.BrokenAt-tile.ScheduledBreakAt<.5,"Invalid collapse timing.");
                    Require(model.At(center).Phase==TilePhase.Solid && model.Scores[0]==centerScore,"Own center damaged caster.");
                    checks.Add("PASS stationary orange warning with slow brightness variation, four-arm hazard, retained green center; delay "+(tile.BrokenAt-firstStomp).ToString("F6")+" seconds.");
                    stageTime=now; stage=3;
                }
                else if(stage==3)
                {
                    var color=TileColor(hazard);
                    if(color.g>=.1f && now-stageTime<.1) return;
                    Require(color.r>.4f && color.g<.1f,"Danger area not set red.");
                    Require(Tile(center).GetComponent<MeshRenderer>().enabled,"Center renderer disappeared.");
                    checks.Add("PASS steady red danger area and persistent center renderer."); Capture("02_break.png");
                    model.Scores[1]=8; // Controlled starting score; actual movement may collect more crystals.
                    game.SetDestination(1,hazard); stage=4;
                }
                else if(stage==4 && model.Players[1].Equals(hazard))
                {
                    var hit=events.LastOrDefault(e=>e.Type=="collapse_penalty" && e.Player==1);
                    Require(hit!=null && hit.Source=="hazard_entry","Entering hole did not apply penalty.");
                    Require(DetailInt(hit,"after")==DetailInt(hit,"before")/2,"Penalty was not floor-half.");
                    hitScore=model.Scores[1]; Require(model.IsInvulnerable(1,now),"Damage protection missing.");
                    Require(Tile(hazard).GetComponent<MeshRenderer>().enabled && (Tile(hazard).localPosition-hazardPosition).sqrMagnitude<.000001f,"Danger area disappeared or sank.");
                    Require(TileColor(hazard).r>.4f && TileColor(hazard).g<.1f,"Red danger area did not persist.");
                    checks.Add("PASS moving into hazard halves score, rounded down, with damage protection."); Capture("05_half_penalty.png"); stage=5;
                }
                else if(stage==5)
                {
                    Require(model.Scores[1]==hitScore,"Standing still caused repeat penalty.");
                    if(!arms.All(c=>model.At(c).Phase==TilePhase.Solid)) return;
                    checks.Add("PASS five-second restoration and no repeated standing penalty.");
                    Require(game.RequestStomp(0,"play_validation_second"),"Second saved charge unavailable.");
                    Require(model.StompCharges[0]==0 && !game.RequestStomp(0,"play_validation_empty"),"Charge limit not enforced.");
                    checks.Add("PASS second charge used; third request rejected."); stage=6;
                }
                else if(stage==6 && model.StompCharges[0]>0)
                {
                    Require(now>=firstStomp+10 && now<firstStomp+20 && model.StompCharges[0]==1,"First recharge timing invalid.");
                    checks.Add("PASS first charge recovers after ten real seconds."); Capture("06_recharge.png"); stage=7;
                }
                else if(stage==7 && model.StompCharges[0]==2)
                {
                    Require(now>=firstStomp+20,"Second recharge early.");
                    checks.Add("PASS second charge recovers after twenty seconds; capacity two.");
                    observedModel.Occurred-=Observe; observedModel=null;
                    game.NewRound(); model=game.Simulation;
                    Require(model.Running && model.Scores.All(s=>s==0) && model.StompCharges.All(s=>s==2),"Reset scores/charges failed.");
                    Require(model.Players[0].Equals(new GridCell(0,0)) && model.Players[1].Equals(new GridCell(model.Rules.Columns-1,model.Rules.Rows-1)),"Reset positions failed.");
                    Require(model.Tiles.Cast<TileState>().All(t=>t.Phase==TilePhase.Solid && t.CenterPulseUntil==0),"Reset tiles failed.");
                    Require(!model.IsInvulnerable(0,now) && !model.IsInvulnerable(1,now),"Reset immunity failed.");
                    checks.Add("PASS reset: positions, scores, all tiles, charges and immunity.");
                    stageTime=now; stage=8;
                }
                else if(stage==8 && now-stageTime>.3) { Capture("03_reset.png"); stageTime=now;stage=9; }
                else if(stage==9 && now-stageTime>1) Finish(errors.Count==0);
            }
            catch(Exception ex) { errors.Add(ex.Message); Finish(false); }
        }
        private static void Finish(bool passed)
        {
            EditorApplication.update-=Tick; Application.logMessageReceived-=OnLog;
            if(observedModel!=null) observedModel.Occurred-=Observe;
            observedModel=null;
            var text=new List<string> {"# Cross stomp Play checks","","Result: "+(passed?"PASS":"FAIL"),"Unity: "+Application.unityVersion,"Scene: "+ArenaEditorMenu.ScenePath,"","Real Update/public APIs; P2 score is seeded for damage testing. Physical keyboard, projection and hardware are not tested.",""};
            text.AddRange(checks);text.AddRange(errors);
            foreach(string name in images) text.Add(File.Exists(Path.Combine(directory,name))?"\n!["+name+"]("+name+")":"\nScreenshot not produced: "+name);
            File.WriteAllLines(Path.Combine(directory,"PLAY_RESULT.md"),text);
            game=null;
            Debug.Log("Cross Play checks "+(passed?"PASS":"FAIL")+": "+directory);
        }
    }
}
