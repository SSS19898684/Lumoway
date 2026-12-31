using static GuideRunner.UI;
using System.Windows.Media.Imaging;

namespace GuideRunner;
partial class Main {
    // The selected settings page may preview a different game from the active journey.
    sealed record Journey(string Asset, string PlayerName, string Invitation, double FocusY,
        string Accent, string Secondary, string Text, string Muted, string Line, string Panel,
        string PanelEnd, string Field, string Chip, string Rail, string RailEnd, string RailButton,
        string Veil, string ButtonStart, string ButtonEnd) {
        readonly Lazy<BitmapImage> image=new(()=>Art(Asset,1560));
        public BitmapImage Image=>image.Value;
    }
    static readonly Journey[] journeys=[
        new("paimon.png","旅行者","今天想去哪儿探险？",.45,
            "#F7D99F","#137B79","#314361","#5A687B","#D9CDB4","#FFFCF5","#F6F1E7","#FFFAF1","#EAE4D7",
            "#264662","#16233E","#30465F","#10233B","#FFF0C9","#F2CD8C"),
        new("Sparxie.jpg","开拓者","列车即将启程，下一站去哪儿？",.54,
            "#FFDC96","#9FC6FF","#F2F3FF","#BAC6E2","#535779","#252A47","#1A2039","#1C223B","#373D5E",
            "#252943","#101325","#343957","#100F2C","#FFF1C7","#EBBB73"),
        new("Remielle.jpg","绳匠","今天想去新艾利都的哪一站？",.415,
            "#DEFF39","#6DE3EF","#F7F7F4","#C0C3C9","#47494F","#292B2E","#202124","#202124","#393B40",
            "#242527","#101113","#343538","#101114","#E8FF58","#CBF223"),
        new("Alf.jpg","侦探","今晚，从哪条线索查起？",.46,
            "#FFD696","#FFAAA8","#FFF4E4","#DDC3BF","#70505B","#402F3C","#322632","#2E202D","#563A47",
            "#412938","#201923","#583746","#271727","#FFEDC1","#EFB579"),
        new("Ruby.jpg","星临者","准备好和奇波一起出发了吗？",.415,
            "#FFECAD","#08728A","#163D60","#46627B","#B4D3E2","#FCFEFF","#EFF9FF","#FCFEFF","#DCEEF8",
            "#18547C","#10294F","#29618B","#0C365C","#FFEFAD","#FFBE94"),
        new("Rossi.jpg","管理员","今天想去塔卫二的哪里？",.45,
            Signal,Graphite,Graphite,"#515458","#C5C6C8","#FEFEFE","#F6F6F6","#FFFFFF","#E2E3E4",
            Graphite,"#101113","#3B3C3F","#EBEBEB",Signal,Signal),
        new("Sela.jpg","蚀务官","下一段回响，会通往哪里？",.46,
            "#8EFFF2","#C9B0FF","#E8F7FF","#B4C9DE","#415274","#1C2B49","#131F38","#121F36","#2B3B5D",
            "#182B46","#0C1229","#294563","#111734","#CAFFF9","#68E0DD"),
        new("OrangeSoda.png","探索者","今天想玩点什么？小橘陪你呀。",.26,
            "#FFE19D","#087765","#133F50","#446978","#B9DED9","#FFFFFA","#F0FFFC","#FFFEF7","#DDF6ED",
            "#11616D","#0C344D","#217681","#093D54","#FFF0B8","#FFAC60")
    ];
    int themeId;
    Journey skin=>journeys[themeId];
    bool railTheme=>wind&&themeId==1;
    bool streetTheme=>wind&&themeId==2;
    bool darkJourney=>wind&&themeId is 1 or 2 or 3 or 6;
    bool lightVariant=>wind&&themeId is 4 or 5 or Profile.PlayerOnly;
    string Pen=>skin.Text;
    string FadedInk=>skin.Muted;
    string Teal=>skin.Secondary;
    string Bronze=>darkJourney?skin.Accent:themeId switch{4=>"#B44836",5=>Graphite,Profile.PlayerOnly=>"#CE601A",_=>"#AB7843"};

    // Reuse the same layout with a game-specific background drawn once per theme.
    static readonly Lazy<Brush> cosmos=new(()=>JourneyBackground(true)),street=new(()=>JourneyBackground(false));
    static Brush JourneyBackground(bool space){
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            var area=new Rect(0,0,1000,800);
            dc.PushClip(new RectangleGeometry(area));
            dc.DrawRectangle(space?Wash("#191B38","#0B1126",67):Wash("#1D1F21","#101113",78),null,area);
            if(space){
                var random=new Random(42);
                for(int i=0;i<290;i++){
                    double r=i%11==0?1.3:.65;
                    dc.DrawEllipse(Br(i%11==0?"#89FFE9BB":"#669DAFE4"),null,new Point(random.Next(1000),random.Next(800)),r,r);
                }
                dc.PushTransform(new RotateTransform(-17,500,400));
                foreach(var r in new[]{665,673,765})
                    dc.DrawEllipse(null,new System.Windows.Media.Pen(Br("#30A6B4E7"),1),new Point(362,137),r,r*.78);
                dc.Pop();
            }else{
                for(int x=-600;x<1000;x+=18)
                    dc.DrawLine(new System.Windows.Media.Pen(Br("#08FFFFFF"),2),new Point(x,800),new Point(x+600,0));
                for(int y=0;y<24;y++)for(int x=0;x<42-y*2;x++){
                    double r=(42-x-2*y)*.10;
                    dc.DrawEllipse(Br("#25DEFF39"),null,new Point(1000-x*12,800-y*12),r,r);
                }
            }
            dc.Pop();
        }
        var result=new DrawingBrush(group);result.Freeze();return result;
    }
    // Use only the landscape half as a faint backdrop, keeping portraits inside the header.
    static readonly Dictionary<int,Brush> landscapes=new();
    Brush Landscape(){
        if(landscapes.TryGetValue(themeId,out var cached))return cached;
        var group=new DrawingGroup();
        var area=new Rect(0,0,1000,800);
        using(var dc=group.Open()){
            dc.PushClip(new RectangleGeometry(area));
            var wash=themeId switch{
                3=>Wash("#372232","#1D1722",72),4=>Wash("#C9EAFF","#FBF9F1",79),
                Profile.PlayerOnly=>Wash("#C7F6EB","#FFF9E7",78),
                _=>Wash("#132748","#090F28",68)
            };
            dc.DrawRectangle(wash,null,area);
            dc.DrawRectangle(new ImageBrush(skin.Image){Opacity=darkJourney?.13:.09,
                Viewbox=new Rect(.02,0,.50,1),Stretch=Stretch.UniformToFill},null,area);
            var stroke=new System.Windows.Media.Pen(Br(themeId switch{
                3=>"#32F5BE7E",4 or Profile.PlayerOnly=>"#65FFFFFF",_=>"#322DDCDE"}),1);
            if(themeId==3){
                var center=new Point(888,869);
                foreach(double r in new[]{242,248,278,315})dc.DrawEllipse(null,stroke,center,r,r);
                for(int i=0;i<60;i++){
                    double t=i*Math.PI/30;
                    Point Tick(double r)=>new(center.X+r*Math.Cos(t),center.Y+r*Math.Sin(t));
                    dc.DrawLine(stroke,Tick(i%5==0?250:265),Tick(277));
                }
            }else if(themeId==4){
                var stars=new Random(73);
                for(int i=0;i<85;i++){
                    double x=stars.Next(1000),y=stars.Next(800),r=i%7==0?6:2;
                    dc.DrawLine(stroke,new(x-r,y),new(x+r,y));
                    dc.DrawLine(stroke,new(x,y-r),new(x,y+r));
                }
            }else if(themeId==Profile.PlayerOnly){
                foreach(var (x,y,r) in new[]{(892,736,40),(943,680,15),(864,622,11),(81,697,24),(116,745,9)})
                    dc.DrawEllipse(Br("#24FFFFFF"),stroke,new(x,y),r,r);
            }else{
                foreach(double r in new[]{84,117,190,205,325,471})
                    dc.DrawEllipse(null,stroke,new(752,747),r,r*.21);
            }
            dc.Pop();
        }
        var result=new DrawingBrush(group);result.Freeze();return landscapes[themeId]=result;
    }
    System.Windows.Shapes.Path Motif(int size,string color){
        var shape=Star(size,color);
        if(streetTheme)shape.Data=Geometry.Parse("M0,20 L7,0 H15 L8,20 Z M12,20 L19,0 H27 L20,20 Z");
        else if(railTheme)shape.Data=Geometry.Parse("M12,0 L16,8 L24,12 L16,16 L12,24 L8,16 L0,12 L8,8 Z M12,7 L9,12 L12,17 L15,12 Z");
        else if(wind&&themeId>=3)shape.Data=Geometry.Parse(themeId switch{
            3=>"M12,0 Q20,8 14,14 C23,0 30,21 15,15 L18,19 H6 L9,15 C-6,21 1,0 10,14 Q4,8 12,0 Z M12,18 L15,21 12,24 9,21 Z",
            4=>"M12,0 L15,8 24,9 17,15 19,24 12,19 5,24 7,15 0,9 9,8 Z",
            5=>"M0,0 H24 L12,22 Z M8,5 L12,13 16,5 Z",
            Profile.PlayerOnly=>"M12,5 A10,10 0 1 0 12.01,5 Z M10,10 L17,15 10,20 Z M12,4 Q14,-2 22,0 Q20,5 12,4 Z",
            _=>"M13,0 C-5,0 -4,25 12,25 Q21,25 25,16 C13,24 2,8 13,0 Z M19,1 L21,6 27,8 21,10 19,16 17,10 12,8 17,6 Z"
        });
        return shape;
    }
}
