using System;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

public partial class SpatialClient : MonoBehaviour
{
    [Serializable] public class Item {
        public string id, kind, color, behavior, target, parent, url, display, switchAction;
        public float[] pos, rot, size;
        public float mass, power, roughness, emission;
        public bool grab, displayOff, lightOff;
    }
    [Serializable] class Room { public float[] pos, size; }
    [Serializable] class World { public Item[] objects; public Room[] rooms; }
    [Serializable] class Message {
        public string[] models, slots, saves;
        public bool snapshot, busy;
        public int roomGeneration;
        public World world;
        public string status, error, shot, tvInfo, slot, roomInfo;
    }
    [Serializable] class Context { public float[] position, direction, point; public string selected, pointed; public bool desktopEnabled; }
    [Serializable] class Packet { public Context context; }
    [Serializable] class Move { public string name = "update_object", id; public float[] pos, rot; }
    [Serializable] class Settle { public string name="settle"; public Move[] steps; public int generation; }
    [Serializable] class Request { public string prompt, model; }
    string[] models = Array.Empty<string>();
    string model = "";
    void SelectModel(string value)
    {
        model = value;
        PlayerPrefs.SetString("CodexModel",model);
        PlayerPrefs.Save();
    }
    void Submit()
    {
        var prompt = CodexRoute.Prompt(input);
        if (busy) Send("{\"cancel\":true}");
        else if (prompt.Length==0) status="Gib zuerst einen Auftrag ein.";
        else if (CodexRoute.NeedsComputer(input)) OpenPC(prompt);
        else if (socket.State==WebSocketState.Open) {
            Send(JsonUtility.ToJson(new Request{prompt=prompt,model=model}));
            input="";
        } else status="Keine Serververbindung";
    }
    [Serializable] class Spawn {
        public string name="create_object", kind="box", color="#7395ee";
        public float[] pos, size={.65f,.65f,.65f};
        public float mass=1;
    }
    [Serializable] class Capture { public string shot, image; }

    void SpawnCube()
    {
        var view=eye.transform;
        var forward=Vector3.ProjectOnPlane(view.forward,Vector3.up).normalized;
        var right=Vector3.Cross(Vector3.up,forward);
        Physics.SyncTransforms();
        foreach (float depth in new[]{2.45f,1.95f,3.2f,1.25f}) {
            foreach (float side in new[]{0f,.92f,-.92f,1.84f,-1.84f}) {
                var point=view.position+forward*depth+right*side;
                point.y+=Mathf.Clamp(view.forward.y*depth,-1f,.85f)-.15f;
                if (Physics.CheckBox(point,Vector3.one*.35f) ||
                    Physics.Linecast(view.position,point)) continue;
                Send(JsonUtility.ToJson(new Spawn{pos=XYZ(point)}));
                status="Würfel angefordert …";
                return;
            }
        }
        status="Kein freier Platz in Blickrichtung.";
    }

    System.Collections.IEnumerator Screenshot(string id)
    {
        yield return new WaitForEndOfFrame();
        int width=Mathf.Clamp(Screen.width,320,1280);
        int height=Mathf.Clamp(Mathf.RoundToInt(width/eye.aspect),180,1024);
        var previousTarget=eye.targetTexture;
        var active=RenderTexture.active;
        var buffer=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
        try {
            PaintPanels(true);
            eye.targetTexture=buffer;
            eye.Render();
            RenderTexture.active=buffer;
            tex.ReadPixels(new Rect(0,0,width,height),0,0);
            Send(JsonUtility.ToJson(new Capture{shot=id,image=Convert.ToBase64String(tex.EncodeToJPG(76))}));
        } finally {
            PaintPanels();
            eye.targetTexture=previousTarget;
            RenderTexture.active=active;
            RenderTexture.ReleaseTemporary(buffer);
            Destroy(tex);
        }
    }

    readonly Dictionary<string,Item> state = new();
    readonly Dictionary<string,GameObject> objects = new();
    readonly ClientWebSocket socket = new();
    readonly SemaphoreSlim mutex = new(1);
    readonly CancellationTokenSource stop = new();
    CharacterController body;
    Camera eye;
    Rigidbody held;
    string selected, input = "", status = "Verbinde …";
    bool menu = true, busy, turning, smooth;
    float pitch=14f, vertical, nextContext;
    Vector3 grabTarget, grabOffset;
    Quaternion grabRotation, initialHand;
    Collider[] heldShapes;
    float grabRadius;
    float distance;
    static string Root(Item i) => string.IsNullOrEmpty(i.parent) ? i.id : i.parent;
    static Vector3 Position(float[] v) => new(v[0], v[1], -v[2]);
    static float[] XYZ(Vector3 v) => new[]{v.x,v.y,-v.z};
    static Quaternion Rotation(float[] r) => Quaternion.AngleAxis(-r[0],Vector3.right)
        * Quaternion.AngleAxis(-r[1],Vector3.up) * Quaternion.AngleAxis(r[2],Vector3.forward);

    // Invert the XYZ convention used by the shared world, including the Z reflection.
    static float[] Degrees(Quaternion q)
    {
        var m=Matrix4x4.Rotate(q);
        var y=Mathf.Asin(Mathf.Clamp(m.m02,-1,1));
        bool pole=Mathf.Abs(m.m02)>.999999f;
        float x=pole?Mathf.Atan2(m.m21,m.m11):Mathf.Atan2(-m.m12,m.m22);
        float z=pole?0:Mathf.Atan2(-m.m01,m.m00);
        return new[]{-x*Mathf.Rad2Deg,-y*Mathf.Rad2Deg,z*Mathf.Rad2Deg};
    }
    async void Start()
    {
        screen=new Texture2D(2,2,TextureFormat.RGB24,false); screen.SetPixels(new[]{Color.black,Color.black,Color.black,Color.black}); screen.Apply();
        Time.fixedDeltaTime=1f/90f;
        body = gameObject.AddComponent<CharacterController>();
        body.height = 1.75f; body.radius = .26f; body.center = Vector3.up * .88f;
        transform.position = new Vector3(0,.01f,-3);
        eye = new GameObject("Eyes",typeof(AudioListener)).AddComponent<Camera>();
        eye.transform.SetParent(transform,false);
        eye.nearClipPlane = .04f;
        eye.transform.localPosition = Vector3.up * 1.65f;
        eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
        StartRig();
        InitInterface();
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.68f,.75f,.86f);
        RenderSettings.ambientEquatorColor = new Color(.55f,.61f,.69f);
        RenderSettings.ambientGroundColor = new Color(.36f,.42f,.52f);
        var sun = new GameObject("Daylight").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = .58f;
        sun.shadows = vr ? LightShadows.Hard : LightShadows.Soft;
        sun.shadowBias=.04f; sun.shadowNormalBias=.18f; sun.transform.rotation = Quaternion.Euler(53,38,0);
        try {
            int port=int.TryParse(Environment.GetEnvironmentVariable("SPATIAL_PORT"),out int custom)?custom:9417;
            await socket.ConnectAsync(new Uri("ws://127.0.0.1:"+port),stop.Token);
            status = "Lokal verbunden";
            byte[] buf = new byte[65536];
            while (socket.State == WebSocketState.Open) {
                using var stream = new MemoryStream();
                WebSocketReceiveResult part;
                do {
                    part = await socket.ReceiveAsync(new ArraySegment<byte>(buf),stop.Token);
                    if (part.MessageType == WebSocketMessageType.Close) { status="Server getrennt"; return; }
                    stream.Write(buf,0,part.Count);
                } while (!part.EndOfMessage);
                // JsonUtility creates nested defaults even when the frame only contains a status.
                try {
                    if(part.MessageType==WebSocketMessageType.Binary){screen.LoadImage(stream.ToArray(),false);continue;}
                    var m=JsonUtility.FromJson<Message>(Encoding.UTF8.GetString(stream.ToArray()));
                    if(m.models?.Length>0) {
                        models=Array.FindAll(m.models,id=>id!=null && System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-zA-Z0-9][a-zA-Z0-9._-]{0,79}$"));
                        var saved=PlayerPrefs.GetString("CodexModel","");
                        model=Array.IndexOf(models,saved)>=0?saved:"";
                        if(menu) DrawMenu();
                    }
                    if(!string.IsNullOrEmpty(m.tvInfo)) tvInfo=m.tvInfo;
                    if (m.snapshot && m.world?.objects!=null) {
                        bool changed = roomGeneration!=0 && roomGeneration!=m.roomGeneration;
                        if(changed) {
                            StopSource();
                            CloseDock();
                            selected=null;
                            held=null;
                            heldShapes=null;
                            if(watching) Navigate(Page.Screens);
                        }
                        Sync(m.world,changed);
                        RefreshScreens();
                        SyncPanels(m.slot);
                        if(changed) ReturnToRoom(m.world);
                        UpdateSaves(m);
                        if (status=="Würfel angefordert …") status="Welt aktualisiert";
                        Debug.Log("Spatial sync: "+state.Count+" parts, "+objects.Count+" roots");
                    }
                    if (!string.IsNullOrEmpty(m.shot) && !XRSettings.isDeviceActive)
                        StartCoroutine(Screenshot(m.shot));
                    if (!string.IsNullOrEmpty(m.status)) { status=m.status; busy=m.busy; }
                    if (!string.IsNullOrEmpty(m.error)) status=m.error;
                } catch(Exception e) {
                    status="Nachricht übersprungen: "+e.Message;
                    Debug.LogException(e);
                }
            }
        } catch(Exception e) { status = e.Message; Debug.LogException(e); }
    }
    async void Send(string json)
    {
        if (socket.State != WebSocketState.Open) { status="Keine Serververbindung"; return; }
        await mutex.WaitAsync();
        try { await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
            WebSocketMessageType.Text,true,stop.Token); }
        catch(Exception e) { status = e.Message; Debug.LogException(e); }
        finally { mutex.Release(); }
    }
    void OnDestroy() { Application.onBeforeRender -= LateHands; CloseInterface(); StopSource(); Destroy(screen); stop.Cancel(); socket.Dispose(); Cursor.lockState = CursorLockMode.None; }
    void ReturnToRoom(World world)
    {
        var spawn=new Vector3(0,.01f,-3);
        if(world.rooms?.Length>0) {
            var room=world.rooms[0];
            spawn=Position(room.pos)+Vector3.up*.01f-Vector3.forward*Mathf.Min(3,room.size[2]*.25f);
        }
        var offset=Vector3.ProjectOnPlane(eye.transform.position-transform.position,Vector3.up);
        var delta=spawn-offset-transform.position;
        body.enabled=false;
        transform.position+=delta;
        body.enabled=true;
        vertical=0;
        if(vr && menu) menuCenter+=delta;
    }

    void Sync(World w,bool rebuild=false)
    {

        // One unscaled transform and one Rigidbody per assembly.
        var dirty = new HashSet<string>();
        var next = new Dictionary<string,Item>();
        foreach(var i in w.objects) {
            next[i.id]=i;
            if (!state.TryGetValue(i.id,out var old) || rebuild || JsonUtility.ToJson(old)!=JsonUtility.ToJson(i)) {
                dirty.Add(Root(i));
                if (old!=null) dirty.Add(Root(old));
            }
        }
        foreach(var i in state.Values) if (!next.ContainsKey(i.id)) dirty.Add(Root(i));
        foreach(var id in dirty) {
            if (!objects.TryGetValue(id,out var old)) continue;
            if (held && held.gameObject == old) held=null;
            foreach(var r in old.GetComponentsInChildren<Renderer>()) Destroy(r.sharedMaterial);
            old.SetActive(false); Destroy(old); objects.Remove(id);
        }
        state.Clear();
        foreach(var i in w.objects) {
            state[i.id]=i;
            if (!dirty.Contains(i.id) || Root(i)!=i.id) continue;
            var g=objects[i.id]=new GameObject(i.id);
            g.transform.SetPositionAndRotation(Position(i.pos),Rotation(i.rot));
            if (i.kind!="light" && (i.grab || i.mass>0)) {
                var rb=g.AddComponent<Rigidbody>();
                rb.mass=Mathf.Max(.01f,i.mass);
                rb.isKinematic=i.mass==0 || i.behavior!="none";
                rb.interpolation=RigidbodyInterpolation.Interpolate;
                if (!rb.isKinematic) rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            }
        }
        foreach(var i in w.objects) {
            var id=Root(i);
            if (!dirty.Contains(id)) continue;
            bool light=i.kind=="light";
            var g=light ? new GameObject(i.id) : GameObject.CreatePrimitive(i.kind switch {
                "browser"=>PrimitiveType.Quad, "sphere"=>PrimitiveType.Sphere, "cylinder"=>PrimitiveType.Cylinder, _=>PrimitiveType.Cube });
            g.name=i.id;
            g.transform.SetParent(objects[id].transform,false);
            if (id!=i.id) {
                g.transform.localPosition=Position(i.pos);
                g.transform.localRotation=Rotation(i.rot);
            }
            ColorUtility.TryParseHtmlString(i.color,out var color);
            if (light) {
                var l=g.AddComponent<Light>(); l.type=LightType.Point;
                l.color=color; l.range=15; l.intensity=i.lightOff?0:i.power;
                continue;
            }
            g.transform.localScale=new Vector3(i.size[0],i.size[1]*(i.kind=="cylinder" ? .5f : 1),i.size[2]);
            if (i.kind=="sphere" && i.size[0]!=i.size[2]) {
                var sphere=g.GetComponent<SphereCollider>(); sphere.enabled=false;
                Destroy(sphere); g.AddComponent<BoxCollider>();
            }
            if (i.kind=="browser") {
                var col=g.GetComponent<Collider>();col.enabled=false;Destroy(col);g.AddComponent<BoxCollider>();
                var display=g.GetComponent<Renderer>();display.sharedMaterial=new Material(Resources.Load<Material>("TVSurface"));
                display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;continue;
            }
            var template=Resources.Load<Material>(i.emission>0?"StudioGlow":"StudioLit");
            var mat=template ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color=color; mat.SetFloat("_Smoothness",1-i.roughness);
            if (i.kind=="wall") RoomFinish.Apply(mat,i.id,i.size);
            if (i.emission>0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor",color*i.emission); }
            var rend=g.GetComponent<Renderer>(); rend.sharedMaterial=mat;
            if (i.kind=="wall") rend.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
    readonly Collider[] nearby = new Collider[32];
    void TryGrab(Ray ray, RaycastHit hit, Quaternion hand)
    {
        Rigidbody target = null;
        float range = hit.distance;
        if (vr) {
            var palm = Pointer.Palm.position;
            int count = Physics.OverlapSphereNonAlloc(palm,.115f,nearby,WorldMask);
            float best = float.MaxValue;
            for (int i=0; i<count; i++) {
                var rb = nearby[i].attachedRigidbody;
                if (!rb || !state.TryGetValue(rb.name,out var root) || !root.grab) continue;
                float gap = (nearby[i].ClosestPoint(palm) - palm).sqrMagnitude;
                if (gap >= best) continue;
                best = gap;
                target = rb;
                range = 0;
            }
        }
        if (!target && hit.collider && range < 5) target = hit.rigidbody;
        if (!target || !state.TryGetValue(target.name,out var item) || !item.grab) return;
        held = target;
        selected = item.id;
        // Even a normally fixed prop participates in the solver while carried.
        held.isKinematic = false;
        held.useGravity = false;
        if (item.mass==0) held.mass=1;
        held.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        heldShapes = held.GetComponentsInChildren<Collider>();
        grabRadius = .1f;
        foreach (var shape in heldShapes) {
            if (!shape.enabled) continue;
            Physics.IgnoreCollision(shape,body,true);
            grabRadius = Mathf.Max(grabRadius, Vector3.Distance(shape.bounds.center,held.worldCenterOfMass)
                + shape.bounds.extents.magnitude);
        }
        distance = range;
        grabTarget = held.position;
        grabOffset = held.position-ray.GetPoint(distance);
        initialHand = hand;
        grabRotation = held.rotation;
        held.linearVelocity = held.angularVelocity = Vector3.zero;
        held.WakeUp();
    }

    bool Activate(Item chosen)
    {
        var button = string.IsNullOrEmpty(chosen.switchAction) || chosen.switchAction=="none"
            ? state[Root(chosen)] : chosen;
        selected = button.id;
        if (!string.IsNullOrEmpty(button.switchAction) && button.switchAction!="none") {
            if (button.switchAction.StartsWith("media_"))
                status = MediaButtons.Press(button.switchAction) ? "Medientaste gesendet" : "Medientaste abgelehnt";
            else Send(JsonUtility.ToJson(new Press{id=button.id}));
            return true;
        }
        if (chosen.kind=="browser" && chosen.display!="desktop") {
            FocusTV(chosen.id);
            return true;
        }
        return false;
    }

    void Update()
    {
        var k = Keyboard.current;
        var mouse = Mouse.current;
        if (vr && VRStartup.Failed) {
            vr=false;
            eye.cullingMask=worldLayers;
            Application.onBeforeRender-=LateHands;
            eye.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled=false;
            eye.transform.SetParent(transform,false);
            eye.transform.localPosition=Vector3.up*1.65f;
            InitInterface();
            status="OpenXR fehlt. Verbinde die Quest und starte Spatial erneut.";
        }
        DesktopTick(k);
        if (vr && !ReadTracking()) {
            if (recording) StopRecording();
            if (held) ReleaseGrab(true);
            return;
        }
        KeyboardTick(k);
        Cursor.lockState = menu || vr ? CursorLockMode.None : CursorLockMode.Locked;
        Vector2 move = Vector2.zero;
        bool grip=false, jump=false, click=false;
        if (vr) QuestInput(out move,out jump,out grip,out click);
        else if (mouse!=null) {
            click=mouse.leftButton.wasPressedThisFrame;
            if (!menu && k!=null) {
                var motion = mouse.delta.ReadValue();
                if (held && k.rKey.isPressed) {
                    // Rotate the target in view space, leaving the grip distance and physics drive intact.
                    var view=eye.transform;
                    float roll=Mathf.Clamp(mouse.scroll.ReadValue().y,-1f,1f)*15f;
                    var turn=Quaternion.AngleAxis(roll,view.forward)
                        * Quaternion.AngleAxis(-motion.x*.35f,view.up)
                        * Quaternion.AngleAxis(motion.y*.35f,view.right);
                    grabRotation=(turn*grabRotation).normalized;
                } else {
                    transform.Rotate(0,motion.x*.1f,0);
                    pitch = Mathf.Clamp(pitch-motion.y*.1f,-86,86);
                    eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
                }
                move = new Vector2(k.dKey.ReadValue()-k.aKey.ReadValue(),k.wKey.ReadValue()-k.sKey.ReadValue());
                jump = k.spaceKey.wasPressedThisFrame;
                grip = mouse.leftButton.isPressed;
            }
        }
        if (state.Count>0) MovePlayer(move,jump);
        Ray ray = vr && Pointer.Tracked ? Pointer.Ray : new Ray(eye.transform.position,eye.transform.forward);
        Quaternion hand = vr ? Pointer.Palm.rotation : eye.transform.rotation;
        bool found = Physics.Raycast(ray,out var hit,30,WorldMask);
        bool consumed = InterfaceTick(ray,found ? hit.distance : 30,click);
        if (!consumed && click && found && state.TryGetValue(hit.collider.name,out var chosen))
            consumed = Activate(chosen);
        if (!held && grip && !gripHeld && (!consumed || vr) && !menu) TryGrab(ray,hit,hand);
        gripHeld = grip;
        if (held) {
            if (grip && !menu) {
                var delta = vr ? hand*Quaternion.Inverse(initialHand) : Quaternion.identity;
                grabTarget = ray.GetPoint(distance)+delta*grabOffset;
                targetRotation = delta*grabRotation;
            } else ReleaseGrab(menu || (vr && !Pointer.Tracked));
        }
        UpdateWorld(ray,found,hit);
    }

    Quaternion targetRotation;

    void FixedUpdate()
    {
        if (!held) return;
        // A bounded velocity drive leaves collision resolution and sliding to PhysX.
        // Match the centre of mass as well as the rotation for asymmetric assemblies.
        float dt = Time.fixedDeltaTime;
        float gain = (1f-Mathf.Exp(-34f*dt))/dt;
        var rotationError = targetRotation * Quaternion.Inverse(held.rotation);
        rotationError.ToAngleAxis(out float angle,out Vector3 axis);
        if (angle>180f) angle-=360f;
        var spin = angle==0 ? Vector3.zero : axis*(angle*Mathf.Deg2Rad*gain);
        held.angularVelocity = Vector3.ClampMagnitude(spin,Mathf.Min(10f,4f/grabRadius));
        var radius = held.worldCenterOfMass-held.position;
        var desired = (grabTarget-held.position)*gain + Vector3.Cross(held.angularVelocity,radius);
        var speed = Vector3.ClampMagnitude(desired,13f);
        // Stop the normal component just before a fixed surface, keeping tangential motion.
        if (speed.sqrMagnitude>.0001f &&
            held.SweepTest(speed.normalized,out var hit,speed.magnitude*dt+.003f,QueryTriggerInteraction.Ignore) &&
            (!hit.rigidbody || hit.rigidbody.isKinematic)) {
            float into = -Vector3.Dot(desired,hit.normal);
            float allowed = Mathf.Max(0,hit.distance-.003f)/dt *
                            Mathf.Max(0,-Vector3.Dot(speed.normalized,hit.normal));
            if (into>allowed)
                speed = Vector3.ClampMagnitude(desired+hit.normal*(into-allowed),13f);
        }
        held.linearVelocity = speed;
    }

    void ReleaseGrab(bool stopMotion)
    {
        var item = state[held.name];
        foreach (var shape in heldShapes)
            if (shape && shape.enabled) Physics.IgnoreCollision(shape,body,false);
        heldShapes = null;
        held.useGravity = true;
        // Throw with actual post-contact velocity, never accumulated hand movement behind a wall.
        if (stopMotion || item.mass==0 || item.behavior!="none")
            held.linearVelocity = held.angularVelocity = Vector3.zero;
        if (item.mass==0 || item.behavior!="none") {
            held.collisionDetectionMode=CollisionDetectionMode.Discrete;
            held.isKinematic=true;
            held.mass=Mathf.Max(.01f,item.mass);
            Send(JsonUtility.ToJson(new Move{id=item.id,pos=XYZ(held.position),rot=Degrees(held.rotation)}));
        }
        held=null;
    }

    void UpdateWorld(Ray ray,bool found,RaycastHit hit)
    {
        foreach(var pair in state) {
            if (Root(pair.Value)!=pair.Key) continue;
            var t = objects[pair.Key].transform;
            if (held && t==held.transform) continue;
            var obj = pair.Value;
            if (obj.behavior=="spin") t.Rotate(0,60*Time.deltaTime,0);
            if (obj.behavior=="float") t.position=Position(obj.pos)+Vector3.up*Mathf.Sin(Time.time*2)*.24f;
            if (obj.behavior=="slide") t.position=Position(obj.pos)+Vector3.right*Mathf.Sin(Time.time)*1.6f;
        }
        if (Time.time>nextContext) {
            nextContext=Time.time+.35f;
            var moves = new List<Move>();
            foreach(var pair in state) {
                var i=pair.Value;
                if (Root(i)!=i.id || i.mass<=0 || i.behavior!="none") continue;
                var rb=objects[i.id].GetComponent<Rigidbody>();
                if (rb && rb!=held && rb.IsSleeping() && ((rb.position-Position(i.pos)).sqrMagnitude>.0001f || Quaternion.Angle(rb.rotation,Rotation(i.rot))>.5f))
                    moves.Add(new Move{id=i.id,pos=XYZ(rb.position),rot=Degrees(rb.rotation)});
                if (moves.Count>=100) break;
            }
            if (moves.Count>0) Send(JsonUtility.ToJson(new Settle{steps=moves.ToArray(),generation=roomGeneration}));
            Send(JsonUtility.ToJson(new Packet{context=new Context{position=XYZ(eye.transform.position),
                direction=XYZ(ray.direction),point=XYZ(found?hit.point:ray.GetPoint(3)),
                selected=selected,desktopEnabled=desktop!=null,pointed=found?hit.collider.name:""}}));
        }
    }
}
