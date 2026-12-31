namespace GuideRunner;

internal sealed partial class SystemPages {
    // Sample the horizontal stroke and four gaps of the +/- pair. Both ends
    // must match, independently of the map colors and the current zoom.
    bool ZoomButton(int cx,int cy,bool bright,int contrast=96,bool requirePlus=false){
        for(int y=cy-1;y<=cy+1;y++)for(int x=cx-1;x<=cx+1;x++){
            int hits=0;
            for(int i=-3;i<=3;i++){
                if(i==0)continue;
                int ink=Light(x+i,y),gap=(Light(x+i,y-4)+Light(x+i,y+4))/2;
                if((bright?ink-gap:gap-ink)>contrast)hits++;
            }
            if(hits<4)continue;
            if(!requirePlus)return true;
            int vertical=0;
            for(int i=-3;i<=3;i++){
                if(i==0)continue;
                int ink=Light(x,y+i),gap=(Light(x-4,y+i)+Light(x+4,y+i))/2;
                if((bright?ink-gap:gap-ink)>contrast)vertical++;
            }
            if(vertical>=4)return true;
        }
        return false;
    }
    bool GenshinZoom(){
        // Terrain shows through the track. Its rim stays lighter than the
        // center even when panning from snow to water or an unlit region.
        int rim=0;
        for(int y=248;y<320;y++){
            int middle=(Light(11,y)+Light(12,y))/2;
            int edge=Math.Max(Light(9,y),Math.Max(Light(14,y),Light(15,y)));
            if(middle<140&&edge-middle>=26)rim++;
        }
        // At 720p antialiasing thins the diamonds. Only relax their contrast
        // when both are present and the track is nearly uninterrupted.
        int plus=BrightCount(6,230,12,12,197),minus=BrightCount(6,326,12,12,197);
        if(rim>=42&&Math.Min(plus,minus)>=(rim>=56?7:14))return true;
        // A PiP can cover one diamond or even the whole zoom track.
        if(Cross(18,58)){
            if(rim>=34&&Math.Max(plus,minus)>=14)return true;
            // The region button has a cream four-pointed star, dark between the arms.
            int arms=0,gaps=0;
            for(int d=6;d<=11;d++)for(int sign=-1;sign<=1;sign+=2){
                if(Light(48+sign*d,240)>189)arms++;
                if(Light(48,240+sign*d)>189)arms++;
                if(Light(48+sign*d,240+d)<188)gaps++;
                if(Light(48+sign*d,240-d)<188)gaps++;
            }
            if(arms>=20&&gaps>=16)return true;
        }
        // Opening the region list replaces the star. Check the gold title
        // on its slate header together with the pale close icon on the right.
        int gold=0,slate=0;
        for(int y=228;y<244;y++)for(int x=78;x<108;x++){
            int k=4*(y*Width+x);
            if(pixels[k+2]>154&&pixels[k+2]>pixels[k+1]+9&&pixels[k+1]>pixels[k]+18)gold++;
            if(pixels[k] is >=70 and <=94&&pixels[k+2] is >=46 and <=70&&pixels[k]>pixels[k+2]+15)slate++;
        }
        return gold>=32&&slate>=185&&Cross(34,52,true)&&Light(15,50)<100;
    }
}

// The close button may appear before the map controls or outlast them.
// A key or mouse press alone must never resume an existing pause.
internal sealed class MapTransition {
    bool keyDown,leftDown,confirmed;
    public bool LeftDown=>leftDown;
    double until;
    public void Reset(){confirmed=keyDown=leftDown=false;until=0;}
    public void Poll(bool key,bool left,bool onMap,double now){
        if(key&&!keyDown||left&&!leftDown&&onMap)until=now+1;
        keyDown=key;leftDown=left;
    }
    public GameView Filter(GameView view,double now){
        if(view==GameView.WorldMap){confirmed=true;until=now+.45;}
        else if(view==GameView.SystemPage&&now<until)return GameView.Unknown;
        else if(view!=GameView.Unknown&&(confirmed||view!=GameView.Exploration)){until=0;confirmed=false;}
        return view;
    }
}

static partial class Desktop {
    internal static bool OverMinimap(int profile,Profile p,Rect viewport,bool zenOutdoor,DpiScale dpi){
        if(viewport.IsEmpty||!GetCursorPos(out var cursor))return false;
        var screen=new Size(SystemParameters.PrimaryScreenWidth*dpi.DpiScaleX,SystemParameters.PrimaryScreenHeight*dpi.DpiScaleY);
        var circle=MapLayout.Circle(profile,p,screen,viewport,1,zenOutdoor);
        var delta=new Point(cursor.X,cursor.Y)-circle.Center;
        return p.SquareCompass?Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))<=circle.Radius:delta.LengthSquared<=circle.Radius*circle.Radius;
    }
}
