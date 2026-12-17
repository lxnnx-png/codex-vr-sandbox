using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shared design coordinates in pixels, top left origin, for mouse and tracked rays.
sealed class GlassPanel
{
    class Target
    {
        public Rect rect;
        public Image image;
        public Color normal;
        public Action action;
    }
    readonly List<Target> targets = new();
    readonly RectTransform root;
    readonly bool world;
    readonly Vector2 size;
    Target hovered;
    static Font font;
    static Sprite pill, glass;
    public static readonly Color Ink = new Color(.055f,.055f,.055f);
    public static readonly Color Accent = new Color(1,1,1,.96f);
    public static readonly Color Subtle = new Color(.85f,.85f,.85f);
    public static readonly Color Tile = new Color(1,1,1,.12f);
    public static readonly Color Well = new Color(0,0,0,.45f);
    public bool Visible { get => root.gameObject.activeSelf; set => root.gameObject.SetActive(value); }
    public Transform Anchor => root;

    static Sprite Surface(bool backdrop)
    {
        int n = backdrop ? 256 : 64;
        int radius = backdrop ? 26 : 20;
        var texture = new Texture2D(n,n,TextureFormat.RGBA32,false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[n*n];
        for (int y=0;y<n;y++) for (int x=0;x<n;x++) {
            float u=(x+.5f)/n, v=(y+.5f)/n;
            var corner = new Vector2(Mathf.Max(0,Mathf.Abs(u-.5f)*n-n*.5f+radius),
                                     Mathf.Max(0,Mathf.Abs(v-.5f)*n-n*.5f+radius));
            float d=radius-corner.magnitude;
            Color c=Color.white;
            if (backdrop) {
                float reflection=.11f*Mathf.Pow(v*(1-u),3)+.075f*Mathf.Pow(u*(1-v),3);
                float tone=.036f+.075f*v+reflection+.15f*Mathf.Exp(-d*.4f);
                c=new Color(tone,tone,tone,.88f-.065f*v);
                c=Color.Lerp(c,new Color(1,1,1,.72f),Mathf.Clamp01(1.5f-d));
            }
            else c.a=.88f+.12f*v;
            c.a*=Mathf.Clamp01(d+.5f);
            pixels[y*n+x]=c;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        int edge=radius+2;
        return Sprite.Create(texture,new Rect(0,0,n,n),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,
            new Vector4(edge,edge,edge,edge));
    }

    public GlassPanel(string name,bool world,float width,float height)
    {
        this.world=world;
        size=new Vector2(width,height);
        if (!font) font=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial"},32);
        if (!pill) pill=Surface(false);
        if (!glass) glass=Surface(true);
        var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));
        var canvas=go.GetComponent<Canvas>();
        canvas.renderMode=world ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=20;
        root=go.GetComponent<RectTransform>();
        if (!world) {
            var frame=new GameObject("Layout",typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(root,false);
            root=frame;
        }
        root.sizeDelta=size;
        Visible=false;
    }

    public void Destroy()
    {
        if (!root) return;
        var owner=world ? root : root.parent;
        if (owner) UnityEngine.Object.Destroy(owner.gameObject);
    }
    public void Clear()
    {
        hovered=null;
        targets.Clear();
        foreach(Transform child in root) {
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }

    public void Place(Vector3 center,Quaternion rotation,float width)
    {
        root.SetPositionAndRotation(center,rotation);
        root.localScale=Vector3.one*(width/size.x);
    }

    public void Overlay(float scale,float y)
    {
        root.localScale=Vector3.one*scale;
        root.anchoredPosition=Vector2.up*y*scale;
    }

    RectTransform Element(string name,Rect rect)
    {
        var node=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        node.SetParent(root,false);
        node.anchorMin=node.anchorMax=node.pivot=Vector2.up;
        node.anchoredPosition=new Vector2(rect.x,-rect.y);
        node.sizeDelta=rect.size;
        return node;
    }

    public Image Box(Rect rect, Color color,bool backdrop=false)
    {
        var image=Element("Surface",rect).gameObject.AddComponent<Image>();
        image.sprite=backdrop ? glass : pill;
        image.type=Image.Type.Sliced;
        image.pixelsPerUnitMultiplier=backdrop ? 1 : 1.65f;
        image.color=color;
        return image;
    }

    public void Background()
    {
        Box(new Rect(0,0,size.x,size.y),Color.white,true);
    }

    public void Video(Rect rect,Texture texture)
    {
        var image=Element("Video",rect).gameObject.AddComponent<RawImage>();
        image.texture=texture;
    }

    public Text Label(Rect rect,string value,int px,Color color,bool center=false,bool bold=false)
    {
        var text=Element("Text",rect).gameObject.AddComponent<Text>();
        text.font=font;
        text.fontSize=px;
        text.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
        text.alignment=center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        text.supportRichText=false;
        text.color=color;
        text.text=value;
        return text;
    }

    public Text Button(Rect rect,string value,Action action,bool primary=false,int px=23)
    {
        var color=primary ? Accent : Tile;
        var image=Box(rect,color);
        targets.Add(new Target {rect=rect,image=image,normal=color,action=action});
        return Label(rect,value,px,primary ? Ink : Color.white,true,primary);
    }

    public bool Hit(Ray ray,Vector2 mouse,out Vector2 point,out float depth)
    {
        depth=0;
        point=Vector2.zero;
        if(!Visible) return false;
        Vector3 local;
        if (world) {
            var plane=new Plane(-root.forward,root.position);
            if(!plane.Raycast(ray,out depth)) return false;
            local=root.InverseTransformPoint(ray.GetPoint(depth));
        } else {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root,mouse,null,out var p);
            local=p;
        }
        point=new Vector2(local.x,-local.y)+size*.5f;
        return new Rect(Vector2.zero,size).Contains(point);
    }

    public void Hover(Vector2 point,bool click)
    {
        Target next=null;
        foreach(var target in targets) if(target.rect.Contains(point)) { next=target; break; }
        if (hovered!=next) {
            if(hovered!=null) hovered.image.color=hovered.normal;
            hovered=next;
            if (next!=null) next.image.color=Color.Lerp(next.normal,Color.white,.28f);
        }
        if(click) next?.action();
    }
}
