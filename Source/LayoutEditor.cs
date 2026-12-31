using static GuideRunner.UI;
namespace GuideRunner;

// Preview with the same HUD and coordinate conversions as the player.
// Only layout fields are copied back when the player clicks Save.
internal sealed class LayoutEditor:Window {
    readonly Settings draft;
    readonly int index;
    readonly Size screen=new(SystemParameters.PrimaryScreenWidth,SystemParameters.PrimaryScreenHeight);
    readonly Overlay sample=new();
    readonly Canvas layer=new();
    readonly Border pip,map,ring;
    readonly Border bar;
    Profile P=>draft.Profiles[index];
    MapCircle circle;
    public LayoutEditor(Settings source,int game){
        index=game;draft=new Settings{Active=game,Size=source.Size,CaptionSize=source.CaptionSize,CenterPrompts=source.CenterPrompts,
            Hints=source.Hints,Steps=source.Steps,Captions=source.Captions};
        draft.Profiles[index]=JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(source.Profiles[index]))!;
        Left=Top=0;Width=screen.Width;Height=screen.Height;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.Manual;Topmost=true;ShowInTaskbar=false;AllowsTransparency=true;
        Background=Br("#47091420");FontFamily=new FontFamily("Microsoft YaHei UI");
        sample.Content=null;sample.Panel.IsHitTestVisible=false;
        var label=V(Txt("▶   画中画预览",18,White,true),Txt("P1   ·   01:26  /  08:20",13,Mint).Space(0,9));
        label.VerticalAlignment=VerticalAlignment.Center;label.HorizontalAlignment=HorizontalAlignment.Center;
        pip=Tile(label,8);pip.Background=new LinearGradientBrush(Br("#172D4A").Color,Br("#23565B").Color,35);pip.Opacity=source.Opacity;
        map=Tile(Txt("视频小地图",13,White,true),0,"#E51C5859");((TextBlock)map.Child).TextAlignment=TextAlignment.Center;
        ring=Tile(Txt("游戏地图",12,White,true),0,"#330C1726");((TextBlock)ring.Child).TextAlignment=TextAlignment.Center;
        foreach(var frame in new[]{pip,map,ring}){
            frame.BorderBrush=Br(Mint);frame.BorderThickness=new(1.5);frame.Cursor=Cursors.SizeAll;layer.Children.Add(frame);
            Drag(frame);
        }
        bar=Tile(H(Txt("拖动定位 · 滚轮缩放",13,Mint,true),Small("恢复默认",Reset),Small("取消",Close),Small("保存布局",()=>{
            var target=source.Profiles[index];target.Pip=P.Pip;target.MapSize=P.MapSize;target.MapPosition=P.MapPosition;target.Region=P.Region;
            DialogResult=true;
        },true)),12);
        Button Small(string name,Action action,bool primary=false)=>Btn(name,action,primary).Space(9);
        bar.HorizontalAlignment=HorizontalAlignment.Center;bar.VerticalAlignment=VerticalAlignment.Bottom;bar.Margin=new(0,12,0,12);
        Content=new Grid{Children={layer,sample.Panel,bar}};
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        Closed+=(_,_)=>sample.Close();Loaded+=(_,_)=>Draw();
    }
    void Reset(){
        var defaults=Profile.Defaults(index);
        P.Pip=defaults.Pip;P.MapPosition=null;P.MapSize=null;P.Region=defaults.Region;Draw();
    }
    void Drag(Border f){
        Vector delta=default;
        f.MouseLeftButtonDown+=(_,e)=>{delta=e.GetPosition(layer)-new Point(Canvas.GetLeft(f),Canvas.GetTop(f));f.CaptureMouse();};
        f.MouseLeftButtonUp+=(_,_)=>f.ReleaseMouseCapture();
        f.MouseMove+=(_,e)=>{
            if(!f.IsMouseCaptured)return;
            var pos=e.GetPosition(layer)-delta;
            if(f==ring)P.Region=circle.Move(pos+new Vector(circle.Radius,circle.Radius),screen).Region(screen);
            else if(f==map)P.MapPosition=MapLayout.Normalize(screen,pos,f.Width);
            else{P.Pip[0]=pos.X/Width;P.Pip[1]=pos.Y/Height;}
            Draw();
        };
        f.MouseWheel+=(_,e)=>{
            double step=Math.Sign(e.Delta);
            if(f==pip)P.Pip[2]=Math.Clamp(P.Pip[2]+20*step,300,850);
            else if(f==map)P.MapSize=Math.Clamp(f.Width+4*step,100,340);
            else P.Region=circle.Resize(circle.Radius+step*2,screen).Region(screen);
            Draw();
        };
    }
    void Draw(){
        circle=MapLayout.Circle(index,P,screen,Rect.Empty,1);
        void Place(Border b,double x,double y,double w,double h){
            b.Width=w;b.Height=h;Canvas.SetLeft(b,x);Canvas.SetTop(b,y);
        }
        var width=Math.Min(P.Pip[2],Math.Min(Width*.85,Height*16/9));
        double height=width*9/16;
        double left=Math.Clamp(P.Pip[0]*Width,0,Width-width),top=Math.Clamp(P.Pip[1]*Height,0,Math.Max(0,Height-height));
        P.Pip=[left/Width,top/Height,width];Place(pip,left,top,width,height);
        double r=circle.Radius;Place(ring,circle.Center.X-r,circle.Center.Y-r,2*r,2*r);
        ring.CornerRadius=new(P.SquareCompass?0:r);ring.Visibility=P.Compass?Visibility.Visible:Visibility.Collapsed;
        var rect=MapLayout.Bounds(index,circle,screen,P.MapPosition,P.MapSize??draft.Size);
        Place(map,rect.X,rect.Y,rect.Width,rect.Height);map.CornerRadius=new(P.RoundInset?rect.Width/2:0);
        map.Visibility=P.Map?Visibility.Visible:Visibility.Collapsed;
        sample.Draw(draft,Directions.Parse("往小地图右上角走",P.Fixed),draft.ShowCaptions?"沿着右上角的小路前进。":"",true,false,steps:draft.ShowSteps?"上坡  →  过桥  →  右转":"");
        sample.Map.Visibility=Visibility.Hidden;
    }
}
