using System.Runtime.InteropServices;

// Windows x64 INPUT union. Only called for a physical click, never from a network command.
static class MediaButtons
{
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] events,int size);
    public static bool Press(string action)
    {
        if(System.IntPtr.Size!=8)return false;
        ushort key=action switch {
            "media_play_pause"=>0xB3, "media_next"=>0xB0,"media_previous"=>0xB1,_=>0
        };
        if(key==0)return false;
        var events=new[]{new Input{type=1,key=key,flags=1},new Input{type=1,key=key,flags=3}};
        return SendInput(2,events,Marshal.SizeOf<Input>())==2;
    }
}
