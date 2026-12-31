using static GuideRunner.UI;
namespace GuideRunner;

internal readonly record struct MapCircle(Point Center,double Radius){
    // Stock positions are in 1080p HUD units, anchored to the game viewport.
    public static MapCircle Stock(double[] region,Rect view,double pixel){
        double scale=Math.Min(view.Width/1920,view.Height/1080);
        var c=FromRegion(region,new Size(1920,1080));
        double x=c.Center.X>960?view.Right-(1920-c.Center.X)*scale:view.Left+c.Center.X*scale;
        return new(new(x*pixel,(view.Top+c.Center.Y*scale)*pixel),c.Radius*scale*pixel);
    }
    public static MapCircle FromRegion(double[] region,Size screen)=>
        new(new Point(region[0]*screen.Width,region[1]*screen.Height),region[2]*screen.Width/2);
    public double[] Region(Size screen)=>[Center.X/screen.Width,Center.Y/screen.Height,2*Radius/screen.Width];
    public MapCircle Move(Point point,Size screen){
        double r=Math.Clamp(Radius,12,Math.Min(screen.Width,screen.Height)/2);
        return new(new Point(Math.Clamp(point.X,r,screen.Width-r),Math.Clamp(point.Y,r,screen.Height-r)),r);
    }
    public MapCircle Resize(double radius,Size screen){
        double limit=Math.Min(Math.Min(Center.X,screen.Width-Center.X),Math.Min(Center.Y,screen.Height-Center.Y));
        return new(Center,Math.Clamp(radius,12,Math.Max(12,limit)));
    }
    public static MapCircle? Fit(Point a,Point b,Point c,Size screen){
        Vector u=b-a,v=c-a;
        double cross=Vector.CrossProduct(u,v);
        // Points crowded into one arc make the center highly sensitive to a single pixel.
        double longest=Math.Max((c-b).LengthSquared,Math.Max(u.LengthSquared,v.LengthSquared));
        if(longest<400||Math.Abs(cross)<longest*.18)return null;
        var delta=new Vector(u.LengthSquared*v.Y-v.LengthSquared*u.Y,v.LengthSquared*u.X-u.LengthSquared*v.X)/(2*cross);
        var center=a+delta;
        double radius=delta.Length;
        if(radius<12||center.X-radius< -1||center.Y-radius< -1||
           center.X+radius>screen.Width+1||center.Y+radius>screen.Height+1)return null;
        return new MapCircle(center,radius).Move(center,screen);
    }
}

internal sealed partial class MapRing:Window {
    readonly Size screen=new(SystemParameters.PrimaryScreenWidth,SystemParameters.PrimaryScreenHeight);
    readonly RingSurface surface=new();
    readonly TextBlock stats=Txt("",14,Mint,true),help=Txt("",14,White);
    readonly Button fit,save;
    readonly Border bar;
    readonly MatrixTransform barPosition=new();
    readonly double[] initial,preset;
    readonly Rect game;
    MapCircle original,recommended;
    double pixel=1,edgeOffset;
    Vector grab;
    bool scaling,three,automatic;
    public double[]? Selection {get;private set;}
    public bool Square=>surface.Square;
    public MapRing(double[] region,Rect viewport,int gameId=0,bool square=false){
        surface.Square=square;
        preset=Profile.DefaultMap(gameId);
        initial=region;game=viewport;
        Title=square?"伴途 · 方形校准":"伴途 · 圆形校准";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Topmost=true;ShowInTaskbar=false;Background=Br("#01000000");
        WindowStartupLocation=WindowStartupLocation.Manual;Left=Top=0;Width=screen.Width;Height=screen.Height;
        FontFamily=new FontFamily("Microsoft YaHei UI");
        fit=Btn("三点定圆",()=>Mode(!three));
        if(square)fit.Visibility=Visibility.Collapsed;
        save=Btn("保存  Enter",Commit,true);
        var restore=Btn("还原",()=>{Mode(false);Set(original,IsDefault);});
        var stock=Btn(gameId==Profile.PlayerOnly?"默认位置":Settings.Games[gameId]+"推荐",()=>{Mode(false);Set(recommended,true);});
        var actions=H(fit,stock.Space(7),restore.Space(7),Btn("取消  Esc",Close).Space(7),save.Space(7));
        var heading=Txt(square?"对齐小地图边框":"对齐小地图外圈",17,White,true);
        if(gameId==Profile.PlayerOnly){
            Button? shape=null;
            shape=Btn(square?"切换圆形":"切换方形",()=>{
                Mode(false);surface.Square=!surface.Square;
                shape!.Content=Square?"切换圆形":"切换方形";
                Title=Square?"伴途 · 方形校准":"伴途 · 圆形校准";
                heading.Text=Square?"对齐小地图边框":"对齐小地图外圈";
                fit.Visibility=Square?Visibility.Collapsed:Visibility.Visible;
                Set(surface.Circle,automatic);
            });
            actions.Children.Insert(0,shape.Space(0,0,7));
        }
        var content=V(Row(heading,stats),help.Space(0,9,0,13),actions);
        bar=Tile(content,16,"#F5111C2D",14);
        bar.BorderBrush=Br("#6658D7C3");bar.BorderThickness=new(1);
        bar.HorizontalAlignment=HorizontalAlignment.Left;bar.VerticalAlignment=VerticalAlignment.Top;
        bar.RenderTransform=barPosition;
        bar.SizeChanged+=(_,_)=>PlaceBar();
        Content=new Grid{Children={surface,bar}};
        Loaded+=(_,_)=>{
            pixel=1/VisualTreeHelper.GetDpi(this).DpiScaleX;
            recommended=MapCircle.Stock(preset,new Rect(screen),1);
            if(!game.IsEmpty){
                var candidate=MapCircle.Stock(preset,game,pixel);
                if(new Rect(screen).Contains(candidate.Center))recommended=candidate.Move(candidate.Center,screen);
            }
            var saved=MapCircle.FromRegion(initial,screen);
            original=IsDefault?recommended:saved.Move(saved.Center,screen);
            Set(original,IsDefault);Mode(false);if(ShowActivated)Focus();
        };
        surface.MouseLeftButtonDown+=(_,e)=>Begin(e.GetPosition(surface));
        surface.MouseLeftButtonUp+=(_,_)=>surface.ReleaseMouseCapture();
        surface.MouseMove+=(_,e)=>Drag(e.GetPosition(surface));
        PreviewMouseWheel+=(_,e)=>{if(!three)Resize(Math.Sign(e.Delta));e.Handled=true;};
        PreviewKeyDown+=Keys;
    }
    bool IsDefault=>initial.SequenceEqual(preset);
    double Step=>pixel*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?5:1);
    void Set(MapCircle circle,bool stock=false){
        surface.Circle=circle;automatic=stock;
        stats.Text=surface.Square?$"中心  {circle.Center.X/pixel:0}, {circle.Center.Y/pixel:0}    边长  {circle.Radius*2/pixel:0} px":
            $"圆心  {circle.Center.X/pixel:0}, {circle.Center.Y/pixel:0}    半径  {circle.Radius/pixel:0} px";
        PlaceBar();
        surface.InvalidateVisual();
    }
    void PlaceBar(){
        if(bar.ActualWidth>0&&bar.ActualHeight>0)
            barPosition.Matrix=BarPlacement(surface.Circle,screen,bar.RenderSize);
    }
    internal static Matrix BarPlacement(MapCircle circle,Size screen,Size panel){
        const double margin=12,gap=40;
        var c=circle.Center;
        double offset=circle.Radius+gap;
        // Prefer below the map. Only scale down if no side fits at full size.
        double best=0;
        Matrix result=Matrix.Identity;
        foreach(var (dx,dy) in new[]{(0,1),(0,-1),(1,0),(-1,0)}){
            double roomX=dx==0?screen.Width-2*margin:(dx>0?screen.Width-c.X:c.X)-offset-margin;
            double roomY=dy==0?screen.Height-2*margin:(dy>0?screen.Height-c.Y:c.Y)-offset-margin;
            double scale=Math.Min(1,Math.Min(roomX/panel.Width,roomY/panel.Height));
            if(scale<=best)continue;
            double w=panel.Width*scale,h=panel.Height*scale;
            double x=dx==0?Math.Clamp(c.X-w/2,margin,Math.Max(margin,screen.Width-margin-w)):c.X+dx*offset-(dx<0?w:0);
            double y=dy==0?Math.Clamp(c.Y-h/2,margin,Math.Max(margin,screen.Height-margin-h)):c.Y+dy*offset-(dy<0?h:0);
            result=new Matrix(scale,0,0,scale,x,y);
            if(scale==1)break;
            best=scale;
        }
        return result;
    }
    void Mode(bool on){
        three=on;surface.Picking=on;surface.Points.Clear();
        fit.Content=on?"结束取点":"三点定圆";save.IsEnabled=!on;
        surface.Cursor=on?Cursors.Cross:Cursors.Arrow;
        help.Text=on?"在圆周上分散点击 3 处，建议选上、右、下。  0 / 3":
            "拖动内部移动，拖边或滚轮缩放。方向键微调，按住 Shift 加速。";
        surface.InvalidateVisual();
    }
    double Distance(Vector delta)=>surface.Square?Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y)):delta.Length;
    void Begin(Point point){
        if(three){
            var list=surface.Points;list.Add(point);surface.InvalidateVisual();
            if(list.Count<3){help.Text=$"继续点击圆周，尽量离已有标记远一些。  {list.Count} / 3";return;}
            if(MapCircle.Fit(list[0],list[1],list[2],screen) is MapCircle result){
                Mode(false);Set(result);
            }else{list.Clear();help.Text="三个点太近或圆超出屏幕，请在圆周上分开重选。  0 / 3";}
            return;
        }
        var ring=surface.Circle;
        edgeOffset=Distance(point-ring.Center)-ring.Radius;
        scaling=Math.Abs(edgeOffset)<=10;
        if(edgeOffset>10)Set(ring.Move(point,screen));
        grab=point-surface.Circle.Center;
        surface.CaptureMouse();
    }
    void Drag(Point point){
        if(three)return;
        var ring=surface.Circle;
        if(surface.IsMouseCaptured){
            if(scaling)Set(ring.Resize(Distance(point-ring.Center)-edgeOffset,screen));
            else Set(ring.Move(point-grab,screen));
        }else{
            double d=Distance(point-ring.Center)-ring.Radius;
            surface.Cursor=Math.Abs(d)<=10?Cursors.SizeNWSE:d<0?Cursors.SizeAll:Cursors.Cross;
        }
    }
    void Resize(int ticks)=>Set(surface.Circle.Resize(surface.Circle.Radius+ticks*Step,screen));
    void Keys(object sender,KeyEventArgs e){
        e.Handled=true;
        if(e.Key==Key.Escape){Close();return;}
        if(three)return;
        if(e.Key==Key.Enter){Commit();return;}
        if(e.Key is Key.Add or Key.OemPlus){Resize(1);return;}
        if(e.Key is Key.Subtract or Key.OemMinus){Resize(-1);return;}
        var offset=e.Key switch{
            Key.Left=>new Vector(-Step,0),Key.Right=>new Vector(Step,0),
            Key.Up=>new Vector(0,-Step),Key.Down=>new Vector(0,Step),_=>new Vector()
        };
        if(offset.LengthSquared==0){e.Handled=false;return;}
        Set(surface.Circle.Move(surface.Circle.Center+offset,screen));
    }
    void Commit(){
        if(three)return;
        Selection=automatic?preset:surface.Circle.Region(screen);
        DialogResult=true;
    }
    sealed class RingSurface:FrameworkElement {
        public MapCircle Circle;
        public bool Picking,Square;
        public readonly List<Point> Points=[];
        protected override void OnRender(DrawingContext dc){
            var full=new RectangleGeometry(new Rect(RenderSize));
            dc.DrawGeometry(Brushes.Transparent,null,full);
            if(Picking){
                foreach(var p in Points)dc.DrawEllipse(Br("#FFDB74"),new Pen(Br(Ink),2),p,5,5);
                return;
            }
            var c=Circle.Center;double r=Circle.Radius;
            if(r<12)return;
            Geometry disk=Square?new RectangleGeometry(new Rect(c.X-r,c.Y-r,2*r,2*r)):new EllipseGeometry(c,r,r);
            dc.DrawGeometry(Br("#50061221"),null,new CombinedGeometry(GeometryCombineMode.Exclude,full,disk));
            var dark=new Pen(Br("#DD0A1424"),3.2);
            var accent=new Pen(Br(Mint),1.4);
            dc.DrawGeometry(null,dark,disk);dc.DrawGeometry(null,accent,disk);
            for(int i=0;i<4;i++){
                Vector v=new(Math.Cos(i*Math.PI/2),Math.Sin(i*Math.PI/2));
                var edge=c+r*v;
                dc.DrawLine(dark,c+4*v,c+14*v);dc.DrawLine(accent,c+4*v,c+14*v);
                dc.DrawEllipse(Br("#FFDC79"),new Pen(Br(Ink),1.5),edge,4,4);
            }
        }
    }
}