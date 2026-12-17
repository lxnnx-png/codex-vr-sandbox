using System;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class SpatialClient
{
    Renderer dockTarget;
    string dockId;
    float nextScroll;
    bool dockWindows;
    static readonly Vector2 Outside = new Vector2(-1,-1);

    void CloseDock()
    {
        dockTarget=null;
        dockId=null;
        dock.Visible=false;
        keyboard.Visible=false;
        keysOpen=false;
    }

    void ToggleKeys()
    {
        keysOpen=!keysOpen;
        keyboard.Visible=keysOpen;
        if (menu) Layout();
        if (keysOpen) DrawKeys();
    }

    void DrawKeys()
    {
        keyboard.Clear();
        keyboard.Background();
        string[] rows=symbols
            ? new[]{"1234567890","@#€%&*+-=/","!?.,:;_()","[]{}<>~|\\"}
            : new[]{"1234567890ß","qwertzuiopü","asdfghjklöä","yxcvbnm,.-@"};
        for(int i=0;i<rows.Length;i++) {
            float width=888f/rows[i].Length;
            for(int j=0;j<rows[i].Length;j++) {
                string key=rows[i][j].ToString();
                if (shift) key=key.ToUpperInvariant();
                keyboard.Button(new Rect(19+j*width,13+i*57,width-6,51),key,()=>{
                    TypeValue(key);
                    if (shift) { shift=false; DrawKeys(); }
                },false,26);
            }
        }
        void Key(float x,float w,string name,Action press,bool active=false) =>
            keyboard.Button(new Rect(x,243,w,56),name,press,active,20);
        Key(19,95,"Shift",()=>{shift=!shift;DrawKeys();},shift);
        Key(120,89,symbols?"ABC":"#+=",()=>{symbols=!symbols;DrawKeys();});
        Key(215,78,"Tab",()=>Special("Tab"));
        Key(299,227,"Leertaste",()=>TypeValue(" "));
        Key(532,118,"Löschen",()=>Special("Backspace"));
        Key(656,123,"Enter",()=>Special("Enter"),true);
        Key(785,116,"Fertig",ToggleKeys);
    }

    void TypeValue(string value)
    {
        if(field==Field.SaveName) {
            if(pendingRoomAction!=null) return;
            foreach(char c in value) {
                if(saveName.Length==40) break;
                if(char.IsLetterOrDigit(c) || " _-".Contains(c.ToString())) saveName+=c;
            }
            return;
        }
        if(field==Field.Windows) {
            if(vr && controlDesktop && desktop!=null) DesktopPointer.Type(value,false);
        } else if(field==Field.Browser) Control("text",value);
        else if(field==Field.Address) address+=value.Substring(0,Math.Min(value.Length,Math.Max(0,2048-address.Length)));
        else input+=value.Substring(0,Math.Min(value.Length,Math.Max(0,6000-input.Length)));
    }

    bool selectAll;
    void Special(string key)
    {
        if(field==Field.SaveName) {
            if(pendingRoomAction!=null) return;
            if(key=="Enter") SaveRoom();
            if(key=="Backspace" || key=="Delete")
                saveName=selectAll ? "" : saveName.Substring(0,Math.Max(0,saveName.Length-1));
            selectAll=false;
            return;
        }
        if (field==Field.Windows) {
            if(vr && controlDesktop && desktop!=null) DesktopPointer.Type(key,true);
        } else if(field==Field.Browser) Control("key",key);
        else if(key=="Enter") {
            if(field==Field.Address) GoToUrl();
            else if(!busy) Submit();
        } else if(key=="Backspace" || key=="Delete") {
            if(field==Field.Address) address=selectAll ? "" : address.Substring(0,Math.Max(0,address.Length-1));
            else input=selectAll ? "" : input.Substring(0,Math.Max(0,input.Length-1));
        }
        selectAll=false;
    }

    bool Editing => menu && (watching || page==Page.Codex || page==Page.Saves);
    void TypeCharacter(char c)
    {
        if(!Application.isFocused || !Editing || char.IsControl(c) || physical.ctrlKey.isPressed || vr && controlDesktop) return;
        if(selectAll) Special("Delete");
        TypeValue(c.ToString());
    }

    void KeyboardTick(Keyboard k)
    {
        if(recording && Time.realtimeSinceStartup-voiceStart>24) EndVoice();
        if(physical!=k) {
            if(physical!=null) physical.onTextInput-=TypeCharacter;
            physical=k;
            if(k!=null) k.onTextInput+=TypeCharacter;
        }
        if(k==null) return;
        if(k.escapeKey.wasPressedThisFrame) {
            if(watching) Navigate(Page.Screens);
            else SetMenu(!menu);
        }
        if (vr) return;
        if(k.f2Key.wasPressedThisFrame) SpawnCube();
        if(k.f3Key.wasPressedThisFrame) {
            if(watching) Navigate(Page.Screens);
            else FocusTV(activeTV);
        }
        if(!Editing) return;
        if(k.ctrlKey.isPressed && k.aKey.wasPressedThisFrame) {
            if(field==Field.Browser) Special("Control+a");
            else selectAll=true;
        }
        if(k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) {
            if(selectAll) Special("Delete");
            TypeValue(GUIUtility.systemCopyBuffer);
        }
        if(k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Special("Enter");
        if(k.backspaceKey.wasPressedThisFrame) Special("Backspace");
        if(k.deleteKey.wasPressedThisFrame) Special("Delete");
        if(k.tabKey.wasPressedThisFrame) Special("Tab");
        if(k.leftArrowKey.wasPressedThisFrame) Special("ArrowLeft");
        if(k.rightArrowKey.wasPressedThisFrame) Special("ArrowRight");
        if(k.upArrowKey.wasPressedThisFrame) Special("ArrowUp");
        if(k.downArrowKey.wasPressedThisFrame) Special("ArrowDown");
    }

    public static bool ScreenPoint(Transform surface,Ray ray,out Vector2 uv,out float depth)
    {
        uv=Vector2.zero;
        var plane=new Plane(-surface.forward,surface.position);
        if (!plane.Raycast(ray,out depth) || Vector3.Dot(surface.forward,ray.direction)<=0) return false;
        Vector3 p=surface.InverseTransformPoint(ray.GetPoint(depth));
        uv=new Vector2(p.x+.5f,.5f-p.y);
        return uv.x>=0 && uv.x<=1 && uv.y>=0 && uv.y<=1;
    }

    void PointAtScreen(Vector2 uv,bool click,bool windows)
    {
        uv=Vector2.Min(uv,new Vector2(.9999f,.9999f));
        float axis=vr ? rightHand.Stick.y : Mouse.current?.scroll.ReadValue().y ?? 0;
        int wheel=0;
        if(Mathf.Abs(axis)>.55f && Time.unscaledTime>=nextScroll) {
            wheel=axis>0 ? -3 : 3;
            nextScroll=Time.unscaledTime+.12f;
        }
        if(windows) {
            if(controlDesktop && desktop!=null && vr) DesktopPointer.Point(monitors[monitorIndex],uv,click,wheel);
            return;
        }
        if(click) {
            field=Field.Browser;
            Control("click","",uv.x,uv.y);
        } else if(wheel!=0) Control("wheel",wheel.ToString(),uv.x,uv.y);
        else if(Time.unscaledTime>=nextPointer && (uv-lastPointer).sqrMagnitude>.000001f) {
            nextPointer=Time.unscaledTime+.033f;
            lastPointer=uv;
            Control("move","",uv.x,uv.y);
        }
    }

    void PositionDock()
    {
        Transform surface=dockTarget.transform;
        var width=surface.lossyScale.x;
        var height=surface.lossyScale.y;
        float button=Mathf.Clamp(width*.19f,.17f,.46f);
        var bottom=surface.position-surface.up*(height*.5f)-surface.forward*.055f;
        bool low=surface.up.y>.6f && bottom.y-transform.position.y<.85f;
        float inset=low ? .17f : -.155f;
        dock.Place(bottom+surface.right*((width-button)*.5f)+surface.up*(button*inset),surface.rotation,button);
        float span=Mathf.Clamp(width,.82f,1.9f);
        var center=bottom-surface.up*(button*.32f+span*.5f*KeysHeight/Width+.012f);
        var rotation=surface.rotation;
        if(low) {
            rotation*=Quaternion.Euler(48,0,0);
            center=bottom-rotation*Vector3.up*(span*.5f*KeysHeight/Width+.025f);
            center.y=Mathf.Max(center.y,transform.position.y+.26f);
        }
        keyboard.Place(center,rotation,span);
        dock.Visible=true;
    }

    bool WorldScreen(Ray ray,float obstacle,bool click,ref float depth)
    {
        if (dockId!=null && (!dockTarget || !dockTarget.gameObject.activeInHierarchy ||
            !state.TryGetValue(dockId,out var owner) || owner.displayOff ||
            (dockWindows ? !controlDesktop || desktop==null : tvOff || activeTV==null))) CloseDock();
        if (dockTarget) {
            PositionDock();
            if (dock.Hit(ray,Vector2.zero,out var local,out var d) && d<obstacle+.03f) {
                depth=d;
                dock.Hover(local,click);
                return true;
            }
            dock.Hover(Outside,false);
        }
        Renderer best=null;
        Vector2 point=default;
        string id=null;
        float limit=obstacle+.025f;
        void Consider(string key,Renderer surface) {
            if(!surface || !state.TryGetValue(key,out var item) || item.displayOff) return;
            if (item.display=="desktop" ? desktop==null || !controlDesktop : activeTV==null || tvOff) return;
            if(!ScreenPoint(surface.transform,ray,out var uv,out float distance) || distance>limit) return;
            id=key;
            best=surface;
            point=uv;
            limit=distance;
        }
        foreach(var pair in panels) Consider(pair.Key,pair.Value);
        if(activeTV!=null && !panels.ContainsKey(activeTV) && screens.TryGetValue(activeTV,out var tv))
            Consider(activeTV,tv);
        if(!best) return false;
        if(dockTarget!=best) {
            CloseDock();
            dockTarget=best;
            dockId=id;
            dockWindows=state[id].display=="desktop";
            field=dockWindows ? Field.Windows : Field.Browser;
            PositionDock();
        }
        depth=limit;
        PointAtScreen(point,click,dockWindows);
        return true;
    }

    bool InterfaceTick(Ray ray,float obstacle,bool click)
    {
        Vector2 mouse=Mouse.current?.position.ReadValue() ?? Vector2.zero;
        if(menu) { Layout(); RefreshLabels(); }
        float depth=Mathf.Min(obstacle,4);
        bool consumed=menu;
        bool canAim=!vr || Pointer.Tracked;
        if (canAim && keyboard.Hit(ray,mouse,out var key,out float kd) && (menu || kd<=obstacle+.025f)) {
            depth=kd;
            keyboard.Hover(key,click);
            consumed=true;
        } else {
            keyboard.Hover(Outside,false);
            if(menu) {
                if(canAim && main.Hit(ray,mouse,out var p,out var distance)) {
                    depth=distance;
                    if(watching && viewport.Contains(p)) {
                        main.Hover(Outside,false);
                        PointAtScreen((p-viewport.position)/viewport.size,click,false);
                    } else main.Hover(p,click);
                } else main.Hover(Outside,false);
            } else if(vr && canAim && !held) consumed=WorldScreen(ray,obstacle,click,ref depth);
        }
        if(vr) {
            leftHand.ShowRay(useLeft && canAim && !held,depth);
            rightHand.ShowRay(!useLeft && canAim && !held,depth);
        }
        hud.Visible=!menu && (!vr || desktop!=null || recording);
        if(hud.Visible) {
            hudText.text=recording ? "Aufnahme läuft" : desktop!=null ?
                (controlDesktop ? "Windows-Steuerung aktiv" : "Monitor aktiv · F4 stoppt") : "•";
            if(vr) hud.Place(Pointer.Palm.position+Vector3.up*.12f,eye.transform.rotation,.58f);
            else hud.Overlay(1,desktop!=null ? Screen.height*.5f-35 : 0);
        }
        return consumed;
    }
}
