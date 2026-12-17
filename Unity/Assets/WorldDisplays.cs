using System;
using System.Collections.Generic;
using UnityEngine;

public partial class SpatialClient
{
    [Serializable] class Link {
        public string name="bind_display",id,display;
    }
    [Serializable] class Press { public string name="press_object",id; }
    DesktopSource desktop;
    List<DesktopSource.Bounds> monitors;
    int monitorIndex;
    float nextCapture;
    string displaySlot;
    readonly Dictionary<string,Renderer> panels=new();
    readonly Dictionary<string,Vector2> panelSizes=new();

    void StopSource(){
        desktop?.Dispose(); desktop=null;
        if(screen) PaintPanels();
    }

    void ToggleSource(){
        if(desktop!=null){StopSource();status="Spiegelung beendet";return;}
        try{
            monitors=DesktopSource.Displays();
            if(monitors.Count==0) throw new Exception("Kein Monitor gefunden");
            monitorIndex=Math.Min(monitorIndex,monitors.Count-1);
            desktop=new DesktopSource(monitors[monitorIndex]);
            desktop.Read();
            PaintPanels();
            status="Monitor lokal aktiv. Ziel über TV, Decke oder Codex wählen.";
        } catch(Exception e){StopSource();status=e.Message;}
    }

    void PaintPanels(bool redact=false){
        foreach(var pair in panels){
            if(!pair.Value || !state.TryGetValue(pair.Key,out var item)) continue;
            bool mirror=item.display=="desktop";
            Texture tex=mirror ? (redact?null:desktop?.texture) : (tvOff?null:screen);
            if(item.displayOff)tex=null;
            var size=panelSizes[pair.Key];
            if(tex!=null){
                float aspect=mirror?(float)tex.width/tex.height:16f/9;
                size=new Vector2(Mathf.Min(size.x,size.y*aspect),Mathf.Min(size.y,size.x/aspect));
            }
            pair.Value.transform.localScale=new Vector3(size.x,size.y,1);
            pair.Value.sharedMaterial.SetTexture("_BaseMap",tex??Texture2D.blackTexture);
        }
    }

    void SyncPanels(string slot){
        if(displaySlot!=slot){StopSource();displaySlot=slot;}
        foreach(var key in new List<string>(panels.Keys)){
            var r=panels[key];
            if(r && r.gameObject.activeInHierarchy && state.TryGetValue(key,out var item) &&
                (item.display=="desktop" || item.display=="browser"))continue;
            if(r && r.gameObject.activeInHierarchy){Destroy(r.sharedMaterial);Destroy(r.gameObject);}
            panels.Remove(key);panelSizes.Remove(key);
        }
        foreach(var i in state.Values){
            if((i.display!="desktop" && i.display!="browser") || panels.ContainsKey(i.id))continue;
            var root=objects[Root(i)];
            var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name="Display "+i.id;
            var col=panel.GetComponent<Collider>();col.enabled=false;Destroy(col);
            panel.transform.SetParent(root.transform,false);
            var position=Root(i)==i.id?Vector3.zero:Position(i.pos);
            var rotation=Root(i)==i.id?Quaternion.identity:Rotation(i.rot);
            Vector3 n=Vector3.back,up=Vector3.up;
            float w=i.size[0],h=i.size[1],d=i.size[2];
            if(i.id.EndsWith("_ceiling")||i.id.EndsWith("_floor")){
                n=i.id.EndsWith("_ceiling")?Vector3.down:Vector3.up;
                up=i.id.EndsWith("_ceiling")?Vector3.back:Vector3.forward;
                h=i.size[2];d=i.size[1];
            }else if(i.id.EndsWith("_left")||i.id.EndsWith("_right")){
                n=i.id.EndsWith("_left")?Vector3.right:Vector3.left;
                w=i.size[2];d=i.size[0];
            }else if(i.id.EndsWith("_back"))n=Vector3.forward;
            panel.transform.localPosition=position+rotation*(n*(d*.5f+.004f));
            panel.transform.localRotation=rotation*Quaternion.LookRotation(-n,up);
            var render=panel.GetComponent<Renderer>();
            render.sharedMaterial=new Material(Resources.Load<Material>("TVSurface"));
            render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            panels[i.id]=render;panelSizes[i.id]=new Vector2(w,h);
        }
        PaintPanels();
    }

    void DesktopTick(UnityEngine.InputSystem.Keyboard keys){
        if(keys!=null && keys.f4Key.wasPressedThisFrame)ToggleSource();
        if(desktop==null || Time.unscaledTime<nextCapture)return;
        nextCapture=Time.unscaledTime+.0667f;
        foreach(var pair in panels){
            var i=state[pair.Key];
            if(i.display=="desktop" && !i.displayOff && pair.Value && pair.Value.isVisible){
                try{desktop.Read();}catch(Exception e){StopSource();status=e.Message;}
                break;
            }
        }
    }

    void LinkDisplay(string id){
        if(id==null || !state.TryGetValue(id,out var item)){status="Kein passendes Objekt";return;}
        Send(JsonUtility.ToJson(new Link{id=id,display=item.display=="desktop"?"normal":"desktop"}));
    }

    void DisplayMenu(){
        if(monitors==null)monitors=DesktopSource.Displays();
        GUILayout.BeginHorizontal();
        if(monitors.Count>0){
            var b=monitors[monitorIndex];
            if(GUILayout.Button("Monitor "+(monitorIndex+1)+" · "+(b.right-b.left)+"×"+(b.bottom-b.top))){
                StopSource(); monitorIndex=(monitorIndex+1)%monitors.Count;
            }
        }
        if(GUILayout.Button(desktop==null?"Lokal freigeben  F4":"Spiegelung aus  F4"))ToggleSource();
        GUILayout.EndHorizontal();
        GUILayout.Label("Monitorbild zuweisen oder entfernen");
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("TV"))LinkDisplay(activeTV);
        if(GUILayout.Button("Decke"))LinkDisplay("studio_ceiling");
        if(GUILayout.Button("Auswahl"))LinkDisplay(selected);
        GUILayout.EndHorizontal();
    }
}
