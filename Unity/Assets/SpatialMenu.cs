using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static GlassPanel;

public partial class SpatialClient
{
    enum Page { Codex, Screens, Saves, Settings, Browser }
    enum Field { Prompt, Address, Browser, Windows, SaveName }
    Page page;
    Field field;
    GlassPanel main, keyboard, dock, hud;
    Text promptText, sendText, routeText, statusText, voiceText, tvStatus, urlText, heightText, hudText;
    bool keysOpen, shift, symbols, controlDesktop;
    const float Width=920, Height=550, KeysHeight=314, BrowserHeight=650;
    readonly Rect viewport=new Rect(28,78,864,486);
    Vector3 menuCenter;
    Quaternion menuRotation;
    float menuWidth;
    Keyboard physical;
    string lastPrompt, lastStatus;
    int statusOffset;
    bool pcRoute, confirmExit;
    string ModelName => model.Length==0 ? "Codex-Standard" : model;

    void InitInterface()
    {
        CloseInterface();
        browserCanvas=false;
        main=new GlassPanel("Spatial",vr,Width,Height);
        keyboard=new GlassPanel("Tastatur",vr,Width,KeysHeight);
        dock=new GlassPanel("TV · Tasten",true,200,58);
        dock.Background();
        dock.Button(new Rect(5,5,190,48),"Tastatur",ToggleKeys,true,26);
        hud=new GlassPanel("Status",vr,Width,56);
        hudText=hud.Label(new Rect(0,0,Width,56),"",22,Color.white,true,true);
        if (!vr) SetMenu(true);
    }

    void CloseInterface()
    {
        if(physical!=null) physical.onTextInput-=TypeCharacter;
        physical=null;
        main?.Destroy();
        dock?.Destroy();
        keyboard?.Destroy();
        hud?.Destroy();
        StopRecording();
    }

    void SetMenu(bool open)
    {
        pendingRoomAction=null;
        CloseDock();
        selectAll=false;
        confirmExit=false;
        menu=open;
        watching=false;
        if(!open) {
            main.Visible=false;
            return;
        }
        page=Page.Codex;
        field=Field.Prompt;
        if(vr) {
            var forward=LookHeading(eye.transform.forward,heading);
            menuRotation=Quaternion.LookRotation(forward);
            float range=1.42f;
            if(Physics.Raycast(eye.transform.position,forward,out var hit,range,WorldMask))
                range=Mathf.Clamp(hit.distance-.12f,.64f,range);
            menuCenter=eye.transform.position+forward*range-Vector3.up*(range*.09f);
            menuWidth=range*1.03f;
        }
        DrawMenu();
    }

    void Navigate(Page next)
    {
        pendingRoomAction=null;
        confirmExit=false;
        selectAll=false;
        keysOpen=false;
        keyboard.Visible=false;
        page=next;
        watching=page==Page.Browser;
        field=watching ? Field.Browser : next==Page.Saves ? Field.SaveName : Field.Prompt;
        DrawMenu();
    }

    void Layout()
    {
        float height=watching ? BrowserHeight : Height;
        if(vr) {
            float scale=menuWidth/Width;
            var center=menuCenter+Vector3.up*(keysOpen ? .14f*menuWidth : 0);
            main.Place(center,menuRotation,menuWidth);
            keyboard.Place(center-Vector3.up*((height+KeysHeight)*.5f+10)*scale,menuRotation,menuWidth);
        } else {
            float extra=keysOpen ? KeysHeight+12 : 0;
            float scale=Mathf.Min(1,Mathf.Min((Screen.width-32)/Width,(Screen.height-36)/(height+extra)));
            main.Overlay(scale,extra*.5f);
            keyboard.Overlay(scale,-(height+12)*.5f);
        }
    }

    bool browserCanvas;
    void DrawMenu()
    {
        if (!menu) return;
        if (browserCanvas!=watching) {
            main.Destroy();
            main=new GlassPanel("Spatial",vr,Width,watching ? BrowserHeight : Height);
            browserCanvas=watching;
        }
        main.Clear();
        main.Visible=true;
        main.Background();
        Layout();
        if (watching) { DrawBrowser(); return; }
        main.Box(new Rect(35,34,32,32),Accent);
        main.Box(new Rect(44,43,14,14),Ink);
        main.Label(new Rect(82,17,210,63),"Spatial",36,Color.white,false,true);
        main.Button(new Rect(720,24,170,54),vr ? "Zur Welt   B" : "Zur Welt   Esc",()=>SetMenu(false),false,21);
        main.Label(new Rect(300,24,402,52),vr ? "Quest   /   X + A zum Sprechen" : "Desktop   /   F2 für Würfel",20,Subtle,true);
        Tab(Page.Codex,"Codex",30);
        Tab(Page.Screens,"Bildschirme",248);
        Tab(Page.Saves,"Spielstände",466);
        Tab(Page.Settings,"Einstellungen",684);
        switch (page) {
            case Page.Codex: DrawCodex(); break;
            case Page.Screens: DrawDisplays(); break;
            case Page.Saves: DrawSaves(); break;
            case Page.Settings: DrawSettings(); break;
        }
        RefreshLabels();
    }

    void Tab(Page target,string title,float x)
    {
        main.Button(new Rect(x,97,206,56),title,()=>Navigate(target),page==target,22);
    }

    [Serializable] class RoomAction
    {
        public string name, slot;
        public bool overwrite;
        public int generation;
        public Move[] steps;
    }

    string[] saves=Array.Empty<string>(), worlds=Array.Empty<string>();
    string activeWorld="", saveName="";
    int roomGeneration, saveIndex;
    Text saveNameText;
    RoomAction pendingRoomAction;

    void UpdateSaves(Message message)
    {
        roomGeneration=message.roomGeneration;
        bool refresh=activeWorld!=message.slot || !string.IsNullOrEmpty(message.roomInfo);
        activeWorld=message.slot;
        saves=message.saves ?? Array.Empty<string>();
        worlds=message.slots ?? Array.Empty<string>();
        if(!string.IsNullOrEmpty(message.roomInfo)) {
            status=message.roomInfo;
            int index=Array.FindIndex(saves,s=>string.Equals(s,saveName.Trim(),StringComparison.OrdinalIgnoreCase));
            if(index>=0) saveIndex=index;
            saveName="";
        }
        if(refresh && menu && page==Page.Saves) Navigate(Page.Saves);
    }

    void SaveRoom()
    {
        string name=saveName.Trim();
        if(name.Length==0) {
            status="Gib dem Spielstand zuerst einen Namen.";
            return;
        }
        string existing=Array.Find(saves,s=>string.Equals(s,name,StringComparison.OrdinalIgnoreCase));
        var action=new RoomAction{name="save_checkpoint",slot=existing ?? name,overwrite=existing!=null};
        if(existing==null) SendRoom(action);
        else ConfirmRoom(action);
    }

    void ConfirmRoom(RoomAction action)
    {
        pendingRoomAction=action;
        keysOpen=false;
        keyboard.Visible=false;
        DrawMenu();
    }

    void SendRoom(RoomAction action)
    {
        action.generation=roomGeneration;
        var poses=new System.Collections.Generic.List<Move>();
        foreach(var item in state.Values) {
            if(Root(item)!=item.id || item.mass<=0 || item.behavior!="none") continue;
            var rb=objects[item.id].GetComponent<Rigidbody>();
            if(rb) poses.Add(new Move{id=item.id,pos=XYZ(rb.position),rot=Degrees(rb.rotation)});
        }
        action.steps=poses.ToArray();
        status="Bitte warten …";
        Send(JsonUtility.ToJson(action));
        Navigate(Page.Saves);
    }

    void DrawSaves()
    {
        main.Label(new Rect(34,166,852,44),"Automatisch gespeichert in   ·   "+activeWorld,21,Subtle);
        main.Button(new Rect(30,218,602,58),"",()=>{if(pendingRoomAction==null) ToggleKeys();});
        saveNameText=main.Label(new Rect(46,218,570,58),"",21,Color.white);
        main.Button(new Rect(644,218,246,58),"Speichern",SaveRoom,true);
        int count=saves.Length+worlds.Length;
        if(count>0) {
            saveIndex=Mathf.Clamp(saveIndex,0,count-1);
            bool checkpoint=saveIndex<saves.Length;
            string key=checkpoint ? saves[saveIndex] : worlds[saveIndex-saves.Length];
            void Cycle(int step) {
                saveIndex=(saveIndex+step+count)%count;
                Navigate(Page.Saves);
            }
            main.Button(new Rect(30,299,65,58),"‹",()=>Cycle(-1),false,33);
            main.Label(new Rect(102,289,450,31),(checkpoint?"Spielstand":"Welt")+"   ·   "+(saveIndex+1)+" / "+count,17,Subtle,true);
            main.Label(new Rect(102,316,450,54),key,21,Color.white,true,true);
            main.Button(new Rect(567,299,65,58),"›",()=>Cycle(1),false,33);
            main.Button(new Rect(644,299,246,58),"Laden",()=>ConfirmRoom(new RoomAction{
                name=checkpoint ? "restore_checkpoint" : "load_world",slot=key
            }));
        }
        if(pendingRoomAction!=null) {
            var action=pendingRoomAction;
            string question=action.name switch {
                "reset_world"=>"Alle Gegenstände entfernen und den Standardraum herstellen?",
                "save_checkpoint"=>"Spielstand „"+action.slot+"“ überschreiben?",
                "restore_checkpoint"=>"„"+action.slot+"“ in die aktuelle Welt laden? Der bisherige Inhalt wird ersetzt.",
                _=>"Zur Welt „"+action.slot+"“ wechseln?"
            };
            main.Label(new Rect(34,379,850,75),question,21,Color.white);
            main.Button(new Rect(30,465,415,56),"Abbrechen",()=>Navigate(Page.Saves));
            main.Button(new Rect(457,465,433,56),"Bestätigen",()=>SendRoom(action),true);
        } else {
            main.Button(new Rect(30,388,860,55),"Raum zurücksetzen",()=>ConfirmRoom(new RoomAction{name="reset_world"}));
            statusText=main.Label(new Rect(36,454,848,76),"",20,Subtle);
        }
    }

    void DrawCodex()
    {
        routeText=main.Label(new Rect(34,171,550,37),"",21,Subtle);
        main.Button(new Rect(594,164,296,49),ModelName,()=>Navigate(Page.Settings),false,21);
        var fieldRect=new Rect(30,224,860,85);
        main.Box(fieldRect,Well);
        main.Button(fieldRect,"",()=>{field=Field.Prompt;ToggleKeys();});
        promptText=main.Label(new Rect(50,227,818,78),"",25,Color.white);
        voiceText=main.Button(new Rect(30,324,235,60),"Diktieren",()=>{if(recording)EndVoice();else BeginVoice();});
        main.Button(new Rect(277,324,229,60),"Tastatur",ToggleKeys);
        sendText=main.Button(new Rect(518,324,372,60),"Codex",Submit,true,25);
        main.Button(new Rect(30,399,280,54),"+  Würfel",SpawnCube);
        main.Button(new Rect(320,399,280,54),"Rückgängig",()=>Send("{\"name\":\"undo\"}"));
        main.Button(new Rect(610,399,280,54),"Wiederholen",()=>Send("{\"name\":\"redo\"}"));
        main.Button(new Rect(30,465,860,68),"",NextStatusPage);
        statusText=main.Label(new Rect(45,461,831,75),"",20,Subtle);
    }

    void DrawSettings()
    {
        main.Label(new Rect(32,173,300,49),"Codex-Modell",23,Color.white,false,true);
        main.Button(new Rect(332,171,66,54),"‹",()=>CycleModel(-1),false,33);
        main.Label(new Rect(401,171,417,54),ModelName,24,Accent,true,true);
        main.Button(new Rect(824,171,66,54),"›",()=>CycleModel(1),false,33);
        main.Label(new Rect(32,244,300,53),"Drehung",22,Subtle);
        main.Button(new Rect(332,244,273,53),"30° Schritte",()=>TurnMode(false),!smooth);
        main.Button(new Rect(617,244,273,53),"Fließend",()=>TurnMode(true),smooth);
        main.Label(new Rect(32,312,300,53),"Tempo in VR",22,Subtle);
        foreach (float speed in new[]{1.2f,1.8f,2.6f}) {
            float x=speed<1.5f ? 332 : speed<2 ? 522 : 712;
            main.Button(new Rect(x,312,178,53),speed.ToString("F1")+" m/s",()=>{
                walkSpeed=speed;
                PlayerPrefs.SetFloat("walkSpeed",speed);
                DrawMenu();
            },Mathf.Approximately(speed,walkSpeed));
        }
        if (vr) {
            heightText=main.Label(new Rect(32,381,300,54),"",21,Subtle);
            main.Button(new Rect(332,381,270,54),"Augen auf 1,65 m",()=>{
                SetHeight(heightAdjustment+1.65f-transform.InverseTransformPoint(eye.transform.position).y);
            },false,21);
            main.Button(new Rect(614,381,276,54),"Boden zurücksetzen",()=>SetHeight(0),false,21);
        } else {
            main.Label(new Rect(32,381,300,54),"Beim Greifen",22,Subtle);
            main.Label(new Rect(332,381,558,54),"R halten · Maus dreht · Mausrad rollt",23,Color.white);
        }
        main.Label(new Rect(32,449,672,78),vr ?
            "Links laufen · Rechts drehen · A springen · B oder Y Menü\nGriff halten zum Greifen · Trigger zum Klicken · X + A diktieren" :
            "WASD laufen · Leertaste springen · Mit der Maus greifen\nF3 Browser · F4 Monitor · Esc Menü",21,Subtle);
        main.Button(new Rect(704,458,186,56),confirmExit ? "Ja, beenden" : "Beenden",()=>{
            if (confirmExit) Application.Quit();
            else { confirmExit=true; DrawMenu(); }
        },confirmExit,21);
    }

    void TurnMode(bool continuous)
    {
        smooth=continuous;
        PlayerPrefs.SetInt("smoothTurn",continuous ? 1 : 0);
        DrawMenu();
    }

    void CycleModel(int delta)
    {
        int count=models.Length+1;
        int index=(Array.IndexOf(models,model)+1+delta+count)%count;
        SelectModel(index==0 ? "" : models[index-1]);
        DrawMenu();
    }

    void DrawDisplays()
    {
        monitors ??= DesktopSource.Displays();
        main.Button(new Rect(30,178,272,56),"Browser öffnen",()=>FocusTV(activeTV),true);
        main.Button(new Rect(314,178,266,56),"Monitor "+(monitorIndex+1),()=>{
            StopSource();
            if(monitors.Count>0) monitorIndex=(monitorIndex+1)%monitors.Count;
            DrawMenu();
        });
        main.Button(new Rect(592,178,298,56),desktop==null ? "Monitor freigeben" : "Spiegelung aus",()=>{ToggleSource(); DrawMenu();});
        main.Label(new Rect(33,249,850,42),"Monitor zuweisen oder entfernen",22,Subtle);
        main.Button(new Rect(30,300,278,54),"Fernseher",()=>LinkDisplay(activeTV));
        main.Button(new Rect(320,300,278,54),"Decke",()=>LinkDisplay("studio_ceiling"));
        main.Button(new Rect(610,300,280,54),"Auswahl",()=>LinkDisplay(selected));
        if (vr) main.Button(new Rect(30,374,860,56),controlDesktop ? "Windows-Maus und Tastatur ausschalten" : "Windows-Maus und Tastatur für VR freigeben",()=>{
            if(desktop==null) status="Zuerst den Monitor freigeben.";
            else controlDesktop=!controlDesktop;
            DrawMenu();
        },controlDesktop,21);
        statusText=main.Label(new Rect(32,445,856,82),"",21,Subtle);
    }

    void DrawBrowser()
    {
        main.Button(new Rect(27,14,65,52),"‹",()=>Control("back"),false,32);
        main.Button(new Rect(100,14,92,52),"Neu",()=>Control("reload"));
        main.Button(new Rect(200,14,471,52),"",()=>{
            field=Field.Address;
            if (vr && !keysOpen) ToggleKeys();
        });
        urlText=main.Label(new Rect(211,14,445,52),"",19,Color.white);
        main.Button(new Rect(681,14,82,52),"Los",GoToUrl,true);
        main.Button(new Rect(773,14,119,52),"Menü",()=>Navigate(Page.Screens));
        main.Video(viewport,screen);
        main.Button(new Rect(27,578,165,55),"Play / Pause",()=>Control("toggle"),false,20);
        main.Button(new Rect(202,578,93,55),"Ton",()=>Control("mute"));
        main.Button(new Rect(305,578,95,55),"Aus",()=>{
            Control("stop"); tvOff=true;
            Navigate(Page.Screens);
            RefreshScreens();
        });
        tvStatus=main.Label(new Rect(413,578,284,55),"",18,Subtle);
        main.Button(new Rect(703,578,189,55),"Tastatur",ToggleKeys,true);
    }

    void GoToUrl()
    {
        field=Field.Browser;
        Control("navigate",address);
    }

    static string Tail(string value,int length) => value.Length<=length ? value : "…"+value.Substring(value.Length-length+1);

    void NextStatusPage()
    {
        statusOffset+=112;
        if(statusOffset>=lastStatus.Length) statusOffset=0;
        ShowStatus();
    }

    void ShowStatus()
    {
        if(lastStatus.Length<=112) { statusText.text=lastStatus; return; }
        int length=Math.Min(112,lastStatus.Length-statusOffset);
        statusText.text=lastStatus.Substring(statusOffset,length)+"   ·   "+(statusOffset/112+1)+"/"+((lastStatus.Length+111)/112)+"   ›";
    }

    void RefreshLabels()
    {
        if (watching) {
            urlText.text=Tail(address,36)+(field==Field.Address ? " |" : "");
            tvStatus.text=Tail(tvInfo,47);
            return;
        }
        if (page==Page.Codex) {
            if(lastPrompt!=input) {
                lastPrompt=input;
                pcRoute=CodexRoute.NeedsComputer(input);
            }
            routeText.text=pcRoute ? "PC-Auftrag  ·  Freigabe im Terminal" : "Spielwelt  ·  Objekte und Aktionen";
            promptText.text=input.Length>0 ? Tail(input,99)+" |" : "Was möchtest du bauen?";
            promptText.color=input.Length>0 ? Color.white : Subtle;
            sendText.text=busy ? "Abbrechen" : "Codex   ›";
            voiceText.text=recording ? "Aufnahme beenden" : "Diktieren";
        }
        if (page==Page.Settings && vr)
            heightText.text="Augenhöhe   "+transform.InverseTransformPoint(eye.transform.position).y.ToString("F2")+" m";
        if (page==Page.Codex) {
            if(lastStatus!=status || statusText.text.Length==0) {
                lastStatus=status;
                statusOffset=0;
                ShowStatus();
            }
        } else if (page==Page.Screens) statusText.text=Tail(status,146);
        else if(page==Page.Saves) {
            saveNameText.text=saveName.Length==0 ? "Name für neuen Spielstand" : saveName+" |";
            if(pendingRoomAction==null) statusText.text=Tail(status,116);
        }
    }
}
