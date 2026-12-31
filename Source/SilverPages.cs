namespace GuideRunner;

internal sealed partial class SystemPages {
    internal static readonly Patch[] SilverPatches=[
        new(-180,0,176,104,0,2,0),    // Gold close symbol or fast-forward control
        new(-448,36,428,88,52,2,0),   // Exploration shortcuts below the top-right icons
        new(32,20,328,200,96,0,0),    // Field journal and tracker next to the map
        new(-218,50,60,56,196,2,0),   // Round pause button during dialogue
        new(-244,-158,96,144,96,2,2,170),
        new(-72,-240,48,44,224,2,1),new(-72,182,48,44,246,2,1), // Safe controls
        new(-390,40,800,112,196,1,1,32,4) // Four wheels, packed beside the pause button
    ];
    bool Gold(int x,int y){
        int k=(y*Width+x)*4;
        int b=pixels[k],g=pixels[k+1],r=pixels[k+2];
        return r>=150&&g>=120&&r-b>47&&g-b>22&&r>=g;
    }
    bool SilverClose(){
        // Four separate gold petals with dark gaps on the two axes.
        for(int y=24;y<=32;y++)for(int x=40;x<=59;x++){ // Photo mode shifts the button inward.
            if(Gold(x,y)||Light(x,y)>145)continue;
            int petals=0,gaps=0;
            for(int d=4;d<=8;d++){
                if(Gold(x+d,y+d))petals++;
                if(Gold(x-d,y+d))petals++;
                if(Gold(x+d,y-d))petals++;
                if(Gold(x-d,y-d))petals++;
                if(Light(x+d,y)<130&&Light(x-d,y)<130)gaps++;
                if(Light(x,y+d)<130&&Light(x,y-d)<130)gaps++;
            }
            if(petals>=15&&gaps>=8)return true;
        }
        return false;
    }
    bool SilverPcDialogue(){
        // PC has a round playback button and a much larger skip arrow than the old layout.
        for(int y=208;y<=212;y++)for(int x=13;x<=17;x++){
            int rim=0;
            for(int i=-3;i<=3;i++){
                if(Light(x-5,y+i)>190)rim++;
                if(Light(x+5,y+i)>190)rim++;
                if(Light(x+i,y-5)>190)rim++;
                if(Light(x+i,y+5)>190)rim++;
            }
            if(rim<22)continue;
            for(int sx=40;sx<=44;sx++)for(int sy=37;sy<=41;sy++){
                int stem=0,tip=0;
                for(int j=-6;j<=6;j++){
                    if(Light(sx,sy+j)>194&&Light(sx-2,sy+j)<170)stem++;
                    int edge=sx+18-(int)Math.Round(Math.Abs(j)*1.65);
                    if(Math.Max(Light(edge,sy+j),Light(edge+1,sy+j))>168)tip++;
                }
                if(stem>=10&&tip>=7)return true;
            }
        }
        return false;
    }
    bool SilverDialogue(){
        // The skip control has two bright vertical strokes and two tips.
        // The binding to its left can be a controller button or a keyboard key.
        for(int y=17;y<=23;y++)for(int x=44;x<=52;x++)for(int gap=7;gap<=9;gap++){
            int edges=0;
            for(int i=-3;i<=3;i++){
                if(Light(x,y+i)>161&&Light(x,y+i)-Light(x-2,y+i)>36)edges++;
                if(Light(x+gap,y+i)>155&&Light(x+gap,y+i)-Light(x+gap-2,y+i)>32)edges++;
            }
            if(edges<8)continue;
            int tips=0;
            for(int i=0;i<=5;i++){
                int dy=3-i/2;
                for(int j=0;j<=gap;j+=gap){
                    if(Math.Max(Light(x+j+i,y-dy),Light(x+j+i,y-dy-1))>162)tips++;
                    if(Math.Max(Light(x+j+i,y+dy),Light(x+j+i,y+dy+1))>162)tips++;
                }
            }
            // Require open space around the two arrows, unlike adjacent bright HUD icons.
            int clear=0;
            for(int i=0;i<=gap+5;i++)
                if(Light(x+i,y-6)<165&&Light(x+i,y+6)<165)clear++;
            if(tips>=14&&clear>=8)return true;
        }
        return false;
    }
    bool SilverField(){
        // The PC world HUD can return without a health gauge. Look for the
        // inset diamond on the journal, and the separate lined quest icon.
        bool journal=false;
        for(int y=109;y<=114&&!journal;y++)for(int x=126;x<=130;x++){
            int paper=0,ink=0;
            for(int d=-4;d<=4;d++){
                if(Light(x+d,y-5)>165)paper++;
                if(Light(x+d,y+5)>160)paper++;
                int offset=Math.Max(0,3-Math.Abs(d));
                if(Light(x+d,y-offset)<145)ink++;
                if(Light(x+d,y+offset)<145)ink++;
            }
            if(paper>=13&&ink>=10)journal=true;
        }
        return journal&&QuestIcon();
    }
    bool QuestIcon(){
        for(int x=16;x<=20;x++)for(int y=169;y<=174;y++){
            int bars=0;
            for(int dx=-4;dx<=4;dx++){
                if(Light(x+dx,y)>168&&Light(x+dx,y+2)<140)bars++;
                if(Math.Max(Light(x+dx,y+3),Light(x+dx,y+4))>160&&Light(x+dx,y+5)<145)bars++;
                if(Math.Max(Light(x+dx,y+10),Light(x+dx,y+11))>150)bars++;
            }
            if(bars>=18)return true;
        }
        return false;
    }
    bool SilverShortcuts(){
        // Repeating icon/key pairs. Ignore the key labels, notification dots and bindings.
        int matches=0;
        for(int x=14;x<=182;x+=42){
            int dark=0,glyph=0,icon=0;
            for(int y=82;y<=90;y++)for(int dx=-4;dx<=4;dx++){
                int light=Light(x+dx,y);
                if(light<85)dark++;
                if(light>140)glyph++;
            }
            if(dark<38||glyph<4)continue;
            for(int y=54;y<=69;y++)for(int dx=-9;dx<=9;dx++)
                if(Gold(x+dx,y)||Light(x+dx,y)>191)icon++;
            if(icon>=32&&++matches>=3)return true;
        }
        return false;
    }
    bool SilverStealth(){
        // Stacked horizontal edges around the diamond, paired with the left quest book.
        int top=0,bottom=0;
        for(int x=46;x<=63;x++){
            if(Math.Max(Light(x,21),Light(x,22))>160&&Light(x,24)<145)top++;
            if(Math.Max(Math.Max(Light(x,32),Light(x,33)),Math.Max(Light(x,34),Light(x,35)))>160&&Light(x,30)<145)bottom++;
        }
        return top>=10&&bottom>=10&&QuestIcon();
    }
    bool SilverSafe(){
        // Two rows of dark keycaps with pale legends, plus the repeated lower
        // bronze segments on the dials. Never read the numbers or the key names.
        int keys=0;
        foreach(int y in new[]{108,130})foreach(int x in new[]{185,202}){
            int light=0,dark=0;
            for(int j=-4;j<=4;j++)for(int i=-4;i<=4;i++){
                int v=Light(x+i,y+j);
                if(v>140)light++;
                if(v<90)dark++;
            }
            if(light>=5&&dark>=30)keys++;
        }
        if(keys<2)return false;
        int wheels=0;
        foreach(int x in new[]{43,102,166,226}){
            int bronze=0;
            for(int i=-5;i<=5;i++)for(int y=206;y<=218;y++){
                int k=((y*Width)+x+i)*4;
                int b=pixels[k],g=pixels[k+1],r=pixels[k+2];
                if(r>b+35&&g>b+9&&r>g+14&&r>61&&Light(x+i,y-8)<100)bronze++;
            }
            if(bronze>=26)wheels++;
        }
        // One row may be covered by PiP, or two dials can be in motion.
        // Require all four matches on the other side when either signal is weak.
        return wheels>=2&&keys+wheels>=6;
    }
    internal GameView DetectSilver(){
        if(ZoomButton(12,235,true)&&ZoomButton(12,257,true))return GameView.WorldMap;
        if(SilverClose())return SilverSafe()?GameView.Safe:GameView.SystemPage;
        if(SilverStealth())return GameView.Stealth;
        if(SilverPcDialogue())return GameView.Dialogue;
        if(SilverField()||SilverShortcuts())return GameView.Exploration;
        return SilverDialogue()?GameView.Dialogue:GameView.Unknown;
    }
}
