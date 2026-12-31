namespace GuideRunner;

internal sealed partial class SystemPages {
    internal static readonly Patch[] PromiliaPatches=[
        new(-96,4,88,84,0,2,0),               // petal close
        new(16,168,264,68,0,0,0,44),          // journal and house
        new(-232,-104,464,64,42,1,2),        // adventure map zoom
        new(420,320,168,104,74,0,0),         // combo and damage labels
        new(-280,16,256,64,74,2,0,84),       // story controls
        new(24,12,144,64,106,0,0,84),        // eye and replay
        new(-208,-24,152,48,106,2,1,156),    // photo challenge shutter
        new(26,-100,408,80,138,0,2),         // friends panel buttons
        new(-160,48,320,104,178,1,1),        // skip confirmation
        new(212,20,64,56,230,0,0),           // help shortcut
        new(-80,150,160,44,258,1,0),         // challenge timer
        new(32,28,48,48,258,0,0,80),         // challenge exit door
        new(64,296,104,180,230,0,0,104),     // challenge objectives
        new(-96,0,192,64,282,1,0),           // building management stationery
        new(-96,-52,192,52,318,1,2),
        new(-380,-64,80,128,180,2,1,164)     // category sidebar seam
    ];
    bool Petal(){
        // The white close button casts a small shadow even on pale pages.
        for(int y=19;y<=22;y++)for(int x=21;x<=23;x++){
            int count=0;
            for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2)
            for(int d=3;d<=6;d++){
                int v=Light(x+sx*d,y+sy*d);
                if(v>215&&v-Light(x+sx*(d+2),y+sy*(d-2))>17)count++;
            }
            if(count>=11)return true;
        }
        return false;
    }
    // Building management uses a back arrow instead of the petal close button.
    // Detect the paper edges and sidebar independently of tile contents or scroll.
    bool PromiliaBuildings(){
        bool top=BrightCount(0,282,96,8,135)<65&&BrightCount(0,298,96,10,214)>885;
        bool bottom=BrightCount(0,318,96,4,208)>350&&BrightCount(0,331,96,12,130)<95;
        if(!top&&!bottom)return false;
        int seam=0;
        for(int y=180;y<244;y++){
            int left=Light(174,y),right=Light(192,y);
            if(left is >=200 and <=225&&right is >=226 and <=248&&right-left is >=10 and <=32)seam++;
        }
        return seam>=48;
    }
    bool PromiliaPhoto(){
        // The photo challenge shares the menu close button. Look for the
        // cream shutter between dark rings and the objective banner above.
        if(BrightCount(176,111,36,14,215)<465||
            BrightCount(157,110,7,16,190)>35||BrightCount(224,110,7,16,190)>35)return false;
        int cream=0;
        for(int y=111;y<125;y++)for(int x=176;x<212;x++){
            int k=4*(y*Width+x);
            if(pixels[k+2]>230&&pixels[k+1]>210&&pixels[k+1]-pixels[k]>28)cream++;
        }
        return cream>410&&BrightCount(0,272,80,8,185)>460;
    }
    GameView DetectPromilia(){
        if(PromiliaPhoto())return GameView.Exploration;
        // Seed inventory quantity bars align with both zoom buttons. Only the
        // map has a vertical stroke through the right button as well.
        if(ZoomButton(13,58,false,66)&&ZoomButton(219,58,false,66,requirePlus:true))return GameView.WorldMap;
        if(Petal()||PromiliaBuildings())return GameView.SystemPage;
        if(BrightCount(0,140,200,6,109)<105&&BrightCount(124,150,70,17,185)>900&&
            BrightCount(6,151,100,16,188)>550)return GameView.SystemPage;
        if(BrightCount(0,180,160,14,190)>2120&&BrightCount(30,209,42,15,130)<329&&
            BrightCount(152,209,8,15,130)<60)return GameView.Dialogue;
        if(BrightCount(9,235,14,13,191)<70&&BrightCount(94,116,12,13,188)>=10&&BrightCount(129,116,13,12,188)>=13&&
            BrightCount(90,81,110,15,199)>=60&&BrightCount(92,81,108,15,145)<1170)return GameView.Dialogue;
        // The timed arena replaces the minimap and shortcuts. Accept two
        // independent anchors so one can be obscured by the floating player.
        bool challenge=PromiliaChallenge();
        if(!challenge){
            int hud=0;
            if(BrightCount(52,9,17,15,208)>57)hud++;
            if(BrightCount(148,9,19,16,210)>74)hud++;
            if(BrightCount(9,235,14,13,191)>79)hud++;
            if(hud<2)return GameView.Unknown;
        }
        if(!PromiliaCombo(challenge))return GameView.Exploration;
        return challenge?GameView.ChallengeCombat:GameView.Combat;
    }
    bool PromiliaChallenge(){
        bool timer=BrightCount(22,264,36,10,180) is >=40 and <=190&&
            BrightCount(10,261,10,16,154)<40&&BrightCount(59,261,10,16,154)<40;
        bool exit=BrightCount(86,264,6,12,200)>=53&&BrightCount(94,265,8,10,200) is >=10 and <=50;
        if(timer&&exit)return true;
        if(!timer&&!exit||BrightCount(106,232,43,10,190) is <60 or >230)return false;
        int goals=0;
        for(int y=270;y<320;y++)for(int x=110;x<156;x++){
            int k=4*(y*Width+x);
            if(pixels[k+1]>152&&pixels[k+1]-pixels[k+2]>48&&pixels[k]>85)goals++;
        }
        return goals>=110;
    }
    bool PromiliaCombo(bool challenge){
        // Sunlit grass can fill both label areas with gold and bright pixels.
        // COMBO has repeated sharp letter edges even on a golden backdrop.
        int gold=0,edges=0;
        for(int y=85;y<101;y++)for(int x=6;x<67;x++){
            if(Gold(x,y))gold++;
            if(Math.Abs(Light(x,y)-Light(x+1,y))>32)edges++;
        }
        if(gold<=145||edges<70)return false;
        // Require bright strokes against locally darker pixels for DAMAGE.
        // The divider also survives scaling when the text becomes soft.
        if(!challenge){
            int strokes=0;
            for(int y=108;y<120;y++)for(int x=6;x<54;x++){
                int v=Light(x,y);
                if(v>=172&&v-Math.Min(Light(x-2,y),Light(x+2,y))>38)strokes++;
            }
            if(strokes>=30)return true;
        }
        for(int y=101;y<=106;y++){
            int line=0;
            for(int x=6;x<76;x++){
                int v=Light(x,y);
                if(v-Light(x,99)>=18&&v-Light(x,108)>=18)line++;
            }
            if(line>=40)return true;
        }
        return false;
    }

    internal static readonly Patch[] EndfieldPatches=[
        new(-384,8,368,72,0,2,0),             // close, map and dialogue controls
        new(24,16,72,72,0,0,0,184),          // dialogue log
        new(-372,64,136,32,36,1,0,164),     // recording title stripe
        new(230,-164,136,60,52,1,2,164),    // recording timer and progress
        new(-376,84,328,100,36,2,0),          // region switcher
        new(48,24,276,64,86,0,0),             // mode, expand arrow
        new(-212,24,96,64,86,2,0,138),       // collapse arrow
        new(138,142,48,48,86,0,0,196),       // minimap player arrow
        new(252,0,216,84,193,0,0,150,3),     // T / Y / I shortcuts
        new(-64,36,128,100,221,1,0,150),     // reward selection header
        new(-212,-172,424,150,118,1,2),      // main menu footer
        new(-240,-328,296,164,193,1,1),      // shortcut wheel
        new(0,132,328,52,275,0,0),           // tracked quest ribbon
        new(-278,-104,120,48,301,1,2),      // photo zoom
        new(158,-104,120,48,301,1,2,60),
        new(-280,180,64,64,301,2,0,120),    // side panel
        new(-64,138,128,48,275,1,0,164),      // challenge clock and digits
        new(-180,-94,360,28,325,1,2,0,4),    // temporary traversal HUD
        new(-368,-72,336,24,332,2,2),        // challenge skill keycaps 1–4
        new(40,260,52,48,301,0,0,152),      // defense objective emblem
        new(246,362,40,40,301,0,0,178),     // abort challenge symbol
        new(96,370,120,24,332,0,0,168)      // abort challenge label
    ];
    // Endfield uses a segmented X with an empty center. Requiring the
    // same background along all axes rejects the tilted traversal icon.
    bool EndfieldClose(int cx,int cy){
        for(int x=cx-1;x<=cx+1;x++)for(int y=cy-1;y<=cy+1;y++){
            int a=Light(x,y-7),b=Light(x,y+7),c=Light(x-7,y),d=Light(x+7,y);
            if(Math.Max(Math.Max(a,b),Math.Max(c,d))-Math.Min(Math.Min(a,b),Math.Min(c,d))>55)continue;
            int hits=0;
            bool dark=a<120;
            bool Arm(int ink,int field)=>dark?ink-field>65:field-ink>65;
            for(int i=2;i<=6;i++){
                if(Arm(Light(x+i,y+i),Light(x+i,y)))hits++;
                if(Arm(Light(x-i,y-i),Light(x-i,y)))hits++;
                if(Arm(Light(x-i,y+i),Light(x,y+i)))hits++;
                if(Arm(Light(x+i,y-i),Light(x,y-i)))hits++;
            }
            if(hits>=12)return true;
        }
        return false;
    }
    bool EndfieldDialogue(){
        // Count independent toolbar controls so a choice or a subtitle change
        // cannot end the pause. A PiP may cover the log on the left.
        bool Key(int x,int y,int w)=>BrightCount(x,y+2,w,6,118)>=2&&
            BrightCount(x,y,w,2,104)+BrightCount(x,y+8,w,2,104)<w;
        bool Tool(int x,int w)=>Key(x-w/2,11,w)&&BrightCount(x-11,23,22,13,138) is >=45 and <=177&&
            BrightCount(x-11,23,22,13,220)<25;
        int controls=0;
        if(Key(196,4,10)&&BrightCount(190,17,16,6,140)>=69&&BrightCount(197,26,17,5,130)>=10)controls++;
        if(Tool(86,10))controls++;   // X / hide UI
        if(Tool(127,10)&&BrightCount(121,27,12,4,125)<12)controls++; // A / auto, hollow center
        if(Tool(167,21)&&BrightCount(171,24,4,11,132)>=13)controls++; // ESC / skip bar
        return controls>=3;
    }
    bool EndfieldRecording(){
        // The audio log shares the menu close icon. Look for the short white
        // header rule on dark paper and the time above the playback track.
        return BrightCount(176,41,52,4,196)>=129&&BrightCount(176,37,52,3,120)<10&&
            BrightCount(176,46,52,3,120)<10&&BrightCount(164,58,68,9,190) is >=45 and <420&&
            BrightCount(164,69,68,5,147)>=265;
    }
    // On the ship and in solo instances the party bar and mode capsule
    // disappear. Check the minimap arrow together with independent shortcuts.
    bool EndfieldSolo(){
        int gold=0;
        for(int y=91;y<106;y++)for(int x=201;x<216;x++)if(Gold(x,y))gold++;
        if(gold<4||BrightCount(201,91,15,15,201)<10||BrightCount(201,91,15,15,98)>204)return false;
        // Visiting another player's ship substitutes Leave / Esc for the toolbar.
        if(BrightCount(184,4,36,20,210)>390&&BrightCount(70,92,24,9,140) is >=7 and <105&&
            BrightCount(70,92,24,9,99)<140)return true;
        int left=0,right=0;
        for(int x=162;x<=210;x+=24)
            if(BrightCount(x-4,194,8,8,142) is >=2 and <35&&BrightCount(x-8,204,16,15,200)>=34)left++;
        for(int x=10;x<=118;x+=36)
            if(BrightCount(x-6,0,12,9,145) is >=2 and <60&&BrightCount(x-10,12,21,22,200)>=80)right++;
        return left>=1&&right>=2&&left+right>=4;
    }
    // Reward selection has no close button. Match the tray and its hollow
    // top, then confirm the prompt and the cancel button in the footer.
    bool EndfieldRewards()=>
        BrightCount(165,251,30,7,201)>178&&BrightCount(168,235,21,3,190)>39&&
        BrightCount(168,239,20,3,141)<14&&BrightCount(60,124,92,11,149)>115&&
        BrightCount(66,154,13,13,183)>74;
    bool EndfieldSmallRing(int cx,int cy,int threshold){
        int ring=0;
        for(int i=0;i<16;i++){
            double angle=i*Math.PI/8;
            int x=cx+(int)Math.Round(Math.Cos(angle)*5.5);
            int y=cy+(int)Math.Round(Math.Sin(angle)*5.5);
            if(BrightCount(x-1,y-1,3,3,threshold)>=2)ring++;
        }
        return ring>=13;
    }
    // Timed challenges replace both field arrows with a withdraw button.
    // Confirm the clock independently of the timer value. A PiP can cover
    // either the withdraw button or the skill row.
    bool EndfieldChallenge(){
        if(!EndfieldSmallRing(171,287,206)||BrightCount(168,284,6,6,205)>22||
            BrightCount(182,281,43,12,210) is <65 or >350)return false;
        bool withdraw=BrightCount(6,93,12,14,220)>135&&BrightCount(22,93,20,14,180)<230&&
            BrightCount(44,93,18,14,220)>215;
        if(withdraw)return true;
        int keys=0;
        for(int x=12;x<=156;x+=48)
            if(BrightCount(x-4,334,8,8,155) is >=3 and <40&&BrightCount(x-4,334,8,8,115)<44)keys++;
        return keys>=3;
    }
    // An active energy deposit has a winged badge under the minimap and
    // a slashed circle on the abort action. Ignore the location and kill count.
    bool EndfieldDefense(){
        if(BrightCount(154,307,22,14,183) is <55 or >235||BrightCount(168,332,45,12,180) is <50 or >280||
            BrightCount(214,332,14,12,130)>35)return false;
        int slash=0;
        for(int i=-3;i<=3;i++){
            if(BrightCount(187+i,310+i,3,3,190)>=2)slash++;
        }
        return slash>=6&&EndfieldSmallRing(188,311,190)&&BrightCount(184,307,8,8,140)<38;
    }
    GameView DetectEndfield(){
        if(EndfieldDialogue()||EndfieldRecording())return GameView.Dialogue;
        if(EndfieldRewards())return GameView.SystemPage;
        if(EndfieldDefense())return GameView.Defense;
        if(EndfieldChallenge())return GameView.Combat;
        // The rotating Esc icon can look like a close button even during combat.
        // Check for the mode capsule or solo shortcuts before treating it as X.
        bool mode=BrightCount(10,96,18,10,207)>=148&&BrightCount(57,96,15,10,207)>=122&&
            BrightCount(32,95,23,12,177)<=225;
        bool solo=!mode&&EndfieldSolo();
        if(!mode&&!solo&&(EndfieldClose(156,17)||EndfieldClose(167,15)||EndfieldClose(154,16))){
            if(ZoomButton(115,17,false,70)&&(BrightCount(0,281,155,12,190)>600||
                BrightCount(25,39,112,44,145)>110))return GameView.WorldMap;
            return GameView.SystemPage;
        }
        if(EndfieldClose(136,317)&&BrightCount(122,303,26,26,166)>390)return GameView.SystemPage;
        if(ZoomButton(30,311,false)&&ZoomButton(90,311,false))return GameView.Camera;
        // The wheel covers the scene while the exploration HUD is still fading.
        if(BrightCount(6,252,25,18,206)>161&&BrightCount(106,207,28,21,206)>185&&
            BrightCount(10,255,16,13,160)<175&&BrightCount(2,232,35,6,150)<73&&
            BrightCount(94,195,51,10,150)<102)return GameView.SystemPage;
        int stripe=0;
        for(int y=119;y<158;y++)for(int x=22;x<200;x+=2)if(Gold(x,y))stripe++;
        if(stripe>574&&BrightCount(42,158,168,34,182)>450&&BrightCount(42,158,168,34,110)<3010)
            return GameView.SystemPage;
        if(solo)return GameView.Exploration;
        if(!mode){
            // Riding a zipline hides even the minimap. Missing HUD is neutral.
            // The compact HUD after travel can restore a prior menu pause.
            int cyan=0;
            for(int y=326;y<=329;y++)for(int x=7;x<82;x++){
                int k=4*(y*Width+x);
                if(pixels[k]>165&&pixels[k+1]>125&&pixels[k+2]<85)cyan++;
            }
            return cyan>=86?GameView.Exploration:GameView.Unknown;
        }
        // On small frames one thinned ring can lose a few more arc samples.
        int left=ArrowRing(119,101),right=ArrowRing(170,101);
        return Math.Min(left,right)>=13&&Math.Max(left,right)>=18?GameView.Combat:GameView.Exploration;
    }
    int ArrowRing(int cx,int cy){
        int hits=0;
        for(int i=0;i<24;i++){
            double a=i*Math.PI/12;
            for(int r=9;r<=11;r++){
                if(Light(cx+(int)Math.Round(Math.Cos(a)*r),cy+(int)Math.Round(Math.Sin(a)*r))>207){
                    hits++;break;
                }
            }
        }
        return BrightCount(cx-6,cy-6,12,12,223)<137?hits:0;
    }
}
