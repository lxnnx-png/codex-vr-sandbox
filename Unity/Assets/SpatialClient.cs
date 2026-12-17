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
using XRDevices = UnityEngine.XR.InputDevices;
using Features = UnityEngine.XR.CommonUsages;

public partial class SpatialClient : MonoBehaviour
{
    [Serializable] public class Item {
        public string id, kind, color, behavior, target, parent, url, display, switchAction;
        public float[] pos, rot, size;
        public float mass, power, roughness, emission;
        public bool grab, displayOff, lightOff;
    }
    [Serializable] class World { public Item[] objects; }
    [Serializable] class Message { public bool snapshot; public World world; public string status, error, shot, tvInfo, slot; public bool busy; }
    [Serializable] class Context { public float[] position, direction, point; public string selected, pointed; public bool desktopEnabled; }
    [Serializable] class Packet { public Context context; }
    [Serializable] class Move { public string name = "update_object", id; public float[] pos, rot; }
    [Serializable] class Settle { public string name="settle"; public Move[] steps; }
    [Serializable] class Request { public string prompt; }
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
    bool menu = true, busy, pressed, turning, smooth;
    float pitch=14f, vertical, nextContext;
    Vector3 previous, velocity, angular, grabOffset;
    Quaternion previousHand;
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
        body = gameObject.AddComponent<CharacterController>();
        body.height = 1.75f; body.radius = .26f; body.center = Vector3.up * .88f;
        transform.position = new Vector3(0,.01f,-3);
        eye = new GameObject("Eyes",typeof(AudioListener)).AddComponent<Camera>();
        eye.transform.SetParent(transform,false);
        eye.nearClipPlane = .04f;
        eye.transform.localPosition = Vector3.up * 1.65f;
        eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.57f,.585f,.62f);
        var sun = new GameObject("Daylight").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = .62f;
        sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(53,38,0);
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
                    if(!string.IsNullOrEmpty(m.tvInfo)) tvInfo=m.tvInfo;
                    if (m.snapshot && m.world?.objects!=null) {
                        Sync(m.world);
                        RefreshScreens();
                        SyncPanels(m.slot);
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
    void OnDestroy() { StopSource(); Destroy(screen); stop.Cancel(); socket.Dispose(); Cursor.lockState = CursorLockMode.None; }
    void Sync(World w)
    {

        // One unscaled transform and one Rigidbody per assembly.
        var dirty = new HashSet<string>();
        var next = new Dictionary<string,Item>();
        foreach(var i in w.objects) {
            next[i.id]=i;
            if (!state.TryGetValue(i.id,out var old) || JsonUtility.ToJson(old)!=JsonUtility.ToJson(i)) {
                dirty.Add(Root(i));
                if (old!=null) dirty.Add(Root(old));
            }
        }
        foreach(var i in state.Values) if (!next.ContainsKey(i.id)) dirty.Add(Root(i));
        foreach(var id in dirty) {
            if (!objects.TryGetValue(id,out var old)) continue;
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
    void Update()
    {
        var k = Keyboard.current; DesktopTick(k); var mouse = Mouse.current;
        bool vr = XRSettings.isDeviceActive;
        if (k!=null && k.f2Key.wasPressedThisFrame && !vr) SpawnCube();
        if (k!=null && k.escapeKey.wasPressedThisFrame) { if(watching) watching=false; else menu=!menu; }
        if(k!=null && k.f3Key.wasPressedThisFrame && !vr){if(watching)watching=false;else FocusTV(activeTV);}
        Cursor.lockState = menu || vr ? CursorLockMode.None : CursorLockMode.Locked;
        Vector2 move = Vector2.zero;
        bool grip = false, jump = false;
        Quaternion hand=eye.transform.rotation;
        Ray ray = new Ray(eye.transform.position,eye.transform.forward);
        if (vr) {
            var head = XRDevices.GetDeviceAtXRNode(XRNode.Head);
            head.TryGetFeatureValue(Features.devicePosition,out var hp);
            head.TryGetFeatureValue(Features.deviceRotation,out var hr);
            eye.transform.localPosition = hp + (hp.y<.5f ? Vector3.up*1.65f : Vector3.zero);
            eye.transform.localRotation = hr;
            var right = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
            XRDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(Features.primary2DAxis,out move);
            right.TryGetFeatureValue(Features.primary2DAxis,out var stick);
            if (smooth) transform.Rotate(0,stick.x*100*Time.deltaTime,0);
            else if (!turning && Mathf.Abs(stick.x)>.65f) transform.Rotate(0,Mathf.Sign(stick.x)*30,0);
            turning = Mathf.Abs(stick.x)>.45f;
            right.TryGetFeatureValue(Features.gripButton,out grip);
            right.TryGetFeatureValue(Features.primaryButton,out jump);
            if (right.TryGetFeatureValue(Features.devicePosition,out var pos) &&
                right.TryGetFeatureValue(Features.deviceRotation,out var rot))
                { hand=transform.rotation*rot; ray = new Ray(transform.TransformPoint(pos + (hp.y<.5f ? Vector3.up*1.65f : Vector3.zero)),transform.rotation*rot*Vector3.forward); }
        } else if (!menu && k!=null && mouse!=null) {
            var delta = mouse.delta.ReadValue()*.1f;
            transform.Rotate(0,delta.x,0); pitch = Mathf.Clamp(pitch-delta.y,-86,86);
            eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
            move = new Vector2(k.dKey.ReadValue()-k.aKey.ReadValue(),k.wKey.ReadValue()-k.sKey.ReadValue());
            jump = k.spaceKey.wasPressedThisFrame; grip = mouse.leftButton.isPressed;
        }
        if (body.isGrounded) vertical = jump ? 5 : -1;
        vertical -= 9.81f*Time.deltaTime;
        body.Move((transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(move.x,0,move.y),1))*3.5f+Vector3.up*vertical)*Time.deltaTime);
        if (transform.position.y < -15) { body.enabled=false; transform.position=Vector3.up; body.enabled=true; vertical=0; }
        bool found = Physics.Raycast(ray,out var hit,30);
        if (grip && !pressed && found && state.TryGetValue(hit.collider.name,out var chosen)) {
            var button=string.IsNullOrEmpty(chosen.switchAction)||chosen.switchAction=="none"?state[Root(chosen)]:chosen;
            if(!string.IsNullOrEmpty(button.switchAction) && button.switchAction!="none"){
                selected=button.id;
                if(button.switchAction.StartsWith("media_"))
                    status=MediaButtons.Press(button.switchAction)?"Medientaste an Windows gesendet":"Windows hat die Medientaste abgelehnt";
                else Send(JsonUtility.ToJson(new Press{id=button.id}));
                pressed=true;return;
            }
            if(chosen.kind=="browser" && chosen.display!="desktop" && !vr){FocusTV(chosen.id);pressed=true;return;}
            chosen=state[Root(chosen)]; selected = chosen.id;
            if (chosen.grab && hit.distance<5) {
                held=hit.rigidbody;
                held.collisionDetectionMode=CollisionDetectionMode.Discrete; held.isKinematic=true; held.detectCollisions=false;
                distance=Mathf.Max(.6f,hit.distance);
                previous=held.position; grabOffset=previous-ray.GetPoint(distance);
                previousHand=hand; velocity=angular=Vector3.zero;
            }
        }
        pressed = grip;
        if (held) {
            if (grip) {
                float dt=Mathf.Max(.001f,Time.deltaTime), blend=1-Mathf.Exp(-28*dt);
                if (vr) {
                    var delta=hand*Quaternion.Inverse(previousHand);
                    previousHand=hand;
                    delta.ToAngleAxis(out float angle,out Vector3 axis);
                    if (angle>180) angle-=360;
                    angular=Vector3.Lerp(angular,axis*(angle*Mathf.Deg2Rad/dt),blend);
                    held.rotation=delta*held.rotation; grabOffset=delta*grabOffset;
                }
                var p=ray.GetPoint(distance)+grabOffset;
                velocity=Vector3.ClampMagnitude(Vector3.Lerp(velocity,(p-previous)/dt,blend),13);
                held.position = previous = p;
            } else {
                var obj = state[held.name]; held.isKinematic = obj.mass==0 || obj.behavior!="none";
                held.detectCollisions=true;
                if (!held.isKinematic) {
                    held.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic; held.linearVelocity=velocity;
                    held.angularVelocity=Vector3.ClampMagnitude(angular,12);
                }
                else Send(JsonUtility.ToJson(new Move{id=obj.id,pos=XYZ(held.position),rot=Degrees(held.rotation)}));
                held=null;
            }
        }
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
            if (moves.Count>0) Send(JsonUtility.ToJson(new Settle{steps=moves.ToArray()}));
            Send(JsonUtility.ToJson(new Packet{context=new Context{position=XYZ(eye.transform.position),
                direction=XYZ(ray.direction),point=XYZ(found?hit.point:ray.GetPoint(3)),
                selected=selected,desktopEnabled=desktop!=null,pointed=found?hit.collider.name:""}}));
        }
    }
    void OnGUI()
    {
        if(desktop!=null) GUI.Box(new Rect(Screen.width-228,8,220,26),"Monitor lokal aktiv · F4 stoppt");
        if(watching){TVPanel();return;}
        if (!menu) { GUI.Label(new Rect(Screen.width/2,Screen.height/2,20,20),"+"); return; }
        GUILayout.BeginArea(new Rect(24,24,420,Mathf.Min(Screen.height-32,418)),GUI.skin.box);
        GUILayout.Label("Spatial    /    Esc zum Bewegen");
        var ev=Event.current;
        bool submit=!busy && ev.type==EventType.KeyDown &&
            (ev.keyCode==KeyCode.Return || ev.keyCode==KeyCode.KeypadEnter);
        if(submit) ev.Use();
        input=GUILayout.TextField(input,6000);
        bool computer=CodexRoute.NeedsComputer(input);
        GUILayout.Label(computer?"PC-Auftrag · Freigaben im Terminal":"Spatial · Welt, Bildschirm und Schalter");
        if (GUILayout.Button(busy?"Abbrechen":"Codex") || submit) {
            var prompt=CodexRoute.Prompt(input);
            if(busy) Send("{\"cancel\":true}");
            else if(prompt.Length==0) status="Gib zuerst einen Auftrag ein.";
            else if(computer) OpenPC(prompt);
            else if(socket.State==WebSocketState.Open) {
                Send(JsonUtility.ToJson(new Request{prompt=prompt}));
                input="";
            } else status="Keine Serververbindung";
        }
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Würfel")) SpawnCube();
        if (GUILayout.Button("Undo")) Send("{\"name\":\"undo\"}");
        if (GUILayout.Button("Redo")) Send("{\"name\":\"redo\"}");
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("Fernseher  F3")) FocusTV(activeTV);
        GUILayout.EndHorizontal();
        if(activeTV!=null) GUILayout.Label(tvInfo);
        DisplayMenu();
        smooth=GUILayout.Toggle(smooth,"Smooth Turn");
        GUILayout.Label(status);
        GUILayout.EndArea();
    }
}



