using System.Windows.Interop;
using System.Windows.Media.Imaging;
namespace GuideRunner;

internal enum GameView { Unknown, Exploration, SystemPage, Dialogue, Safe, Stealth, GuidedMenu, Combat, Camera, WorldMap, Defense, ChallengeCombat }

// Debounce independently of combat. A transition, a black frame or lost focus
// cannot confirm either a menu entry or a return to the world.
internal sealed class PageTracker {
    int menus,world,visible;
    bool bypass;
    public bool Hidden {get;private set;}
    public bool Exploring=>world==3;
    public bool Pending=>!bypass&&!Hidden&&menus>0;
    public void BreakSequence(){menus=world=visible=0;}
    public void Clear(bool manual=false){
        Hidden=false;bypass=manual;BreakSequence();
    }
    public bool Update(GameView view,bool silver=false){
        // Allow the safe wheels to fade in after the shared Silver close button.
        int confirm=silver&&view==GameView.SystemPage?4:2;
        menus=view is GameView.SystemPage or GameView.Dialogue?Math.Min(confirm,menus+1):0;
        world=view==GameView.Exploration?Math.Min(3,world+1):0;
        visible=view is GameView.Exploration or GameView.Safe or GameView.Stealth or GameView.GuidedMenu or GameView.WorldMap or GameView.Combat?Math.Min(3,visible+1):0;
        if(Exploring)bypass=false;
        if(!Hidden&&!bypass&&menus==confirm){Hidden=true;return true;}
        if(Hidden&&(view==GameView.WorldMap||visible==3)){Hidden=false;return true;}
        return false;
    }
}

// Probe game UI geometry only. Coordinates are offsets from the viewport's
// corners or center, in 1080p UI units. No account or character templates.
internal sealed partial class SystemPages {
    internal readonly record struct Patch(int X,int Y,int W,int H,int Row,int AnchorX,int AnchorY,int Column=0,int Scale=2);
    // Anchor 0 = near edge, 1 = center, 2 = far edge. Pack scaled patches into one bitmap.
    internal static readonly Patch[] Patches=[
        new(0,0,464,84,0,0,0),         // Back and elemental sight
        new(-112,16,96,176,42,2,0),  // Close and event close
        new(680,-336,64,64,138,1,1), // Handbook tab
        new(16,-64,144,54,170,0,2),   // Chat shortcut
        new(24,-120,48,240,224,0,1), // Map zoom
        new(-110,-94,64,64,224,2,2,32), // Region selector star
        new(-640,12,104,56,224,2,0,64) // Region list header
    ];
    const int Width=232,Height=344;
    readonly byte[] pixels=new byte[Width*Height*4];
    internal static Int32Rect Source(Rect game,Patch patch){
        double scale=Math.Min(game.Width/1920,game.Height/1080);
        return new((int)Math.Round(game.X+game.Width*patch.AnchorX/2+patch.X*scale),
            (int)Math.Round(game.Y+game.Height*patch.AnchorY/2+patch.Y*scale),
            (int)Math.Round(patch.W*scale),(int)Math.Round(patch.H*scale));
    }
    public GameView Read(Rect game,int profile){
        if(!Desktop.ReadPatches(game,pixels,Width,Height,profile:profile))return GameView.Unknown;
        return Classify(profile);
    }
    GameView Classify(int profile)=>profile switch {
        Profile.Promilia=>DetectPromilia(),
        Profile.Endfield=>DetectEndfield(),
        Profile.Zen=>DetectZen(),
        Profile.Rail=>DetectRail(),
        Profile.Silver=>DetectSilver(),
        0=>Detect(),
        _=>GameView.Unknown
    };
    int Light(int x,int y){
        int k=(y*Width+x)*4;
        int b=pixels[k],g=pixels[k+1],r=pixels[k+2];
        return (r+2*g+b)/4;
    }
    // A cross has four equally contrasted diagonal arms and a contrasting
    // field along both axes. The handbook uses the inverse color scheme.
    bool Cross(int cx,int cy,bool inverse=false){
        for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
            int x=cx+dx,y=cy+dy;
            int sign=inverse?1:-1;
            if((Light(x,y)-Light(x,y+8))*sign<65)continue;
            int hits=0;
            for(int n=3;n<=6;n++){
                int a=n+3;
                if((Light(x+n,y+n)-Light(x+a,y))*sign>70)hits++;
                if((Light(x+n,y-n)-Light(x,y-a))*sign>70)hits++;
                if((Light(x-n,y+n)-Light(x,y+a))*sign>70)hits++;
                if((Light(x-n,y-n)-Light(x-a,y))*sign>70)hits++;
            }
            if(hits>=13)return true;
        }
        return false;
    }
    bool Back(){
        for(int y=23;y<=25;y++)for(int x=23;x<=25;x++){
            int rim=0;
            for(int n=-4;n<=4;n+=2){
                if(Light(x+n,y-9)>188)rim++;
                if(Light(x+n,y+9)>188)rim++;
                if(Light(x-9,y+n)>188)rim++;
                if(Light(x+9,y+n)>188)rim++;
            }
            if(rim<17)continue;
            int dark=0;
            for(int i=-4;i<=3;i++)if(Light(x+i,y-1)<140)dark++;
            if(dark>=7&&Light(x-3,y-3)<155&&Light(x-3,y+1)<155&&
                Light(x+5,y+2)<155&&Light(x,y+5)>185&&Light(x+4,y-5)>185)return true;
        }
        return false;
    }
    bool Eye(){
        // Outer white lozenge around a hollow circle beside the minimap.
        for(int x=137;x<=140;x++)for(int y=21;y<=23;y++){
            int edge=0,inside=0;
            for(int i=-2;i<=2;i++){
                if(Light(x+i,y-8)>220)edge++;
                if(Light(x+i,y+8)>220)edge++;
                if(Light(x-9+Math.Abs(i),y+i)>220)edge++;
                if(Light(x+9-Math.Abs(i),y+i)>220)edge++;
                if(Light(x-5,y+i)<210)inside++;
                if(Light(x+5,y+i)<210)inside++;
            }
            if(edge>=14&&inside>=6)return true;
        }
        return false;
    }
    bool ChatKey(){
        int white=0,ink=0;
        for(int x=38;x<65;x++){
            if(Light(x,176)>154&&Light(x,187)>154&&(Light(x,176)>213||Light(x,172)<Light(x,176)-25))white++;
            if(Light(x,182)<Light(x,176)-44)ink++;
        }
        return white>=21&&ink>=6;
    }
    // The enlarged guide map can obscure the sound control. In that case
    // use the round playback control to the left of the first two icons.
    bool Control(int x,int y){
        int rim=0,ink=0;
        for(int n=-3;n<=3;n++){
            if(Light(x+n,y-7)>190)rim++;
            if(Light(x+n,y+7)>190)rim++;
            if(Light(x-7,y+n)>190)rim++;
            if(Light(x+7,y+n)>190)rim++;
            for(int i=-4;i<=4;i++)if(Light(x+i,y+n)<155)ink++;
        }
        return rim>=24&&ink>=11;
    }
    bool Dialogue(){
        for(int y=23;y<=25;y++)for(int x=80;x<=146;x++)
            if(Control(x,y)&&(Control(x+37,y)||Control(x+38,y))&&
                (Control(x+75,y)||Control(35,y)||Control(36,y)))return true;
        return false;
    }
    internal GameView Detect(){
        if(GenshinZoom())return GameView.WorldMap;
        if(Dialogue())return GameView.Dialogue;
        if(Back()||Cross(18,58)||Cross(18,112)||Cross(16,154,true))return GameView.SystemPage;
        if(Eye()||ChatKey())return GameView.Exploration;
        return GameView.Unknown;
    }
#if DEBUG
    public GameView FromImage(BitmapSource image,double factor=1,bool coverSound=false,bool silver=false,int profile=0){
        if(silver)profile=Profile.Silver;
        var scaled=factor==1?image:new TransformedBitmap(image,new ScaleTransform(factor,factor));
        int width=scaled.PixelWidth,height=scaled.PixelHeight;
        var data=new byte[width*height*4];
        new FormatConvertedBitmap(scaled,PixelFormats.Bgr32,null,0).CopyPixels(data,width*4,0);
        if(!Desktop.TestReadPatches(width,height,data,pixels,Width,Height,profile))throw new Exception("GDI read failed");
        if(coverSound)for(int row=0;row<42;row++)Array.Clear(pixels,4*(row*Width+161),4*(Width-161));
        return Classify(profile);
    }
#endif
}
static partial class Desktop {
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(nint dc,int mode);
#if DEBUG
    [DllImport("gdi32.dll")] static extern nint CreateBitmap(int w,int h,uint planes,uint bits,byte[] pixels);
    internal static bool TestReadPatches(int w,int h,byte[] pixels,byte[] buffer,int width,int height,int profile=0){
        var source=CreateCompatibleDC(0);
        var frame=CreateBitmap(w,h,1,32,pixels);
        var old=SelectObject(source,frame);
        try{return ReadPatches(new Rect(0,0,w,h),buffer,width,height,source,profile);}
        finally{SelectObject(source,old);DeleteObject(frame);DeleteDC(source);}
    }
#endif
    internal static bool ReadPatches(Rect game,byte[] buffer,int width,int height,nint source=0,int profile=0){
        if(game.IsEmpty||game.Width<400||game.Height<240)return false;
        var screen=source==0?GetDC(0):source;
        if(screen==0)return false;
        var dc=CreateCompatibleDC(screen);
        var bmp=CreateCompatibleBitmap(screen,width,height);
        var old=SelectObject(dc,bmp);
        try{
            if(dc==0||bmp==0||old==0)return false;
            SetStretchBltMode(dc,3); // COLORONCOLOR keeps edge contrast on shrink.
            var patches=profile switch {
                Profile.Promilia=>SystemPages.PromiliaPatches,
                Profile.Endfield=>SystemPages.EndfieldPatches,
                Profile.Zen=>SystemPages.ZenPatches,
                Profile.Rail=>SystemPages.RailPatches,
                Profile.Silver=>SystemPages.SilverPatches,
                _=>SystemPages.Patches
            };
            foreach(var patch in patches){
                var src=SystemPages.Source(game,patch);
                if(!StretchBlt(dc,patch.Column,patch.Row,patch.W/patch.Scale,patch.H/patch.Scale,screen,src.X,src.Y,src.Width,src.Height,0xcc0020))return false;
            }
            SelectObject(dc,old);
            var image=Imaging.CreateBitmapSourceFromHBitmap(bmp,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            new FormatConvertedBitmap(image,PixelFormats.Bgr32,null,0).CopyPixels(buffer,width*4,0);
            return true;
        }catch(COMException){return false;}
        finally{SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);if(source==0)ReleaseDC(0,screen);}
    }
}
