using UnityEngine;

// Two shared, mipmapped surface maps. Keep the saved room colours untouched.
static class RoomFinish
{
    static Texture2D plaster, tile;
    public static void Apply(Material mat,string id,float[] size)
    {
        bool floor=id.EndsWith("_floor");
        if (!plaster) plaster=Make(false);
        if (!tile) tile=Make(true);
        mat.SetTexture("_BaseMap",floor?tile:plaster);
        if (floor) mat.SetTextureScale("_BaseMap",new Vector2(size[0],size[2]));
        mat.SetFloat("_Smoothness",.06f);
        mat.SetFloat("_SpecularHighlights",0);
    }

    static Texture2D Make(bool floor)
    {
        int n=floor?512:1024;
        var tex=new Texture2D(n,n,TextureFormat.RGB24,true);
        tex.wrapMode=floor?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
        tex.anisoLevel=4;
        var pixels=new Color32[n*n];
        var random=new System.Random(37);
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            float edge=Mathf.Min(Mathf.Min(x,n-1-x),Mathf.Min(y,n-1-y));
            float grain=(float)(random.NextDouble()-.5)*12;
            float tone=(floor?204:230)+grain;
            if(floor) tone-=edge<1?51:edge<2?19:0;
            else tone-=30*Mathf.Exp(-edge/22f)+14*Mathf.Exp(-edge/105f);
            pixels[y*n+x]=new Color32((byte)(tone-3),(byte)tone,(byte)(tone+4),255);
        }
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return tex;
    }
}
