namespace GuideRunner;

internal sealed partial class SystemPages {
    // Pack corner controls at half scale. No portraits, names, UID or quest text.
    internal static readonly Patch[] RailPatches=[
        new(-384,8,376,88,0,2,0),        // top-right controls
        new(56,0,88,88,0,0,0,188),       // wave counter
        new(0,24,320,80,44,0,0),         // phone and dialogue shortcuts
        new(0,196,128,80,44,0,0,160),    // field journal
        new(16,-144,160,76,84,0,2),      // chat
        new(-144,-288,288,76,84,1,2,80), // speaker strip
        new(-612,12,304,76,122,2,0),     // exploration icons
        new(-60,-104,120,76,122,1,2,152),// advance chevron
        new(140,-136,900,72,160,0,2,0,4),// party strip
        new(32,48,12,92,178,0,0),
        new(-434,-124,428,56,224,1,2)         // vertical turn-order rail
    ];
    // White close mark has four narrow diagonal strokes. A pale map still
    // has a weak local contrast, so check the gaps on both axes as well.
    bool RailClose(int cx,int cy){
        for(int y=cy-1;y<=cy+1;y++)for(int x=cx-1;x<=cx+1;x++){
            int good=0;
            for(int dx=-1;dx<=1;dx+=2)for(int dy=-1;dy<=1;dy+=2){
                int hits=0;
                for(int d=3;d<=8;d++){
                    int a=x+d*dx,b=y+d*dy;
                    int arm=Math.Max(Light(a,b),Math.Max(Light(a+1,b),Light(a-1,b)));
                    int gap=(Light(x,b)+Light(a,y))/2;
                    if(arm>190&&arm-gap>22)hits++;
                }
                if(hits>=4)good++;
            }
            if(good==4)return true;
        }
        return false;
    }
    int BrightCount(int x,int y,int w,int h,int threshold){
        int n=0;
        for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)if(Light(i,j)>=threshold)n++;
        return n;
    }
    bool RailKey(int cx,int cy){
        int ink=0,gold=0;
        for(int y=-7;y<=7;y++)for(int x=-7;x<=7;x++){
            int d=x*x+y*y;
            if(d<=36&&Light(cx+x,cy+y)<80)ink++;
            if(d<=54&&Gold(cx+x,cy+y))gold++;
        }
        return ink>=42&&gold>=9;
    }
    bool RailDialogue(){
        bool hotkeys=RailKey(75,62)&&RailKey(135,62);
        int controls=0;
        // The four buttons can be dimmed. Look for separated glyphs, not a bright sky.
        foreach(int x in new[]{22,82,142}){
            int n=BrightCount(x-9,20,18,12,108);
            if(n>=14&&n<165&&BrightCount(x-15,20,5,12,108)<25)controls++;
        }
        int title=0,arrow=0;
        for(int y=90;y<108;y++)for(int x=93;x<211;x++)if(Gold(x,y))title++;
        for(int y=127;y<136;y++)for(int x=175;x<190;x++)if(Gold(x,y))arrow++;
        return hotkeys&&controls>=2||(hotkeys||controls>=2)&&title>=34&&arrow>=5;
    }
    bool RailBattle(){
        // Persistent wave counter: white rectangle, dark digits, black flag field.
        int pale=BrightCount(206,7,23,10,180),dark=BrightCount(206,7,23,10,90);
        bool wave=pale>=100&&dark<218&&BrightCount(190,7,12,10,90)<90;
        int bars=0;
        for(int i=0;i<4;i++){
            int count=0;
            for(int y=165;y<=168;y++)for(int x=7+56*i;x<47+56*i;x++){
                int k=(y*Width+x)*4;
                if(pixels[k+1]>180&&pixels[k]-pixels[k+2]>38&&pixels[k+1]-pixels[k+2]>35)count++;
            }
            if(count>14)bars++;
        }
        int line=0;
        for(int y=178;y<224;y++){
            int v=Math.Max(Light(2,y),Light(3,y));
            if(v>(Light(0,y)+Light(5,y))/2+32)line++;
        }
        // Speed and auto-play have separate cells. Either can be highlighted.
        int speed=BrightCount(53,14,18,12,106),auto=BrightCount(103,14,18,12,106);
        bool controls=speed is >=15 and <185&&auto is >=15 and <185;
        return wave&&(controls||bars>=2||line>=28)||bars>=2&&controls;
    }
    bool RailField(){
        int icons=0;
        foreach(int x in new[]{20,62,104,145}){
            int bright=BrightCount(x-7,129,14,22,219);
            if(bright is >50 and <290)icons++;
        }
        foreach(int x in new[]{73,114,156}){
            int bright=BrightCount(x-10,8,20,23,219);
            if(bright is >50 and <429)icons++;
        }
        bool phone=BrightCount(13,56,17,23,205)>90;
        bool journal=BrightCount(173,54,17,23,205)>90;
        bool chat=BrightCount(6,89,20,8,205)>70&&BrightCount(35,99,27,10,100)<190;
        return icons>=5||icons>=2&&(phone||journal||chat)||phone&&journal&&chat;
    }
    GameView DetectRail(){
        if(ZoomButton(14,238,false)&&ZoomButton(200,238,false))return GameView.WorldMap;
        if(RailClose(163,29)||RailClose(166,20))return GameView.SystemPage;
        if(RailBattle())return GameView.Combat;
        if(RailField())return GameView.Exploration;
        if(RailDialogue())return GameView.Dialogue;
        return GameView.Unknown;
    }
}