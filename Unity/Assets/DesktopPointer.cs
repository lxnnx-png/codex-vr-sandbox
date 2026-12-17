using System;
using System.Runtime.InteropServices;
using UnityEngine;

// Local Touch input only. Capture and OS input have separate session switches.
static class DesktopPointer
{
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint keyFlags;
        [FieldOffset(16)] public int wheel;
        [FieldOffset(20)] public uint mouseFlags;
    }
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] events,int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    static readonly int ownId=System.Diagnostics.Process.GetCurrentProcess().Id;

    public static Vector2Int Pixel(DesktopSource.Bounds b,Vector2 uv)
    {
        return new Vector2Int(Mathf.Clamp(b.left+Mathf.FloorToInt(uv.x*(b.right-b.left)),b.left,b.right-1),
                              Mathf.Clamp(b.top+Mathf.FloorToInt(uv.y*(b.bottom-b.top)),b.top,b.bottom-1));
    }

    public static void Point(DesktopSource.Bounds area,Vector2 uv,bool click,int wheel)
    {
        var p=Pixel(area,uv);
        if (!SetCursorPos(p.x,p.y)) return;
        if (click) SendInput(2,new[]{new Input{mouseFlags=2},new Input{mouseFlags=4}},40);
        if (wheel!=0) SendInput(1,new[]{new Input{mouseFlags=0x800,wheel=-120*wheel}},40);
    }

    public static void Type(string value,bool special)
    {
        GetWindowThreadProcessId(GetForegroundWindow(),out var foreground);
        if(foreground==ownId) return;
        ushort key=value switch {
            "Enter"=>13, "Tab"=>9, "Backspace"=>8, "ArrowLeft"=>37, "ArrowRight"=>39, "Delete"=>46, _=>0
        };
        if(special && key==0) return;
        var down=new Input{type=1,key=key};
        if(!special) { down.scan=value[0]; down.keyFlags=4; }
        var up=down;
        up.keyFlags|=2;
        SendInput(2,new[]{down,up},40);
    }
}
