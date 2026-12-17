using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// A single local texture shared by all surfaces. Pixels never enter the world protocol.
public sealed class DesktopSource : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] public struct Bounds { public int left,top,right,bottom; }
    [StructLayout(LayoutKind.Sequential)] struct BitmapHeader {
        public uint size;
        public int width,height;
        public ushort planes,bits;
        public uint compression,imageSize;
        public int xppm,yppm;
        public uint colors,important;
    }
    delegate bool MonitorCallback(IntPtr m,IntPtr dc,ref Bounds rect,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorCallback fn,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapHeader info,uint usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dest,int x,int y,int w,int h,IntPtr source,int sx,int sy,int sw,int sh,uint op);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();

    public static List<Bounds> Displays(){
        var list=new List<Bounds>();
        EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,
            (IntPtr m,IntPtr dc,ref Bounds b,IntPtr data)=>{list.Add(b);return true;},IntPtr.Zero);
        list.Sort((a,b)=>(a.left==0&&a.top==0?0:1).CompareTo(b.left==0&&b.top==0?0:1));
        return list;
    }
    readonly Bounds area;
    IntPtr dest,dib,previous,pixels;
    public Texture2D texture {get;private set;}
    public DesktopSource(Bounds b){
        area=b;
        int sw=b.right-b.left,sh=b.bottom-b.top;
        float scale=Mathf.Min(1f,1280f/sw,900f/sh);
        int w=Mathf.Max(1,Mathf.RoundToInt(sw*scale)),h=Mathf.Max(1,Mathf.RoundToInt(sh*scale));
        try {
            dest=CreateCompatibleDC(IntPtr.Zero);
            // Positive DIB height stores the bottom row first, matching Unity's UV convention.
            var header=new BitmapHeader{size=40,width=w,height=h,planes=1,bits=32};
            dib=CreateDIBSection(dest,ref header,0,out pixels,IntPtr.Zero,0);
            if(dest==IntPtr.Zero || dib==IntPtr.Zero || pixels==IntPtr.Zero) throw new Exception("Bildpuffer fehlt");
            previous=SelectObject(dest,dib);
            SetStretchBltMode(dest,3);
            texture=new Texture2D(w,h,TextureFormat.BGRA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;
        }catch{Dispose();throw;}
    }
    public void Read(){
        IntPtr dc=GetDC(IntPtr.Zero);
        if(dc==IntPtr.Zero) throw new Exception("Kein Monitorzugriff");
        try{ReadFrom(dc);}finally{ReleaseDC(IntPtr.Zero,dc);}
    }
    void ReadFrom(IntPtr dc){
            int w=texture.width,h=texture.height;
            if(!StretchBlt(dest,0,0,w,h,dc,area.left,area.top,area.right-area.left,area.bottom-area.top,0x00CC0020))
                throw new Exception("Monitor nicht verfügbar");
            GdiFlush();
            texture.LoadRawTextureData(pixels,w*h*4);
            texture.Apply(false);
    }
#if UNITY_EDITOR
    // Exercise the same native path with a private test bitmap and no monitor pixels.
    public static void CheckBitmap(){
        var area=new Bounds{right=320,bottom=180};
        using(var src=new DesktopSource(area))
        using(var dst=new DesktopSource(area)){
            Marshal.WriteInt32(src.pixels,0,0x00ff0000);
            Marshal.WriteInt32(src.pixels,319*4+179*320*4,0x000000ff);
            dst.ReadFrom(src.dest);
            if(dst.texture.GetPixel(0,0).r<.95f || dst.texture.GetPixel(319,179).b<.95f)
                throw new Exception("DIB-Farben oder Zeilenrichtung falsch");
            Debug.Log("Spatial DIB test OK");
        }
    }
#endif
    public void Dispose(){
        if(dest!=IntPtr.Zero && previous!=IntPtr.Zero) SelectObject(dest,previous);
        if(dib!=IntPtr.Zero) DeleteObject(dib);
        if(dest!=IntPtr.Zero) DeleteDC(dest);
        dest=dib=previous=pixels=IntPtr.Zero;
        if(texture){if(Application.isPlaying)UnityEngine.Object.Destroy(texture);else UnityEngine.Object.DestroyImmediate(texture);}
        texture=null;
    }
}
