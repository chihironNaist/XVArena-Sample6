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
        private static Color hazardNormalColor, centerNormalColor;
        private static Vector3 hazardPosition, centerPosition;
        private static readonly HashSet<string> crackStages=new HashSet<string>();
        private static string directory;
        private static readonly List<string> checks=new List<string>();
        private static readonly List<string> errors=new List<string>();
        private static readonly List<ArenaEvent> events=new List<ArenaEvent>();
        private static readonly string[] images={"00_title.png","00_countdown.png","01_movement_score.png","04_cross_warning.png","04b_crack_growth.png","02_break.png","05_half_penalty.png","06_recharge.png","07_result.png","08_rematch.png","03_reset.png"};

        [MenuItem("XV Arena/Run Play Checks")]
        public static void Run()
        {
            if(!EditorApplication.isPlaying || EditorApplication.isPaused)
                throw new InvalidOperationException("Start unpaused Play in the standalone scene first.");
            if(game!=null) throw new InvalidOperationException("Play checks already running.");
            var candidates=UnityEngine.Object.FindObjectsByType<ArenaPrototype>(FindObjectsSortMode.None);
            if(candidates.Length!=1 || candidates[0].gameObject.scene.path!=ArenaEditorMenu.ScenePath)
                throw new InvalidOperationException("Run only in standalone StarHarvest with one root.");
            if(candidates[0].inputMode!=ArenaInputMode.MouseKeyboard)
                throw new InvalidOperationException("Select Mouse Keyboard for these desktop checks. Run Core Checks for the two-foot gesture.");
            game=candidates[0];
            directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../README/Reports",DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff")+"_play"));
            Directory.CreateDirectory(directory);
            checks.Clear(); errors.Clear(); events.Clear(); stage=0; warningCaptured=false; dimWarningCaptured=false;
            crackStages.Clear();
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
                    Require(!model.Running && game.Phase==RoundPhase.Title && !game.TryRematch(),"Expected title screen.");
                    stageTime=now; stage=-1;
                }
                else if(stage==-1 && now-stageTime>.3)
                {
                    Capture("00_title.png");
                    game.MoveToStart(0); stageTime=now; stage=-2;
                }
                else if(stage==-2 && now-stageTime>.7)
                {
                    Require(game.Phase==RoundPhase.Title && !game.RequestStomp(0,"test"),"One player started the round.");
                    game.MoveToStart(1); stageTime=now; stage=-3;
                }
                else if(stage==-3 && game.Phase==RoundPhase.Countdown)
                {
                    Require(!model.Running && !game.RequestStomp(1,"test"),"Countdown accepted attack.");
                    Capture("00_countdown.png"); stage=-4;
                }
                else if(stage==-4 && model.Running)
                {
                    Require(now-stageTime>=3.49 && game.Phase==RoundPhase.Playing,"Round started too soon.");
                    checks.Add("PASS title, one-player wait, countdown and input lock.");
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
                    hazardNormalColor=TileColor(hazard); centerNormalColor=TileColor(center);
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
                            Require(color==hazardNormalColor && TileColor(center)==centerNormalColor,"Warning must not recolor tile fills.");
                            var cracks=game.transform.Find("Floor content - XZ/Cracks "+hazard);
                            if(now-firstStomp>.12) Require(cracks.GetComponent<MeshRenderer>().enabled,"Cracks not visible on warning tile.");
                            crackStages.Add(cracks.GetComponent<MeshFilter>().sharedMesh.name);
                            var crackBlock=new MaterialPropertyBlock(); cracks.GetComponent<MeshRenderer>().GetPropertyBlock(crackBlock);
                            var crackColor=crackBlock.GetColor("_Color");
                            Require(crackColor.r>.9f && crackColor.g<.15f,"Cracks must be red.");
                            Require(!game.transform.Find("Floor content - XZ/Cracks "+center).GetComponent<MeshRenderer>().enabled,"Safe center must not crack.");
                            if(!warningCaptured) { Capture("04_cross_warning.png"); warningCaptured=true; }
                            if(now-firstStomp>.45 && !dimWarningCaptured) { Capture("04b_crack_growth.png"); dimWarningCaptured=true; }
                        }
                    }
                    if(tile.Phase!=TilePhase.Broken) return;
                    Require(warningCaptured && dimWarningCaptured,"Crack growth not sampled.");
                    Require(crackStages.Count==3,"All three crack growth stages must appear.");
                    Require(arms.All(c=>model.At(c).Phase==TilePhase.Broken),"Not all arms collapsed.");
                    Require(tile.BrokenAt>=tile.ScheduledBreakAt && tile.BrokenAt-tile.ScheduledBreakAt<.5,"Invalid collapse timing.");
                    Require(model.At(center).Phase==TilePhase.Solid && model.Scores[0]==centerScore,"Own center damaged caster.");
                    checks.Add("PASS three red crack growth stages, unchanged tile fills, four-arm hazard, retained uncracked center; delay "+(tile.BrokenAt-firstStomp).ToString("F6")+" seconds.");
                    stageTime=now; stage=3;
                }
                else if(stage==3)
                {
                    if(now-stageTime<.12) return;
                    Require(!Tile(hazard).GetComponent<MeshRenderer>().enabled,"Broken tile fill must be hidden.");
                    Require(Tile(center).GetComponent<MeshRenderer>().enabled,"Center renderer disappeared.");
                    for(int piece=0;piece<4;piece++)
                        Require(game.transform.Find("Floor content - XZ/Fragment "+piece+" "+hazard).GetComponent<MeshRenderer>().enabled,"Breaking fragment missing.");
                    checks.Add("PASS breaking fragments, hidden tile fill, retained center."); Capture("02_break.png");
                    model.Scores[1]=8; // Controlled starting score; actual movement may collect more crystals.
                    game.SetDestination(1,hazard); stage=4;
                }
                else if(stage==4 && model.Players[1].Equals(hazard))
                {
                    var hit=events.LastOrDefault(e=>e.Type=="collapse_penalty" && e.Player==1);
                    Require(hit!=null && hit.Source=="hazard_entry","Entering hole did not apply penalty.");
                    Require(DetailInt(hit,"after")==DetailInt(hit,"before")/2,"Penalty was not floor-half.");
                    hitScore=model.Scores[1]; Require(model.IsInvulnerable(1,now),"Damage protection missing.");
                    foreach(string part in new[] { "Tile ","Border ","Cracks ","Fragment 0 ","Fragment 1 ","Fragment 2 ","Fragment 3 " })
                        Require(!game.transform.Find("Floor content - XZ/"+part+hazard).GetComponent<MeshRenderer>().enabled,"Broken area must remain empty: "+part);
                    Require(game.transform.Find("Floor content - XZ/Danger A "+hazard)==null,"Danger X marker should not exist.");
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
                    Require(!game.TryRematch(),"Replay interrupted a live round.");
                    // Shorten only the current test round. The next one uses the Inspector duration.
                    model.Rules.RoundSeconds=now-model.StartedAt;
                    stageTime=now; stage=8;
                }
                else if(stage==8 && !model.Running && now-stageTime>.25)
                {
                    Require(model.Result!=RoundResult.None,"Missing final result.");
                    Require(game.transform.Find("Title, countdown and footsteps").GetComponent<MeshRenderer>().enabled,
                        "The floor should display the final result independently of the HUD.");
                    Capture("07_result.png"); stageTime=now; stage=9;
                }
                else if(stage==9 && now-stageTime>.3)
                {
                    observedModel.Occurred-=Observe; observedModel=null;
                    Require(game.TryRematch() && game.Phase==RoundPhase.Countdown,"Rematch should bypass the title.");
                    Require(!game.Simulation.Running && !game.TryRematch(),"Repeated replay request reset the countdown.");
                    stageTime=now; stage=10;
                }
                else if(stage==10 && now-stageTime>.25)
                {
                    Require(game.Phase==RoundPhase.Countdown && model.Result==RoundResult.None,"Result still present during replay.");
                    Capture("08_rematch.png"); stage=11;
                }
                else if(stage==11 && model.Running)
                {
                    Require(now-stageTime>=3 && game.Phase==RoundPhase.Playing && model.Rules.RoundSeconds==game.roundSeconds,
                        "Rematch must start after countdown with a full game clock.");
                    Require(model.Scores.Sum()==0 && model.Players[0].Equals(ArenaEntrance.Start(0,game.columns,game.rows))
                        && model.Players[1].Equals(ArenaEntrance.Start(1,game.columns,game.rows)),"Rematch must reset scores and positions.");
                    checks.Add("PASS projected result, replay countdown, fresh scores, positions and clock.");
                    game.NewRound(); model=game.Simulation;
                    Require(!model.Running && game.Phase==RoundPhase.Title && model.Scores.All(s=>s==0) && model.StompCharges.All(s=>s==2),"Reset scores/charges failed.");
                    Require(model.Players[0].Equals(new GridCell(0,1)) && model.Players[1].Equals(new GridCell(model.Rules.Columns-1,model.Rules.Rows-2)),"Approach positions failed.");
                    Require(model.Tiles.Cast<TileState>().All(t=>t.Phase==TilePhase.Solid && t.CenterPulseUntil==0),"Reset tiles failed.");
                    Require(!model.IsInvulnerable(0,now) && !model.IsInvulnerable(1,now),"Reset immunity failed.");
                    checks.Add("PASS reset: positions, scores, all tiles, charges and immunity.");
                    stageTime=now; stage=12;
                }
                else if(stage==12 && now-stageTime>.3) { Capture("03_reset.png"); stageTime=now;stage=13; }
                else if(stage==13 && now-stageTime>1) Finish(errors.Count==0);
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
