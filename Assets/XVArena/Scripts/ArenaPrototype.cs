using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace XVArena
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class ArenaPrototype : MonoBehaviour
    {
        [Header("Controls")]
        public ArenaInputMode inputMode;
        [Tooltip("Only used in VICON mode. Assign the scene's ViconInputManager.")]
        public ArenaFootSource footSource;
        public JumpSettings jumpSettings = new JumpSettings();
        private JumpTuning jumpTuning;
        private ArenaInputMode activeMode;
        private bool waitingForCalibration;
        private readonly SimulatedFeet[] simulated = new SimulatedFeet[2];
        private readonly MeshRenderer[] shoes = new MeshRenderer[4];
        private bool UsesFeet => activeMode!=ArenaInputMode.MouseKeyboard;
        private string FootSourceName => activeMode==ArenaInputMode.VICON ? "vicon" : "simulated_feet";
        [Header("Board (Unity XZ plane; 1 unit = 1 metre)")]
        [Range(3, 24)] public int columns = 6;
        [Range(3, 24)] public int rows = 8;
        [Min(.25f)] public float cellMetres = 1;
        [Range(1, 30)] public int crystals = 6;
        public int seed = 1109;
        [Header("Rules")]
        public float roundSeconds = 90;
        public float breakDelaySeconds = 1;
        public float restoreSeconds = 5;
        [Range(1, 10)] public int maxStompCharges = 2;
        [Min(.1f)] public float rechargeSeconds = 10;
        [Min(.1f)] public float invulnerabilitySeconds = 2;
        public float moveStepSeconds = .18f;
        [Header("Output")]
        [Tooltip("Edge nearest the entrance in the unrotated Game view. Orients the title, countdown and result.")]
        public TitleEntrance titleEntrance=TitleEntrance.BlueLeftEdge;
        public Camera floorCamera;
        [Tooltip("Optional image output. Leave empty for the standalone Game view.")]
        public RenderTexture floorOutput;
        public bool projectionMode;
        public bool showHud = true;
        public bool showCellLabels;
        [Tooltip("F3: diagnostics in the Game view. Hidden during direct floor-only output.")]
        public bool showDebug;
        private bool DebugVisible => showDebug && (!projectionMode || floorOutput!=null);
        private readonly ArenaDebugOverlay debugOverlay = new ArenaDebugOverlay();
        [Header("Logging")]
        public bool recordCsv = true;
        [Range(1, 30)] public int positionLogHz = 10;

        public ArenaSimulation Simulation { get { return model; } }
        public string LogDirectory { get { return Path.Combine(Application.persistentDataPath, "Logs"); } }
        private ArenaSimulation model;
        private ArenaCsvLog log;
        private Transform board;
        private Material material;
        private Mesh quad, ring, disk, diamond;
        private readonly Mesh[] crackMeshes=new Mesh[3], fragmentMeshes=new Mesh[4];
        private MaterialPropertyBlock tint;
        private TileVisual[,] tiles;
        private readonly MeshRenderer[] playerCores = new MeshRenderer[2];
        private readonly List<GridCell>[] paths = { new List<GridCell>(), new List<GridCell>() };
        private readonly GridCell[] destinations = new GridCell[2];
        private readonly bool[] hasDestination = new bool[2];
        private readonly double[] nextMove = new double[2];
        private readonly Vector3[] drawnPositions = new Vector3[2];
        private readonly Color[] playerColors = { new Color(.22f,.91f,1), new Color(1,.57f,.23f) };
        private MeshRenderer hover, destinationRing;
        private int selected;
        private GridCell hoverCell;
        private bool validHover;
        private double nextSample, nextFlush;
        private string status = "Collect crystals. Stomp a cross; your center stays intact.";
        private string logError;
        private readonly Dictionary<long, double> requests = new Dictionary<long, double>();
        private double lastSoftwareDelay = -1;
        private GUIStyle titleStyle, textStyle, smallStyle, scoreStyle;
        private bool ownsCamera;
        private bool quitLogged;
        private double Now { get { return Time.realtimeSinceStartupAsDouble; } }

        private sealed class TileVisual
        {
            public MeshRenderer Cracks;
            public MeshFilter CrackFilter;
            public readonly MeshRenderer[] Fragments=new MeshRenderer[4];
            public MeshRenderer Fill, Border, Crystal, CrystalCore;
            public long LastBreakAction, LastArmedAction;
        }

        private void Awake()
        {
            Application.runInBackground = true;
            tint = new MaterialPropertyBlock();
            var shader = Resources.Load<Shader>("XVArenaFlat");
            if (shader == null) { Debug.LogError("Missing XVArenaFlat shader."); enabled = false; return; }
            material = new Material(shader);
            quad = ArenaGeometry.Quad(); ring = ArenaGeometry.Ring(.88f, 48);
            disk = ArenaGeometry.Ring(0, 48); diamond = ArenaGeometry.Diamond();
            for(int i=0;i<crackMeshes.Length;i++) crackMeshes[i]=ArenaGeometry.Cracks(i);
            for(int i=0;i<fragmentMeshes.Length;i++) fragmentMeshes[i]=ArenaGeometry.Fragment(i);
            board = new GameObject("Floor content - XZ").transform;
            board.SetParent(transform, false);
            if (floorCamera == null)
            {
                var go = new GameObject("FloorCamera"); go.transform.SetParent(transform, false);
                floorCamera = go.AddComponent<Camera>(); ownsCamera = true;
                // This generated camera previews the floor on the desktop/output texture.
                // Only configure our generated camera, never other cameras in the scene.
                var cameraData = go.AddComponent<UniversalAdditionalCameraData>();
                cameraData.allowXRRendering = false;
                cameraData.renderPostProcessing = false;
                cameraData.renderShadows = false;
                cameraData.requiresDepthOption = CameraOverrideOption.Off;
                cameraData.requiresColorOption = CameraOverrideOption.Off;
            }
            floorCamera.orthographic = true;
            floorCamera.clearFlags = CameraClearFlags.SolidColor;
            floorCamera.backgroundColor = new Color(.006f,.012f,.03f);
            floorCamera.nearClipPlane = .05f; floorCamera.farClipPlane = 100;
            floorCamera.allowHDR = false;
            floorCamera.transform.localPosition = new Vector3(0, 20, 0);
            floorCamera.transform.localRotation = Quaternion.Euler(90,0,0);
            floorCamera.targetTexture = floorOutput;
            BuildBoard();
            art=new ArenaFloorArt(transform,columns,rows,cellMetres,playerColors);
            jumpTuning=new JumpTuning(jumpSettings,Path.Combine(Application.persistentDataPath,"StarHarvest"));
            jumpTuning.Load(startup:true);
            NewRound();
        }

        private MeshRenderer Shape(string name, Mesh mesh, Vector3 pos, Vector3 scale, Color color)
        {
            var r = ArenaGeometry.Make(name, board, mesh, material, pos, scale);
            ArenaGeometry.Tint(r, color, tint); return r;
        }

        private Vector3 LocalCell(GridCell c, float height = 0)
        { return new Vector3((c.X - (columns - 1)*.5f)*cellMetres, height, (c.Z - (rows - 1)*.5f)*cellMetres); }

        private void BuildBoard()
        {
            float w = columns*cellMetres, h = rows*cellMetres;
            Shape("Space background", quad, new Vector3(0,-.3f,0), new Vector3(w*3,1,h*3), new Color(.006f,.012f,.03f));
            var rng = new System.Random(seed);
            for (int i = 0; i < 180; i++)
            {
                float x = ((float)rng.NextDouble()-.5f)*w*2.6f;
                float z = ((float)rng.NextDouble()-.5f)*h*2.6f;
                float s = (.006f+(float)rng.NextDouble()*.018f)*cellMetres;
                Shape("Star", diamond, new Vector3(x,-.25f,z), new Vector3(s,1,s), new Color(.14f,.23f,.37f));
            }
            Shape("Board outline", quad, Vector3.zero, new Vector3(w+.12f,1,h+.12f), new Color(.09f,.26f,.35f));
            Shape("Board recess", quad, new Vector3(0,.001f,0), new Vector3(w+.07f,1,h+.07f), new Color(.008f,.025f,.047f));
            tiles = new TileVisual[columns, rows];
            for (int z=0;z<rows;z++) for(int x=0;x<columns;x++)
            {
                var c = new GridCell(x,z);
                var v = new TileVisual();
                v.Border = Shape("Border "+c, quad, LocalCell(c,.008f), new Vector3(.96f,1,.96f)*cellMetres, Color.white);
                v.Fill = Shape("Tile "+c, quad, LocalCell(c,.012f), new Vector3(.88f,1,.88f)*cellMetres, Color.white);
                v.Crystal = Shape("Crystal "+c, diamond, LocalCell(c,.14f), new Vector3(.34f,1,.34f)*cellMetres, new Color(.76f,.53f,1));
                v.CrystalCore = Shape("Crystal glint "+c, diamond, LocalCell(c,.15f), new Vector3(.11f,1,.15f)*cellMetres, new Color(.97f,.92f,1));
                v.Cracks=Shape("Cracks "+c,crackMeshes[0],LocalCell(c,.027f),new Vector3(.88f,1,.88f)*cellMetres,new Color(1,.08f,.10f));
                v.CrackFilter=v.Cracks.GetComponent<MeshFilter>();
                for(int i=0;i<4;i++)
                    v.Fragments[i]=Shape("Fragment "+i+" "+c,fragmentMeshes[i],LocalCell(c,.022f),Vector3.one,new Color(.8f,.36f,.06f));
                tiles[x,z] = v;
            }
            for (int p=0;p<2;p++)
            {
                playerCores[p] = Shape("P"+(p+1)+" core", disk, Vector3.zero, new Vector3(.31f,1,.31f)*cellMetres, playerColors[p]);
                for (int side=0;side<2;side++)
                    shoes[2*p+side]=Shape("P"+(p+1)+(side==0?" Left foot":" Right foot"),disk,
                        Vector3.zero,Vector3.one,playerColors[p]);
            }
            hover = Shape("Mouse cell", ring, Vector3.zero, new Vector3(.84f,1,.84f)*cellMetres, new Color(.4f,.5f,.65f));
            destinationRing = Shape("Mouse destination", diamond, Vector3.zero, new Vector3(.12f,1,.12f)*cellMetres, Color.white);
        }

        public RoundPhase Phase => entrance.Phase;
        private ArenaEntrance entrance;
        private ArenaFloorArt art;
        private bool InLobby => Phase!=RoundPhase.Playing;
        private GridCell StartCell(int p) => ArenaEntrance.Start(p,columns,rows);

        public void NewRound() => PrepareRound(false);

        public bool TryRematch()
        {
            if (model==null || model.Result==RoundResult.None) return false;
            PrepareRound(true);
            return true;
        }

        private void PrepareRound(bool rematch)
        {
            double now=Now;
            if (model!=null && model.Running) model.End(now,"restart");
            if (log!=null) { log.Dispose(); log=null; }
            activeMode=inputMode;
            // Reuse the calibrated heights on replay. ReadFeet checks the receiver on every lobby frame.
            waitingForCalibration=activeMode==ArenaInputMode.VICON && !rematch;
            validHover=false;
            logError=null; requests.Clear(); lastSoftwareDelay=-1;
            entrance=rematch ? ArenaEntrance.Rematch(now) : new ArenaEntrance();
            art.Reset();
            var rules = new ArenaRules { Columns=columns, Rows=rows, CrystalCount=Mathf.Clamp(crystals,1,columns*rows-2),
                Seed=seed, RoundSeconds=Math.Max(1,roundSeconds), BreakDelay=Math.Max(.01,breakDelaySeconds), RestoreSeconds=Math.Max(.1,restoreSeconds),
                MaxStompCharges=Mathf.Clamp(maxStompCharges,1,10), RechargeSeconds=Math.Max(.1,rechargeSeconds), InvulnerabilitySeconds=Math.Max(.1,invulnerabilitySeconds) };
            model=new ArenaSimulation(rules,UsesFeet ? jumpSettings : null,cellMetres,preview:true);
            model.Occurred+=OnEvent;
            for(int p=0;p<2;p++)
            {
                paths[p].Clear(); hasDestination[p]=false; nextMove[p]=now;
                GridCell c=StartCell(p);
                if (!rematch) c.Z+=p==0 ? 1 : -1;
                if (!UsesFeet) model.Players[p]=c;
                drawnPositions[p]=LocalCell(c,.22f);
                simulated[p]=activeMode==ArenaInputMode.SimulatedFeet ? new SimulatedFeet(p,columns,rows,cellMetres,now,!rematch) : null;
            }
            board.gameObject.SetActive(rematch);
            status="VICON: stand still on the two start pads. C: manually calibrate all four shoes.";
        }

        private void StartPlaying(double now)
        {
            if (recordCsv)
            {
                try { log = UsesFeet ? new ArenaCsvLog(LogDirectory,now,FootSourceName+"_jump_v1") : new ArenaCsvLog(LogDirectory,now); }
                catch (Exception ex) { logError=ex.Message; Debug.LogWarning("CSV unavailable: "+ex.Message); }
            }
            model.Reset(now);
            nextSample=now; nextFlush=now+.5;
            status=UsesFeet ? "Jump and land with both feet on one tile to stomp." :
                "Collect crystals. Stomp: center stays intact, four neighbours collapse.";
        }

        // Mouse counterpart of walking to a pad. The same hold and countdown apply.
        public void MoveToStart(int p)
        {
            if (InLobby && !UsesFeet && (p==0 || p==1)) model.Players[p]=StartCell(p);
        }

        private void Approach(int p,int dx,int dz,double now)
        {
            if (now<nextMove[p] || (dx==0 && dz==0)) return;
            var c=model.Players[p];
            var target=new GridCell(c.X+dx,c.Z+dz);
            if (!model.Inside(target) || target.Equals(model.Players[1-p])) return;
            model.Players[p]=target;
            nextMove[p]=now+Math.Max(.05,moveStepSeconds);
        }

        private void UpdateEntrance(double now,FootPair first,FootPair second)
        {
            if (UsesFeet)
            {
                model.Feet[0].Preview(first);
                model.Feet[1].Preview(second);
            }
            else if (!entrance.IsRematchCountdown)
            {
                Approach(0,Axis(KeyCode.A,KeyCode.D),Axis(KeyCode.S,KeyCode.W),now);
                Approach(1,Axis(KeyCode.LeftArrow,KeyCode.RightArrow),Axis(KeyCode.DownArrow,KeyCode.UpArrow),now);
                if (Input.GetMouseButtonDown(0) && TryMouseCell(out var cell))
                    for(int p=0;p<2;p++) if (cell.Equals(StartCell(p))) MoveToStart(p);
            }
            bool Ready(int p)
            {
                if (!UsesFeet) return model.Players[p].Equals(StartCell(p));
                if (waitingForCalibration) return false;
                var feet=model.Feet[p];
                return entrance.IsRematchCountdown ? feet.BothOnBoard : ArenaEntrance.OnPad(feet,StartCell(p));
            }
            entrance.Update(now,Ready(0),Ready(1));
            bool showBoard=Phase!=RoundPhase.Title;
            if (board.gameObject.activeSelf!=showBoard) board.gameObject.SetActive(showBoard);
            if (!InLobby) StartPlaying(now);
        }

        private void Update()
        {
            if (model == null) return;
            floorCamera.targetTexture=floorOutput;
            float aspect = floorOutput != null ? (float)floorOutput.width/floorOutput.height : (float)Math.Max(1,Screen.width)/Math.Max(1,Screen.height);
            floorCamera.aspect=aspect;
            if(inputMode!=activeMode || Input.GetKeyDown(KeyCode.R)) NewRound();
            else if(Input.GetKeyDown(KeyCode.P)) TryRematch();
            double now=Now;
            if(Input.GetKeyDown(KeyCode.Alpha1)) selected=0;
            if(Input.GetKeyDown(KeyCode.Alpha2)) selected=1;
            if(Input.GetKeyDown(KeyCode.Tab)) selected=1-selected;
            if(Input.GetKeyDown(KeyCode.H)) showHud=!showHud;
            if(Input.GetKeyDown(KeyCode.F3)) showDebug=!showDebug;
            if(Input.GetKeyDown(KeyCode.F)) { projectionMode=!projectionMode; showHud=!projectionMode; }
            if(Input.GetKeyDown(KeyCode.G)) showCellLabels=!showCellLabels;
            // Keep the board between the panels without resizing the equipment output.
            float pad=projectionMode ? .15f : 1.6f;
            float halfWidth=columns*cellMetres*.5f;
            float widthForCamera=halfWidth+pad;
            if (DebugVisible && floorOutput==null)
                widthForCamera=Mathf.Max(widthForCamera,halfWidth/ArenaDebugOverlay.BoardWidthFraction);
            floorCamera.orthographicSize=Mathf.Max(rows*cellMetres*.5f+pad,widthForCamera/aspect);
            bool starting=InLobby;
            FootPair first=default,second=default;
            if(UsesFeet && (starting || model.Running)) ReadFeet(now,out first,out second);
            if(starting) UpdateEntrance(now,first,second);
            if(!InLobby && model.Running)
            {
                if(UsesFeet) model.StepFeet(first,second,now,FootSourceName);
                else model.Tick(now);
            }
            validHover=model.Running && !UsesFeet && TryMouseCell(out hoverCell);
            if(!starting && model.Running && !UsesFeet)
            {
                if(validHover && !PointerOverHud() && Input.GetMouseButtonDown(0)) SetDestination(selected,hoverCell);
                if(validHover && !PointerOverHud() && Input.GetMouseButtonDown(1)) RequestStomp(selected,"mouse_right");
                if(Input.GetKeyDown(KeyCode.Space)) RequestStomp(0,"keyboard_space");
                if(Input.GetKeyDown(KeyCode.RightControl)) RequestStomp(1,"keyboard_right_control");
                KeyboardMove(0,KeyCode.A,KeyCode.D,KeyCode.W,KeyCode.S,now);
                KeyboardMove(1,KeyCode.LeftArrow,KeyCode.RightArrow,KeyCode.UpArrow,KeyCode.DownArrow,now);
                // Refresh after commands: one authoritative, monotonic clock for the simulation.
                now=Now;
                for(int p=0;p<2;p++) AdvancePath(p,now);
            }
            now=Now;
            if (Phase!=RoundPhase.Title) UpdateVisuals(now);
            art.Draw(now,entrance,activeMode,waitingForCalibration,model,drawnPositions,
                floorCamera.orthographicSize,aspect,projectionMode || DebugVisible,titleEntrance);
            if (InLobby) return;
            if(now>=nextSample)
            {
                nextSample=now+1.0/Math.Max(1,positionLogHz);
                if(model.Running) for(int p=0;p<2;p++) WriteSample(p,now);
            }
            if(now>=nextFlush) { nextFlush=now+.5; if(log!=null) log.Flush(); }
        }

        private static int Axis(KeyCode minus, KeyCode plus)
        { return (Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0); }

        private FootPair RawPair(int index)
        {
            var l=footSource.GetReading(index); var r=footSource.GetReading(index+1);
            if (l.Signal!=FootSignal.Live || r.Signal!=FootSignal.Live) return default;
            return new FootPair(new FootPoint(l.Raw.x,l.Raw.y,l.Raw.z),new FootPoint(r.Raw.x,r.Raw.y,r.Raw.z));
        }

        private void ReadFeet(double now,out FootPair first,out FootPair second)
        {
            first=second=default;
            if (activeMode==ArenaInputMode.SimulatedFeet)
            {
                if (entrance.IsRematchCountdown)
                {
                    first=simulated[0].Sample(now,0,0,false,false,false);
                    second=simulated[1].Sample(now,0,0,false,false,false);
                    return;
                }
                first=simulated[0].Sample(now,Axis(KeyCode.A,KeyCode.D),Axis(KeyCode.S,KeyCode.W),
                    Input.GetKeyDown(KeyCode.Space),Input.GetKey(KeyCode.Q),Input.GetKey(KeyCode.E),InLobby);
                second=simulated[1].Sample(now,Axis(KeyCode.LeftArrow,KeyCode.RightArrow),Axis(KeyCode.DownArrow,KeyCode.UpArrow),
                    Input.GetKeyDown(KeyCode.RightControl),Input.GetKey(KeyCode.Comma),Input.GetKey(KeyCode.Period),InLobby);
            }
            else
            {
                bool available=footSource!=null && footSource.isActiveAndEnabled;
                if (available) footSource.ReadFeet(now,out first,out second);
                if (InLobby && (!available || footSource.Calibrated==false)) waitingForCalibration=true;
                if (waitingForCalibration)
                {
                    first=available ? RawPair(0) : default;
                    second=available ? RawPair(2) : default;
                    bool automatic=entrance.CanCalibrate(now,first,second,columns,rows,cellMetres);
                    if (!available) status="VICON: assign and enable the foot source in the Inspector.";
                    else if (automatic || Input.GetKeyDown(KeyCode.C))
                    {
                        if (footSource.Calibrate(now))
                        {
                            waitingForCalibration=false;
                            // Only use calibrated samples for the readiness hold.
                            first=second=default;
                        }
                        else status="VICON: need four live, distinct shoe positions. Stand still with all feet down and press C again.";
                    }
                    else status="VICON: stand still on the two start pads. C: manually calibrate all four shoes.";
                    return;
                }
            }
        }

        public bool RequestStomp(int playerIndex, string source)
        {
            if(model==null || !model.Running || UsesFeet) return false;
            bool ok=model.TryStomp(playerIndex,Now,source);
            if(!ok) status="Stomp unavailable: need a charge, an intact center and an intact neighbour.";
            return ok;
        }

        public void SetDestination(int playerIndex, GridCell cell)
        {
            if(UsesFeet || playerIndex<0 || playerIndex>1 || model==null || !model.Running) return;
            paths[playerIndex]=model.FindPath(playerIndex,cell);
            hasDestination[playerIndex]=paths[playerIndex].Count>0;
            destinations[playerIndex]=cell;
            status=hasDestination[playerIndex] ? "P"+(playerIndex+1)+" moving to "+cell+(model.At(cell).Phase==TilePhase.Broken?" / DANGER: crystals halved":"") : "No open route to that tile.";
        }

        private void KeyboardMove(int p, KeyCode left, KeyCode right, KeyCode up, KeyCode down, double unused)
        {
            int dx=Input.GetKey(left)?-1:Input.GetKey(right)?1:0;
            int dz=dx!=0?0:Input.GetKey(up)?1:Input.GetKey(down)?-1:0;
            if(dx==0 && dz==0) return;
            paths[p].Clear(); hasDestination[p]=false;
            double now=Now;
            if(now<nextMove[p]) return;
            GridCell c=model.Players[p];
            if(model.TryMove(p,new GridCell(c.X+dx,c.Z+dz),now,"keyboard_move")) nextMove[p]=now+Math.Max(.05,moveStepSeconds);
        }

        private void AdvancePath(int p,double now)
        {
            if(!hasDestination[p] || now<nextMove[p]) return;
            // Replan each step so a newly destroyed tile or the other player is respected.
            paths[p]=model.FindPath(p,destinations[p]);
            if(paths[p].Count==0) { hasDestination[p]=false; return; }
            if(model.TryMove(p,paths[p][0],now,"mouse_path")) nextMove[p]=now+Math.Max(.05,moveStepSeconds);
            if(model.Players[p].Equals(destinations[p])) hasDestination[p]=false;
        }

        private Rect PreviewRect()
        {
            if(floorOutput==null) return new Rect(0,0,Screen.width,Screen.height);
            float a=(float)floorOutput.width/floorOutput.height;
            float w=Screen.width,h=w/a;
            if(h>Screen.height) { h=Screen.height;w=h*a; }
            if (DebugVisible)
            {
                float boardWidth=h*columns*cellMetres/(2*floorCamera.orthographicSize);
                float fit=Mathf.Min(1,Screen.width*ArenaDebugOverlay.BoardWidthFraction/boardWidth);
                w*=fit; h*=fit;
            }
            return new Rect((Screen.width-w)*.5f,(Screen.height-h)*.5f,w,h);
        }

        private bool TryMouseCell(out GridCell cell)
        {
            cell=new GridCell(-1,-1); Rect rect=PreviewRect(); Vector3 mouse=Input.mousePosition;
            if(!rect.Contains(new Vector2(mouse.x,Screen.height-mouse.y))) return false;
            Ray ray=floorCamera.ViewportPointToRay(new Vector3((mouse.x-rect.x)/rect.width,(mouse.y-rect.y)/rect.height,0));
            Plane plane=new Plane(transform.up,transform.position); float distance;
            if(!plane.Raycast(ray,out distance)) return false;
            Vector3 local=transform.InverseTransformPoint(ray.GetPoint(distance));
            cell=new GridCell(Mathf.FloorToInt(local.x/cellMetres+columns*.5f),Mathf.FloorToInt(local.z/cellMetres+rows*.5f));
            return model.Inside(cell);
        }

        private bool PointerOverHud()
        {
            float y=(Screen.height-Input.mousePosition.y)*1080f/Math.Max(1,Screen.height);
            float x=Input.mousePosition.x*1920f/Math.Max(1,Screen.width);
            return (showHud && (y<115 || y>930)) || (DebugVisible && ArenaDebugOverlay.Contains(x,y,UsesFeet));
        }

        private void UpdateVisuals(double now)
        {
            for(int z=0;z<rows;z++) for(int x=0;x<columns;x++)
            {
                var c=new GridCell(x,z); var t=model.At(c); var v=tiles[x,z];
                Color fill=(x+z)%2==0?new Color(.10f,.20f,.27f):new Color(.13f,.25f,.32f);
                Color border=new Color(.28f,.46f,.56f);
                float size=.88f*cellMetres;
                bool armed=t.Phase==TilePhase.Armed;
                bool broken=t.Phase==TilePhase.Broken;
                // Only the cracks warn of collapse; the tile itself keeps its normal appearance.
                PoseTilePart(v.Fill,c,.012f);
                PoseTilePart(v.Border,c,.008f);
                PoseTilePart(v.Crystal,c,.14f);
                PoseTilePart(v.CrystalCore,c,.15f);
                v.Fill.enabled=v.Border.enabled=!broken;
                if(broken)
                {
                    if(v.LastBreakAction!=t.ActionId)
                    {
                        v.LastBreakAction=t.ActionId;
                        Write(new ArenaEvent { Type="tile_hidden_visual_applied",Player=t.Owner,Cell=c,ActionId=t.ActionId,
                            Time=now,ScheduledAt=t.ScheduledBreakAt,Source=t.Source,Detail="tile and border hidden; fragments clear in 0.35 s; CPU update; NOT photon onset" });
                    }
                }
                else
                {
                    v.LastBreakAction=0;
                    if(armed && now-t.RequestedAt>=model.Rules.BreakDelay*.08)
                    {
                        if(v.LastArmedAction!=t.ActionId)
                        {
                            v.LastArmedAction=t.ActionId;
                            Write(new ArenaEvent { Type="warning_visual_started",Player=t.Owner,Cell=c,ActionId=t.ActionId,
                                Time=now,ScheduledAt=t.ScheduledBreakAt,Source=t.Source,Detail="red cracks only; no fill tint or flashing; CPU update; NOT photon onset" });
                        }
                    }
                    else
                    {
                        v.LastArmedAction=0;
                    }
                }
                v.Fill.transform.localScale=new Vector3(size,1,size);
                ArenaGeometry.Tint(v.Fill,fill,tint); ArenaGeometry.Tint(v.Border,border,tint);
                UpdateFracture(v,c,t,now);
                v.Crystal.enabled=v.CrystalCore.enabled=t.HasCrystal;
                if(t.HasCrystal)
                {
                    float pulse=1+.08f*Mathf.Sin((float)(now*3+x));
                    v.Crystal.transform.localScale=new Vector3(.34f*pulse,1,.34f*pulse)*cellMetres;
                }
            }
            for(int p=0;p<2;p++)
            {
                playerCores[p].enabled=!UsesFeet;
                shoes[p*2].enabled=shoes[p*2+1].enabled=false;
                if(UsesFeet)
                {
                    var feet=model.Feet[p];
                    if (!feet.Sample.Tracked) continue;
                    var l=feet.Sample.Left; var r=feet.Sample.Right;
                    DrawShoe(2*p,l,feet.Left.X>=0);
                    DrawShoe(2*p+1,r,feet.Right.X>=0);
                    continue;
                }
                Vector3 target=LocalCell(model.Players[p],.22f);
                drawnPositions[p]=Vector3.MoveTowards(drawnPositions[p],target,cellMetres*12*Time.unscaledDeltaTime);
                playerCores[p].transform.localPosition=drawnPositions[p]+Vector3.up*.01f;
                float size=(p==selected?.39f:.31f)*cellMetres;
                playerCores[p].transform.localScale=new Vector3(size,1,size);
                ArenaGeometry.Tint(playerCores[p],model.IsInvulnerable(p,now)?Color.white:playerColors[p],tint);
            }
            hover.enabled=validHover && !PointerOverHud() && !projectionMode && model.At(hoverCell).Phase!=TilePhase.Broken;
            if(hover.enabled) hover.transform.localPosition=LocalCell(hoverCell,.18f);
            destinationRing.enabled=model.Running && hasDestination[selected] && model.At(destinations[selected]).Phase!=TilePhase.Broken;
            if(destinationRing.enabled) destinationRing.transform.localPosition=LocalCell(destinations[selected],.19f);
        }

        private void DrawShoe(int index,FootPoint foot,bool grounded)
        {
            var shoe=shoes[index];
            if (Mathf.Abs(foot.X)>=columns*cellMetres*.5f || Mathf.Abs(foot.Z)>=rows*cellMetres*.5f) return;
            shoe.enabled=true;
            shoe.transform.localPosition=new Vector3(foot.X,.24f,foot.Z);
            float size=(grounded ? .17f : .09f)*cellMetres;
            shoe.transform.localScale=new Vector3(size,1,size);
            ArenaGeometry.Tint(shoe,grounded && !model.IsInvulnerable(index/2,Now) ? playerColors[index/2] : Color.white,tint);
        }

        private void PoseTilePart(MeshRenderer part, GridCell cell, float height)
        { part.transform.localPosition=LocalCell(cell,height); part.transform.localRotation=Quaternion.identity; }

        private void UpdateFracture(TileVisual visual,GridCell cell,TileState tile,double now)
        {
            bool armed=tile.Phase==TilePhase.Armed, broken=tile.Phase==TilePhase.Broken;
            float progress=Mathf.Clamp01((float)((now-tile.RequestedAt)/model.Rules.BreakDelay));
            float breakProgress=broken?Mathf.Clamp01((float)(now-tile.BrokenAt)/.35f):1;
            visual.Cracks.enabled=armed && progress>=.08f;
            int stage=broken || progress>=.66f?2:progress>=.33f?1:0;
            visual.CrackFilter.sharedMesh=crackMeshes[stage];
            for(int i=0;i<4;i++)
            {
                var fragment=visual.Fragments[i];
                fragment.enabled=broken && breakProgress<1;
                // Pieces separate inside their own tile; the floor and camera never shake.
                float scale=.88f*(1-Mathf.SmoothStep(0,1,breakProgress));
                fragment.transform.localPosition=LocalCell(cell,.022f)+ArenaGeometry.FragmentCenter(i)*(.88f*cellMetres);
                fragment.transform.localScale=new Vector3(scale,1,scale)*cellMetres;
                Color normal=(cell.X+cell.Z)%2==0?new Color(.10f,.20f,.27f):new Color(.13f,.25f,.32f);
                ArenaGeometry.Tint(fragment,normal,tint);
            }
        }

        private void OnEvent(ArenaEvent e)
        {
            if(e.Type=="split_landing") status="P"+(e.Player+1)+": land both feet on the same tile. No charge used.";
            if(e.Type=="stomp_unavailable") status="Jump landed. Stomp unavailable: need a charge and intact tiles.";
            if(e.Type=="stomp_requested")
            { requests[e.ActionId]=e.Time; status="P"+(e.Player+1)+" CROSS STOMP! Red cracks spread, then tiles break away. Center stays intact."; }
            if(e.Type=="break_state_changed")
            {
                double requested;
                if(requests.TryGetValue(e.ActionId,out requested)) lastSoftwareDelay=e.Time-requested;
                status="Tile "+e.Cell+" broken. Restores in "+restoreSeconds.ToString("F0")+" s.";
            }
            if(e.Type=="crystal_collected") status="P"+(e.Player+1)+" collected a crystal +1";
            if(e.Type=="collapse_penalty") status="P"+(e.Player+1)+" HIT: crystals halved. Protected for "+model.Rules.InvulnerabilitySeconds.ToString("0.#")+" s.";
            if(e.Type=="stomp_charge_restored") status="P"+(e.Player+1)+" stomp recharged: "+model.StompCharges[e.Player]+" / "+model.Rules.MaxStompCharges;
            if(e.Type=="round_ended") status="Round finished. P: rematch    R: return to title";
            Write(e);
        }

        private void Write(ArenaEvent e)
        {
            if(log==null) return;
            Vector3 pos=e.Cell.X<0?Vector3.zero:transform.TransformPoint(LocalCell(e.Cell));
            var pair=UsesFeet && e.Player>=0 ? model.Feet[e.Player].Sample : default;
            bool contactEvent=e.Type=="player_entered" || e.Type=="jump_landed" || e.Type=="split_landing" ||
                e.Type=="crystal_collected" || e.Type=="collapse_penalty" || e.Type=="stomp_requested";
            log.Record(e,Time.frameCount,pos.x,pos.z,model.Scores[0],model.Scores[1],
                contactEvent ? pair.Frame : null,contactEvent ? pair.CaptureTime : null);
        }

        private void WriteSample(int p,double now)
        {
            if (UsesFeet)
            {
                if (log==null) return;
                var tracker=model.Feet[p];
                var pair=tracker.Sample;
                if (!pair.Tracked)
                {
                    Write(new ArenaEvent { Type="tracking_lost",Player=p,Cell=tracker.Center,Time=now,Source=FootSourceName });
                    return;
                }
                for(int side=0;side<2;side++)
                {
                    var foot=side==0 ? pair.Left : pair.Right;
                    var pos=transform.TransformPoint(new Vector3(foot.X,0,foot.Z));
                    var e=new ArenaEvent { Type="foot_sample",Player=p,Cell=side==0 ? tracker.Left : tracker.Right,Time=now,
                        Source=FootSourceName,Detail=(side==0?"left":"right")+";height_m="+foot.Height.ToString("F4",System.Globalization.CultureInfo.InvariantCulture) };
                    log.Record(e,Time.frameCount,pos.x,pos.z,model.Scores[0],model.Scores[1],pair.Frame,pair.CaptureTime);
                }
                return;
            }
            // Cell-center samples are a mouse/keyboard simulation, not measured body position.
            Write(new ArenaEvent { Type="position_sample",Player=p,Cell=model.Players[p],Time=now,
                Source="simulated_grid",Detail="cell center; not VICON" });
        }

        private void EnsureStyles()
        {
            if(textStyle!=null) return;
            titleStyle=new GUIStyle(GUI.skin.label) { fontSize=31,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft };
            textStyle=new GUIStyle(GUI.skin.label) { fontSize=23,alignment=TextAnchor.MiddleLeft };
            smallStyle=new GUIStyle(GUI.skin.label) { fontSize=17,alignment=TextAnchor.MiddleLeft };
            scoreStyle=new GUIStyle(GUI.skin.label) { fontSize=37,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter };
            titleStyle.normal.textColor=Color.white; textStyle.normal.textColor=new Color(.86f,.94f,1);
            smallStyle.normal.textColor=new Color(.55f,.69f,.79f); scoreStyle.normal.textColor=Color.white;
        }

        private void Panel(Rect rect,Color color)
        { Color old=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=old; }

        private void OnGUI()
        {
            if(model==null) return;
            EnsureStyles();
            if(floorOutput!=null) GUI.DrawTexture(PreviewRect(),floorOutput,ScaleMode.StretchToFill,false);
            Matrix4x4 old=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1920f,Screen.height/1080f,1));
            if(showCellLabels && model.Running) DrawCellLabels();
            if(showHud && InLobby && waitingForCalibration)
                GUI.Label(new Rect(36,1000,1800,45),status,textStyle);
            if(showHud && !InLobby)
            {
                Panel(new Rect(0,0,1920,108),new Color(.015f,.03f,.055f,.96f));
                GUI.Label(new Rect(38,17,480,45),"STAR HARVEST",titleStyle);
                GUI.Label(new Rect(40,62,620,32),columns+" x "+rows+" CELLS / "+(columns*cellMetres).ToString("0.#")+" x "+(rows*cellMetres).ToString("0.#")+" m",smallStyle);
                for(int p=0;p<2;p++)
                {
                    float x=700+p*390;
                    Panel(new Rect(x,23,5,61),playerColors[p]);
                    string input=UsesFeet ? (waitingForCalibration ? " / WAIT" : !model.Feet[p].Sample.Tracked ? " / LOST" :
                        !model.Feet[p].OnBoard ? " / OUT" : activeMode==ArenaInputMode.VICON ? " / VICON" : " / SIM")
                        : p==selected?" / MOUSE":"";
                    GUI.Label(new Rect(x+20,24,195,30),"PLAYER "+(p+1)+input,smallStyle);
                    GUI.Label(new Rect(x+207,24,110,58),model.Scores[p].ToString("00"),scoreStyle);
                    string charge="STOMP "+model.StompCharges[p]+" / "+model.Rules.MaxStompCharges;
                    if(model.StompCharges[p]<model.Rules.MaxStompCharges) charge+="  +1 in "+Math.Ceiling(model.RechargeRemaining(p,Now)).ToString("0")+"s";
                    else charge+="  READY";
                    GUI.Label(new Rect(x+20,72,340,28),charge,smallStyle);
                }
                GUI.Label(new Rect(1570,23,300,58),waitingForCalibration ? "WAIT" : Math.Ceiling(model.Remaining(Now)).ToString("000")+" s",scoreStyle);
                Panel(new Rect(0,936,1920,144),new Color(.015f,.03f,.055f,.96f));
                GUI.Label(new Rect(36,947,1460,33),status,textStyle);
                string help=activeMode==ArenaInputMode.SimulatedFeet ?
                    "SIMULATED FEET    P1: WASD / Space to jump / Q or E to lift one foot    P2: arrows / Right Ctrl to jump / comma or period to lift one foot"
                    : activeMode==ArenaInputMode.VICON ? "VICON    R: return to start pads    Jump and land on one tile. Small white dots = lifted feet."
                    : "L-click: move / collect    R-click: stomp selected player    1 / 2: select    P1: WASD + Space    P2: arrows + Right Ctrl";
                GUI.Label(new Rect(36,989,1750,27),help,smallStyle);
                GUI.Label(new Rect(36,1020,1780,26),"R: reset    F: floor-only    H: HUD    G: cell IDs    F3: debug    Center stays intact / warning "+model.Rules.BreakDelay.ToString("0.#")+"s / restore "+model.Rules.RestoreSeconds.ToString("0.#")+"s / HIT: crystals HALF",smallStyle);
                if(GUI.Button(new Rect(1675,946,205,38),"TITLE [R]")) NewRound();
                string stamp=lastSoftwareDelay<0?"No stomp yet":("Last request -> state: "+(lastSoftwareDelay*1000).ToString("F1")+" ms (includes wait; software only)");
                GUI.Label(new Rect(36,1048,1600,26),stamp+"   |   CSV: "+(logError!=null||log!=null&&log.LastError!=null?"ERROR - see Console":recordCsv?"ON":"OFF"),smallStyle);
            }
            if(DebugVisible)
            {
                // IMGUI controls must see mouse events as well as repaint events.
                if(UsesFeet && debugOverlay.Edit(jumpTuning))
                    foreach(var tracker in model.Feet) tracker.SettingsChanged();
                if(Event.current.type==EventType.Repaint)
                    debugOverlay.Draw(model,activeMode,footSource,waitingForCalibration,jumpTuning,playerColors,InLobby);
            }
            GUI.matrix=old;
        }

        private void DrawCellLabels()
        {
            Rect rect=PreviewRect();
            for(int z=0;z<rows;z++) for(int x=0;x<columns;x++)
            {
                if(model.At(new GridCell(x,z)).Phase==TilePhase.Broken) continue;
                Vector3 p=floorCamera.WorldToViewportPoint(transform.TransformPoint(LocalCell(new GridCell(x,z),.3f)));
                float sx=(rect.x+p.x*rect.width)*1920/Math.Max(1,Screen.width);
                float sy=(rect.y+(1-p.y)*rect.height)*1080/Math.Max(1,Screen.height);
                GUI.Label(new Rect(sx-42,sy+17,100,26),"C"+x+" R"+z,smallStyle);
            }
        }

        private void OnApplicationQuit()
        {
            quitLogged=true;
            if(model!=null) model.End(Now,"application_quit");
            if(log!=null) { log.Dispose();log=null; }
        }

        private void OnDestroy()
        {
            art?.Dispose();
            if(model!=null && !quitLogged) model.End(Now,"component_destroyed");
            if(log!=null) { log.Dispose();log=null; }
            if(board!=null) Destroy(board.gameObject);
            if(ownsCamera && floorCamera!=null) Destroy(floorCamera.gameObject);
            if(material!=null) Destroy(material);
            if(quad!=null) Destroy(quad); if(ring!=null) Destroy(ring);
            if(disk!=null) Destroy(disk); if(diamond!=null) Destroy(diamond);
            foreach(var mesh in crackMeshes) if(mesh!=null) Destroy(mesh);
            foreach(var mesh in fragmentMeshes) if(mesh!=null) Destroy(mesh);
        }
    }
}
