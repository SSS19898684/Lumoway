namespace GuideRunner;

internal sealed partial class SystemPages {
    // 1080p reference rectangles packed at half size into the shared pixel buffer.
    internal static readonly Patch[] ZenPatches=[
        new(48,16,416,96,0,0,0),               // back, pause and party
        new(192,148,248,64,48,0,0),            // ultimate energy digits and PTS suffix
        new(-200,228,200,84,48,2,0,124),       // handbook close tab
        new(-464,104,464,48,90,2,0),           // top shortcut row
        new(40,-136,184,104,114,0,2),          // camera / wheel / functions
        new(-320,392,256,72,114,2,0,92),       // M N P under map
        new(-512,-64,448,48,166,2,2),          // action keys
        new(-120,-300,240,56,190,1,2),         // speaker
        new(488,-114,80,56,190,1,2,120),       // advance
        new(-144,-72,64,56,190,2,1,160),       // shutter
        new(-128,96,64,48,190,2,0,192),
        new(-210,-92,420,64,224,1,2)        // camera Tab
    ];
    internal bool ZenEnergyVisible {get;private set;}
    internal bool ZenEnergyChanged {get;private set;}
    int energyFrames;
    readonly bool[] energyDigits=new bool[74*19];
    internal bool ZenOutdoor {get;private set;}

    int ZenColor(int x,int y,int w,int h,bool yellow=false){
        int n=0;
        for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++){
            int k=(j*Width+i)*4;
            int r=pixels[k+2],g=pixels[k+1],b=pixels[k];
            if(r>130&&b<70&&(yellow?g>130:g<75&&r>g*2))n++;
        }
        return n;
    }
    // Keycaps are dark with a bright central label and a black border.
    bool ZenKey(int x,int y,int half=8){
        int label=BrightCount(x-half,y-5,half*2,10,158);
        return label>=8&&BrightCount(x-half,y-7,half*2,14,60)<half*17;
    }
    bool ZenDialogue(){
        // Both the filmstrip and in-world boxes use a raised name tab and paired chevrons.
        for(int offset=0;offset<=6;offset+=6){
            int top=200-offset;
            if(BrightCount(34,top,52,14,170)<14||BrightCount(18,top,84,14,90)>385)continue;
            if(BrightCount(129,196-offset/2,18,14,160)>=14&&BrightCount(122,195-offset/2,32,16,90)<168)return true;
        }
        return false;
    }
    bool ZenPause(){
        // Two parallel dark slashes inside the grey button. The field has horizontal stripes.
        int rows=0;
        for(int i=-6;i<=6;i++){
            int x=26-(int)Math.Round(i*.48),y=30+i;
            if(Light(x-4,y)<40&&Light(x+3,y)<40&&Light(x,y)>55&&
                Light(x-8,y)>55&&Light(x+7,y)>55)rows++;
        }
        return rows>=5;
    }
    GameView DetectZen(){
        // Ignore the counter's entry animation, also seen after taking a hit while running.
        energyFrames=ZenEnergyVisible?Math.Min(3,energyFrames+1):0;
        ZenEnergyVisible=ZenEnergyChanged=false;
        bool back=ZenColor(20,8,22,18)>29&&ZenColor(10,2,44,10)>22&&ZenColor(12,28,42,12)>20;
        if(back){
            if(ZoomButton(18,240,true)&&ZoomButton(192,240,true,60))return GameView.WorldMap;
            if(ZenKey(208,200,13)&&BrightCount(160,190,29,27,190)>220)return GameView.Camera;
            return GameView.SystemPage;
        }
        // Backless panels: the handbook's red X or the FUNCTIONS drawer's yellow shortcut.
        if(ZenColor(130,55,32,28)>430&&BrightCount(136,62,15,15,33)<150&&
            Light(144,69)<45&&Light(143,49)<78)return GameView.SystemPage;
        if(ZenColor(18,115,35,35,true)>425&&BrightCount(8,150,55,15,168)>47&&
            BrightCount(8,150,55,15,80)<430)return GameView.SystemPage;
        if(ZenPause()){
            bool actions=ZenKey(131,175)&&ZenKey(185,175,15);
            ZenEnergyVisible=BrightCount(7,55,74,19,160)>380&&BrightCount(7,52,74,24,60)<1310&&
                BrightCount(84,62,30,12,160)>62&&BrightCount(84,56,28,6,60)<118;
            if(ZenEnergyVisible){
                // Compare digit silhouettes only. Appearance, disappearance and video noise
                // are not changes. No assumption about an agent's maximum energy.
                int changed=0;
                for(int i=0;i<energyDigits.Length;i++){
                    bool bright=Light(7+i%74,55+i/74)>155;
                    if(energyDigits[i]!=bright)changed++;
                    energyDigits[i]=bright;
                }
                ZenEnergyChanged=energyFrames>=3&&changed>=48;
            }
            if(actions||ZenEnergyVisible)return GameView.Combat;
        }
        int shortcuts=0;
        foreach(int x in new[]{8,51,94,140,184})if(ZenKey(x,102,9))shortcuts++;
        int mapKeys(int y)=>(ZenKey(112,y)?1:0)+(ZenKey(157,y)?1:0)+(ZenKey(203,y)?1:0);
        int city=mapKeys(127),outside=mapKeys(136);
        bool wheel=ZenKey(19,131)&&ZenKey(26,160,12);
        if(shortcuts>=3||Math.Max(city,outside)>=2||wheel){
            if(city!=outside)ZenOutdoor=outside>city;
            return GameView.Exploration;
        }
        if(ZenDialogue())return GameView.Dialogue;
        return GameView.Unknown;
    }
}