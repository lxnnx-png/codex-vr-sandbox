using UnityEngine;
using System;
using System.IO;
using System.Text.RegularExpressions;

public partial class SpatialClient
{
    [Serializable] class TVInput {
        public string tv, id, text;
        public float x,y;
    }
    Texture2D screen;
    string activeTV, configuredUrl, tvInfo="TV bereit", address="";
    bool watching, tvOff;
    float nextPointer;

    void Control(string op,string text="",float x=0,float y=0)
    {
        Send(JsonUtility.ToJson(new TVInput{tv=op,id=activeTV,text=text,x=x,y=y}));
    }

    void BindTV(string id)
    {
        if (string.IsNullOrEmpty(id) || !state.TryGetValue(id,out var item) || item.kind!="browser") return;
        if (activeTV==id && configuredUrl==item.url) return;
        tvOff=false;
        activeTV=id;
        configuredUrl=item.url;
        address=item.url??"https://www.youtube.com/";
        tvInfo="Chrome startet …";
        Control("open");
    }

    void RefreshScreens()
    {
        PaintPanels();
        if (activeTV!=null && (!state.TryGetValue(activeTV,out var current) || current.kind!="browser")) {
            Control("stop"); activeTV=null; watching=false;
        }
        foreach(var item in state.Values) {
            if (item.kind!="browser") continue;
            if(!tvOff && (activeTV==null || activeTV==item.id)) BindTV(item.id);
            if(activeTV==null && tvOff)activeTV=item.id;
            var parent=objects[Root(item)];
            foreach(var r in parent.GetComponentsInChildren<Renderer>()) {
                if(r.name!=item.id) continue;
                r.sharedMaterial.SetTexture("_BaseMap",!tvOff && item.id==activeTV && item.display!="desktop" && !item.displayOff?screen:Texture2D.blackTexture);
            }
        }
    }

    void FocusTV(string id)
    {
        if(tvOff){activeTV=null;tvOff=false;}
        BindTV(id);
        if(activeTV==null) {status="Kein Browser vorhanden. Erstelle mit Codex einen Fernseher mit Browser.";return;}
        RefreshScreens();
        watching=true;menu=true;
        Cursor.lockState=CursorLockMode.None;
        GUIFocusReset=true;
    }

    bool GUIFocusReset;
    void TVPanel()
    {
        GUI.Box(new Rect(0,0,Screen.width,Screen.height),GUIContent.none);
        float w=Mathf.Min(Screen.width-32,(Screen.height-106)*16f/9);
        float h=w*9/16, left=(Screen.width-w)/2, top=(Screen.height-h)/2;
        var viewport=new Rect(left,top,w,h);
        GUI.DrawTexture(viewport,screen,ScaleMode.StretchToFill,false);
        float y=top-38;
        if(GUI.Button(new Rect(left,y,60,30),"Zurück")) Control("back");
        if(GUI.Button(new Rect(left+64,y,52,30),"Neu")) Control("reload");
        GUI.SetNextControlName("url");
        address=GUI.TextField(new Rect(left+120,y,w-283,30),address,2048);
        var ev=Event.current;
        bool inURL=GUI.GetNameOfFocusedControl()=="url";
        if(GUI.Button(new Rect(left+w-159,y,50,30),"Los") ||
           (inURL && ev.type==EventType.KeyDown && ev.keyCode==KeyCode.Return)){
            Control("navigate",address);GUIFocusReset=true;
        }
        if(GUI.Button(new Rect(left+w-105,y,105,30),"Zur Welt  Esc")){watching=false;return;}
        y=top+h+6;
        if(GUI.Button(new Rect(left,y,104,28),"Play / Pause")) Control("toggle");
        if(GUI.Button(new Rect(left+108,y,64,28),"Ton")) Control("mute");
        if(GUI.Button(new Rect(left+176,y,68,28),"TV aus")) {Control("stop");tvOff=true;watching=false;RefreshScreens();return;}
        GUI.Box(new Rect(left+248,y,w-248,28),tvInfo);
        if(GUIFocusReset){GUI.FocusControl(null);GUIFocusReset=false;inURL=false;}
        Vector2 p=ev.mousePosition;
        if(viewport.Contains(p)){
            float x=(p.x-left)/w, v=(p.y-top)/h;
            if(ev.type==EventType.MouseDown && ev.button==0){ GUI.FocusControl(null); Control("click","",x,v);ev.Use();}
            else if(ev.type==EventType.ScrollWheel){Control("wheel",ev.delta.y.ToString(System.Globalization.CultureInfo.InvariantCulture),x,v);ev.Use();}
            else if(ev.type==EventType.Repaint && Time.unscaledTime>=nextPointer && (p-lastPointer).sqrMagnitude>1){
                nextPointer=Time.unscaledTime+.05f; lastPointer=p;Control("move","",x,v);
            }
        }
        if(!inURL && ev.type==EventType.KeyDown){
            var key=ev.keyCode switch {
                KeyCode.Return or KeyCode.KeypadEnter=>"Enter", KeyCode.Backspace=>"Backspace",
                KeyCode.LeftArrow=>"ArrowLeft", KeyCode.RightArrow=>"ArrowRight",
                KeyCode.UpArrow=>"ArrowUp", KeyCode.DownArrow=>"ArrowDown",
                KeyCode.Tab=>"Tab", KeyCode.Delete=>"Delete", _=>null };
            if(key!=null) Control("key",key);
            else if(ev.control && ev.keyCode==KeyCode.V) Control("text",GUIUtility.systemCopyBuffer);
            else if(ev.control && ev.keyCode==KeyCode.A) Control("key","Control+a");
            else if(ev.character>=' ') Control("text",ev.character.ToString());
            ev.Use();
        }
    }
    Vector2 lastPointer;

    // Launch only from a local button. No socket message can start a PC session.
    static string QuoteArg(string value)
    {
        return "\""+Regex.Replace(Regex.Replace(value,@"(\\*)""","$1$1\\\""),@"(\\+)$","$1$1")+"\"";
    }
    void OpenPC(string prompt)
    {
        try {
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,"..",".."));
            string adapter=Path.Combine(root,"mcp.mjs").Replace('\\','/');
            string cli=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","OpenAI","Codex","bin","codex.exe");
            if(!File.Exists(cli) || !File.Exists(adapter)) throw new FileNotFoundException("Codex.exe oder mcp.mjs fehlt");
            string cfg="mcp_servers.spatial={command='node',args=['"+adapter+"'],enabled=true}";
            string args="--sandbox workspace-write --ask-for-approval on-request -c "+QuoteArg(cfg);
            args+=" -- "+QuoteArg("Spatial PC-Auftrag. Für die virtuelle Welt nutze spatial MCP. "+prompt);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                FileName=cli, Arguments=args,WorkingDirectory=root,UseShellExecute=true
            });
            status="Codex geöffnet. Antworten und Freigaben im Terminal.";
            input="";
        } catch(Exception e) {status=e.Message;}
    }
}

