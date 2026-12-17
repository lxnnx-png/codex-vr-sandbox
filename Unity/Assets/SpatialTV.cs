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
        if (!tvOff && activeTV==id && configuredUrl==item.url) return;
        tvOff=false;
        activeTV=id;
        configuredUrl=item.url;
        address=item.url??"https://www.youtube.com/";
        tvInfo="Chrome startet …";
        Control("open");
    }

    void RefreshScreens()
    {
        screens.Clear();
        PaintPanels();
        if (activeTV!=null && (!state.TryGetValue(activeTV,out var current) || current.kind!="browser")) {
            Control("stop"); activeTV=null;
            if(watching) Navigate(Page.Screens);
        }
        foreach(var item in state.Values) {
            if (item.kind!="browser") continue;
            if(!tvOff && (activeTV==null || activeTV==item.id)) BindTV(item.id);
            if(activeTV==null && tvOff)activeTV=item.id;
            var parent=objects[Root(item)];
            foreach(var r in parent.GetComponentsInChildren<Renderer>()) {
                if(r.name!=item.id) continue;
                screens[item.id]=r;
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
        SetMenu(true);
        watching=true;
        page=Page.Browser;
        field=Field.Browser;
        DrawMenu();
    }

    readonly System.Collections.Generic.Dictionary<string,Renderer> screens=new();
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
            if(model.Length>0) args+=" --model "+QuoteArg(model);
            args+=" -- "+QuoteArg("Spatial PC-Auftrag. Für die virtuelle Welt nutze spatial MCP. "+prompt);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                FileName=cli, Arguments=args,WorkingDirectory=root,UseShellExecute=true
            });
            status="Codex geöffnet. Antworten und Freigaben im Terminal.";
            input="";
        } catch(Exception e) {status=e.Message;}
    }
}

