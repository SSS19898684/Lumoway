using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace GuideRunner;

static partial class Desktop {
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(nint hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(nint hwnd,int id);
    [DllImport("user32.dll")] static extern int GetWindowLong(nint hwnd,int index);
    [DllImport("user32.dll",SetLastError=true)] static extern int SetWindowLong(nint hwnd,int index,int value);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetLayeredWindowAttributes(nint hwnd,uint color,byte alpha,uint flag);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Pt point);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Pt point);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd,out Box rect);
    // WindowFromPoint skips a click-through PiP. Use its physical bounds for recovery.
    public static bool CursorInside(nint hwnd)=>GetCursorPos(out var p)&&GetWindowRect(hwnd,out var r)&&
        p.X>=r.L&&p.X<r.R&&p.Y>=r.T&&p.Y<r.B;
    [DllImport("user32.dll")] static extern nint GetAncestor(nint hwnd,uint flags);
    // Include the WebView child, but exclude windows covering the PiP.
    public static bool Hovered(nint hwnd)=>hwnd!=0&&GetCursorPos(out var point)&&GetAncestor(WindowFromPoint(point),2)==hwnd;
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd,out int pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetClientRect(nint hwnd,out Box rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint hwnd, ref Pt point);
    [DllImport("user32.dll")] static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint hwnd,nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleBitmap(nint dc,int w,int h);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(nint dest,int x,int y,int w,int h,nint src,int x1,int y1,int width,int height,uint op);
    [StructLayout(LayoutKind.Sequential)]struct Box { public int L,T,R,B; }
    [StructLayout(LayoutKind.Sequential)]struct Pt { public int X,Y; }
    public static bool Down(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(nint hwnd,out uint color,out byte alpha,out uint flags);
    public static int Alpha(nint h)=>(GetWindowLong(h,-20)&0x80000)==0?255:GetLayeredWindowAttributes(h,out _,out byte alpha,out _)?alpha:-1;
#if DEBUG
    public static bool PassesMouse(nint h)=>(GetWindowLong(h,-20)&0x20)!=0;
#endif
    public static bool StillForeground(nint handle)=>handle!=0&&handle==GetForegroundWindow();
    public static Rect Game(string names,out nint handle){
        handle=0;
        if(names.Length==0)return Rect.Empty;
        var h=GetForegroundWindow();
        GetWindowThreadProcessId(h,out int id);
        try{
            using var proc=Process.GetProcessById(id);
            if(!names.Split('|').Contains(proc.ProcessName,StringComparer.OrdinalIgnoreCase))return Rect.Empty;
            Pt pt=new();if(!GetClientRect(h,out var r)||!ClientToScreen(h,ref pt)||r.R<400||r.B<240)return Rect.Empty;
            handle=h;
            return new Rect(pt.X,pt.Y,r.R,r.B);
        }catch{return Rect.Empty;}
    }
    [ThreadStatic] internal static bool ChangingLayer;
    const int NoActivate=0x08000000,Transparent=0x20,Layered=0x80000;
    internal static bool Protected(nint h)=>(GetWindowLong(h,-20)&(NoActivate|Transparent|Layered))==(NoActivate|Transparent|Layered);
    public static void EnsureLayer(nint h,bool through,double alpha){
        if(h==0)return;
        int ex=GetWindowLong(h,-20);
        if((ex&(Transparent|NoActivate))!=(through?Transparent|NoActivate:0)||((ex&Layered)!=0)!=(through||alpha<.999)||Alpha(h)!=(int)(255*alpha))
            Apply(h,through,alpha,false);
    }
    public static void Layer(Window window,bool through,double alpha,bool overlay=false){
        nint h=new WindowInteropHelper(window).Handle;
        if(h!=0)Apply(h,through,alpha,overlay);
    }
    static void Apply(nint h,bool through,double alpha,bool overlay){
        int ex=GetWindowLong(h,-20);
        int style=through?ex|Transparent|NoActivate:ex&~(Transparent|NoActivate);
        if(!overlay)style=(through||alpha<.999)?style|0x80000:style&~0x80000;
        if(style!=ex){
            ChangingLayer=true;
            try{SetWindowLong(h,-20,style);}finally{ChangingLayer=false;}
        }
        if(!overlay&&(style&0x80000)!=0)SetLayeredWindowAttributes(h,0,(byte)(alpha*255),2);
    }
    const int w=480,h=232;
    static readonly byte[] sample=new byte[w*h*4];
    internal static Rect ScanArea(Rect game,bool silver)=>new(game.X+.16*game.Width,
        game.Y+(silver?.025:.075)*game.Height,.68*game.Width,(silver?.695:.645)*game.Height);
    public static bool Enemy(Rect game,Rect pip,bool silver=false){
        var area=ScanArea(game,silver);
        var screen=GetDC(0);var dc=CreateCompatibleDC(screen);
        var bmp=CreateCompatibleBitmap(screen,w,h);var old=SelectObject(dc,bmp);
        try{
            if(!StretchBlt(dc,0,0,w,h,screen,(int)area.X,(int)area.Y,(int)area.Width,(int)area.Height,0xcc0020))return false;
            SelectObject(dc,old);
            var img=Imaging.CreateBitmapSourceFromHBitmap(bmp,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            new FormatConvertedBitmap(img,PixelFormats.Bgr32,null,0).CopyPixels(sample,w*4,0);
            var exclude=new Rect((pip.X-area.X)*w/area.Width,(pip.Y-area.Y)*h/area.Height,pip.Width*w/area.Width,pip.Height*h/area.Height);
            return silver?HasSilverBar(sample,exclude):HasBar(sample,exclude);
        }finally{SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);ReleaseDC(0,screen);}
    }
    // Pale fill on a narrow dark track. Skip the PiP and outer HUD.
    internal static bool HasSilverBar(byte[] bytes,Rect exclude){
        const int stride=4*w;
        for(int y=3;y<h-3;y++){
            int run=0;
            for(int x=0;x<w;x++){
                int k=(y*w+x)*4;
                int b=bytes[k],g=bytes[k+1],r=bytes[k+2];
                bool pale=g>=179&&Math.Abs(g-r)<24&&Math.Abs(g-b)<28;
                if(!pale||exclude.Contains(x,y)||bytes[k+1-3*stride]>g-65||bytes[k+1+2*stride]>g-75){
                    run=0;continue;
                }
                if(++run>=28)return true;
            }
        }
        return false;
    }
    internal static bool HasBar(byte[] bytes,Rect exclude){
        bool Red(int k)=>bytes[k+2]>165&&bytes[k+1]<130&&bytes[k+2]>bytes[k+1]*1.6&&bytes[k]<140;
        for(int y=4;y<h-4;y++){
            int run=0;
            for(int x=0;x<w;x++){
                int k=(y*w+x)*4;
                run=Red(k)&&!exclude.Contains(x,y)&&!Red(k-w*12)&&!Red(k+w*12)?run+1:0;
                if(run>=16)return true;
            }
        }
        return false;
    }
}
// All of the compass artwork is drawn in the overlay. The game's map remains untouched.
sealed class CompassBadge:Border {
    static LinearGradientBrush Fill(string top,string bottom){
        var brush=new LinearGradientBrush(UI.Br(top).Color,UI.Br(bottom).Color,90);
        brush.Freeze();return brush;
    }
    static readonly Brush gold=Fill("#FFF4A1","#FFB92D"),navy=Fill("#ED273D54","#ED0B172C");
    static readonly Pen outline=new(UI.Br("#E90C162B"),2),edge=new(UI.Br("#E6F2D395"),1.2),lit=new(UI.Br("#FFFFEE"),2);
    bool active;
    public bool Highlight {
        get=>active;
        set{if(value==active)return;active=value;InvalidateVisual();}
    }
    protected override void OnRender(DrawingContext dc){
        // During the first layout an empty badge may have no size yet. Both
        // outlines require a 3 DIP inset on each side.
        var size=RenderSize;
        if(size.Width<=6||size.Height<=6)return;
        var rect=new Rect(1,1,size.Width-2,size.Height-2);
        double round=rect.Height/2;
        dc.DrawRoundedRectangle(active?gold:navy,outline,rect,round,round);
        rect.Inflate(-2,-2);
        dc.DrawRoundedRectangle(null,active?lit:edge,rect,round-2,round-2);
    }
}
class Overlay:Window {
    public readonly Canvas Panel=new();
    public readonly Image Map=new(){Stretch=Stretch.Uniform};
    readonly CompassBadge[] badges=new CompassBadge[8];
    readonly RotateTransform bearing=new();
    readonly System.Windows.Shapes.Path pointer=new(){
        Data=Geometry.Parse("M 1,15 L 14,1 L 27,15 L 14,10 Z"),
        Fill=UI.Br("#FFDC54"),Stroke=UI.Br("#101B30"),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,
        RenderTransformOrigin=new Point(.5,.5),Width=28,Height=16
    };
    readonly Border hint=new(){CornerRadius=new(14),Padding=new(18,7,18,8),Background=UI.Br("#E60C1626")};
    readonly TextBlock line=UI.Txt("",34,"#FFDE55",true);
    readonly TextBlock sequence=UI.Txt("",26,"#FFDE55",true);
    readonly TextBlock ending=UI.Txt("",24,"#FFF1C6",true);
    readonly Border endCard=new(){Visibility=Visibility.Collapsed,Background=UI.Br("#E60C1626"),CornerRadius=new(14),Padding=new(20,10,20,10)};
    internal void ShowEnding(string text){
        if(ending.Text==text)return;
        ending.Text=text;
        endCard.Visibility=text.Length>0?Visibility.Visible:Visibility.Collapsed;
        if(text.Length==0)return;
        endCard.Measure(new Size(Width,Height));
        Canvas.SetLeft(endCard,(Width-endCard.DesiredSize.Width)/2);
        Canvas.SetTop(endCard,(Height-endCard.DesiredSize.Height)/2);
    }
    readonly TextBlock caption=UI.Txt("",22,"#FFFFFF",true);
#if DEBUG
    internal string SequenceText=>sequence.Text;
    internal bool CaptionVisible=>caption.Visibility==Visibility.Visible;
    internal bool DirectionVisible=>line.Visibility==Visibility.Visible;
#endif
    nint handle;
    internal void EnsurePassive(){
        // The WPF per-pixel window owns its alpha. Never reset it with SetLayeredWindowAttributes.
        if(handle!=0&&!Desktop.Protected(handle))Desktop.Layer(this,true,1,true);
    }
    public Overlay(){
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;
        ShowInTaskbar=false;ShowActivated=false;Topmost=true;IsHitTestVisible=false;Content=Panel;
        Left=0;Top=0;Width=SystemParameters.PrimaryScreenWidth;Height=SystemParameters.PrimaryScreenHeight;
        SourceInitialized+=(_,_)=>{handle=new WindowInteropHelper(this).Handle;EnsurePassive();};
        Loaded+=(_,_)=>EnsurePassive();
        endCard.Child=ending;Panel.Children.Add(endCard);Canvas.SetZIndex(endCard,3);
        Panel.Children.Add(Map);
        for(int i=0;i<8;i++){
            var l=UI.Txt("",26,"#FFFFFF",true);l.TextAlignment=TextAlignment.Center;l.FontWeight=FontWeights.Bold;
            badges[i]=new CompassBadge{Visibility=Visibility.Collapsed,Child=l,Effect=new System.Windows.Media.Effects.DropShadowEffect{
                Color=UI.Br("#0B1628").Color,ShadowDepth=2,Direction=270,BlurRadius=5,Opacity=.72
            }};
            Panel.Children.Add(badges[i]);
        }
        pointer.Visibility=hint.Visibility=Visibility.Collapsed;
        pointer.RenderTransform=bearing;Panel.Children.Add(pointer);
        hint.BorderBrush=UI.Br("#BCDFC18D");hint.BorderThickness=new(1);
        sequence.TextAlignment=line.TextAlignment=caption.TextAlignment=TextAlignment.Center;
        sequence.TextWrapping=caption.TextWrapping=TextWrapping.Wrap;
        hint.Child=UI.V(line,sequence,caption);Panel.Children.Add(hint);
    }
    public void Draw(Settings s,Hint? direction,string text,bool active,bool fight,int? preview=null,Rect? game=null,string steps="",bool zenOutdoor=false){
        int index=preview??s.Active;
        var p=s.Profiles[index];
        var screen=new Size(Width,Height);
        var circle=MapLayout.Circle(index,p,screen,game??Rect.Empty,1/VisualTreeHelper.GetDpi(this).DpiScaleX,zenOutdoor);
        double x=circle.Center.X,y=circle.Center.Y,radius=circle.Radius;
        pointer.Visibility=Visibility.Collapsed;
        for(int i=0;i<8;i++){
            var badge=badges[i];bool selected=direction?.Index==i;
            if(!active||fight||(!p.Compass&&preview==null)||(i%2!=0&&!selected)){
                badge.Visibility=Visibility.Collapsed;continue;
            }
            badge.Visibility=Visibility.Visible;
            var l=(TextBlock)badge.Child;
            l.Text=p.Fixed?Directions.Names[i]:Directions.Relative[i];
            l.Foreground=UI.Br(selected?"#15223B":"#FFF9E9");
            bool diagonal=i%2!=0;
            double maxSize=diagonal?.25:direction?.Index%2==1?.27:.32;
            l.FontSize=Math.Min(p.DirectionSize,Math.Max(16,radius*maxSize))*(selected?1.28:1);
            double pad=diagonal?Math.Min(12,radius*.115):4;
            badge.Padding=new(pad,0,pad,2);
            badge.MinWidth=badge.MinHeight=Math.Ceiling(l.FontSize*(selected?1.66:1.58));
            badge.Highlight=selected;
            System.Windows.Controls.Panel.SetZIndex(badge,selected?2:1);
            badge.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            double w=badge.DesiredSize.Width,h=badge.DesiredSize.Height;
            double d=radius*(i%2==0?.84:index==Profile.PlayerOnly&&p.SquareCompass?.84*Math.Sqrt(2):.95);
            if(selected&&radius>=74){
                double arrowDistance=d-h*.5-(diagonal?25:14);
                if(arrowDistance>24){
                    bearing.Angle=i*45;
                    Canvas.SetLeft(pointer,x+Math.Sin(i*Math.PI/4)*arrowDistance-14);
                    Canvas.SetTop(pointer,y-Math.Cos(i*Math.PI/4)*arrowDistance-8);
                    pointer.Visibility=Visibility.Visible;
                }
            }
            Canvas.SetLeft(badge,Math.Clamp(x+Math.Sin(i*Math.PI/4)*d-w/2,0,Width-w));
            Canvas.SetTop(badge,Math.Clamp(y-Math.Cos(i*Math.PI/4)*d-h/2,0,Height-h));
        }
        var rect=MapLayout.Bounds(index,circle,screen,p.MapPosition,p.MapSize??s.Size);
        Map.Width=Map.Height=rect.Width;
        MapLayout.SetClip(Map,index==Profile.PlayerOnly&&p.RoundInset,rect.Width);
        Canvas.SetLeft(Map,rect.X);Canvas.SetTop(Map,rect.Y);
        Map.Visibility=p.Map&&active&&!fight&&preview==null?Visibility.Visible:Visibility.Hidden;
        if(!s.ShowHints)direction=null;
        line.Text=direction==null?"":(direction.Index>=0?Directions.Arrows[direction.Index]+"  ":"")+direction.Label;
        line.FontSize=Math.Max(30,p.DirectionSize+8);
        sequence.Text=steps;
        sequence.FontSize=Math.Clamp(p.DirectionSize+2,22,36);
        sequence.Visibility=steps.Length>0?Visibility.Visible:Visibility.Collapsed;
        caption.FontSize=s.CaptionSize;caption.Text=text;hint.MaxWidth=Width*.7;
        hint.Visibility=!fight&&(line.Text.Length+steps.Length+text.Length)>0?Visibility.Visible:Visibility.Hidden;
        caption.Visibility=text.Length>0?Visibility.Visible:Visibility.Collapsed;
        line.Visibility=direction!=null?Visibility.Visible:Visibility.Collapsed;
        hint.Measure(new Size(Width*.7,Height));
        Canvas.SetLeft(hint,(Width-hint.DesiredSize.Width)/2);
        Canvas.SetTop(hint,Math.Max(0,Height*.8-hint.DesiredSize.Height));
    }
}
partial class Calibrate:Window {
    readonly Canvas canvas=new();
    readonly Rectangle box=new(){Stroke=UI.Br(UI.Mint),StrokeThickness=2,Fill=UI.Br("#333CD6C0")};
    Point start;
    readonly Border choices;
    public double[]? Selection;
    public bool EntireGuide {get;private set;}
    public bool Round {get;private set;}
    public Calibrate(BitmapSource? shot,bool square=false,bool round=false){
        Title="框选视频小地图";WindowStyle=WindowStyle.None;Topmost=true;ResizeMode=ResizeMode.NoResize;
        if(shot==null){
            AllowsTransparency=true;Background=UI.Br("#50000000");Left=0;Top=0;Width=SystemParameters.PrimaryScreenWidth;Height=SystemParameters.PrimaryScreenHeight;
        }else{
            Width=Math.Min(Math.Min(1130,SystemParameters.WorkArea.Width*.85),SystemParameters.WorkArea.Height*.86*shot.PixelWidth/shot.PixelHeight);
            Height=Width*shot.PixelHeight/shot.PixelWidth;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Background=new ImageBrush(shot){Stretch=Stretch.Fill};
        }
        Content=canvas;canvas.Children.Add(box);Cursor=Cursors.Cross;
        var tip=UI.Txt(shot!=null?"  框住小地图外沿，松开后选择保存范围  ·  Esc 取消  ":"  拖动框选小地图的外接矩形  ·  松开保存  ·  Esc 取消  ",16,UI.Mint,true);
        tip.Background=UI.Br("#152331");Canvas.SetLeft(tip,Width/2-190);Canvas.SetTop(tip,Height-70);canvas.Children.Add(tip);
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        void Save(bool entire){EntireGuide=entire;DialogResult=true;}
        var whole=UI.Btn("整套攻略",()=>Save(true),true);
        whole.Margin=new(6,0,6,0);
        whole.ToolTip="应用到同一游戏、同一 BV 的所有分 P，保留其他 P 的单独校准";
        Round=round;
        var actions=UI.H(UI.Txt("  保存到    ",14,UI.Mint,true),UI.Btn("仅本 P",()=>Save(false)),whole,UI.Btn("取消",Close));
        if(square){
            string Label()=>Round?"切换方形":"切换圆形";
            var shape=UI.Btn(Label(),()=>{});
            shape.Click+=(_,_)=>{
                Round=!Round;shape.Content=Label();
                box.RadiusX=box.RadiusY=Round?box.Width/2:0;
            };
            actions.Children.Insert(0,shape);
        }
        choices=UI.Tile(actions,6,UI.PanelColor,8);
        choices.Visibility=Visibility.Collapsed;
        canvas.Children.Add(choices);
        MouseLeftButtonDown+=(_,e)=>{
            choices.Visibility=tip.Visibility=Visibility.Collapsed;
            box.Width=box.Height=0;start=e.GetPosition(canvas);CaptureMouse();
        };
        MouseMove+=(_,e)=>{
            if(!IsMouseCaptured)return;
            var pt=e.GetPosition(canvas);var rect=new Rect(start,new Point(Math.Clamp(pt.X,0,ActualWidth),Math.Clamp(pt.Y,0,ActualHeight)));
            if(square){
                double side=Math.Min(rect.Width,rect.Height);
                rect=new Rect(pt.X<start.X?start.X-side:start.X,pt.Y<start.Y?start.Y-side:start.Y,side,side);
                box.RadiusX=box.RadiusY=Round?side/2:0;
            }
            Canvas.SetLeft(box,rect.X);Canvas.SetTop(box,rect.Y);box.Width=rect.Width;box.Height=rect.Height;
        };
        MouseLeftButtonUp+=(_,_)=>{
            if(!IsMouseCaptured)return;
            ReleaseMouseCapture();
            if(!(box.Width>14&&box.Height>14)){tip.Visibility=Visibility.Visible;return;}
            FinishSelection(shot!=null);
        };
    }
    void FinishSelection(bool video){
        double x=Canvas.GetLeft(box),y=Canvas.GetTop(box);
        Selection=!video?[(x+box.Width/2)/ActualWidth,(y+box.Height/2)/ActualHeight,box.Width/ActualWidth]:[x/ActualWidth,y/ActualHeight,box.Width/ActualWidth,box.Height/ActualHeight];
        if(!video){DialogResult=true;return;}
        choices.Visibility=Visibility.Visible;
        choices.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        Canvas.SetLeft(choices,(ActualWidth-choices.DesiredSize.Width)/2);
        Canvas.SetTop(choices,y+box.Height/2<ActualHeight/2?ActualHeight-choices.DesiredSize.Height-14:14);
    }
}