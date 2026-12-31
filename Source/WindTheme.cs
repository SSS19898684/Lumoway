using static GuideRunner.UI;
using System.Windows.Shapes;
using ShapePath=System.Windows.Shapes.Path;

namespace GuideRunner;
partial class Main {
    const string Gold="#F7D99F", Ivory="#FFF6DF", Night="#14243C", Sea="#8DE5D8";
    readonly DockPanel rail=new(){Width=207}, shell=new();
    readonly StackPanel classicBrand;
    readonly StackPanel windBrand=Brand(true);
    readonly Button accountButton,appearance;
    bool wind;
    static LinearGradientBrush Wash(string a,string b,double angle=0)=>new(Br(a).Color,Br(b).Color,angle);
    static ShapePath Star(int size,string color)=>new(){
        Data=Geometry.Parse("M12,0 Q14,10 24,12 Q14,14 12,24 Q10,14 0,12 Q10,10 12,0 Z"),
        Stretch=Stretch.Fill,Fill=Br(color),Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center
    };
    Grid WindDivider(string name,int size=12,bool light=false){
        if(endfield)return FieldDivider(name,size,light);
        var label=H(Motif(size,light?Bronze:skin.Accent),Txt(name,size,light?Pen:size==12?skin.Accent:Ivory,true).Space(8));
        var rule=new Border{Background=darkJourney?Wash(skin.Line,skin.RailButton):lightVariant?Wash(skin.Line,"#00"+skin.Line[1..]):light?Wash("#AE915F","#50AF996E"):Wash("#78D9BD8B","#18D9BD8B"),Height=1,VerticalAlignment=VerticalAlignment.Center};
        var row=new DockPanel();DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);
        row.Children.Add(rule.Space(12,0,4));
        return Row(row,Motif(7,light?Bronze:"#96"+skin.Accent[1..]));
    }
    static Border WindTile(UIElement child)=>new(){
        Child=child,CornerRadius=new(10),BorderThickness=new(1),BorderBrush=Br("#34465C"),
        Padding=new(16,12,16,12),Background=Wash("#22354C","#1A293E")
    };
    Button SunButton(object label,Action click){
        var b=Btn(label,click);b.Foreground=Br(Night);b.FontWeight=FontWeights.Bold;
        b.Background=Wash(skin.ButtonStart,skin.ButtonEnd,90);b.Padding=new(18,9,18,9);return b;
    }
    void SwitchTheme(){
        s.GameThemes=!s.GameThemes;s.Save();ShowPage(current);
    }
    void StyleWindow(int tab){
        // A game page previews its own theme without switching the playback profile.
        int id=tab<0?s.Active:tab;
        bool supported=id>=0&&id<journeys.Length;
        themeId=supported?id:0;
        wind=s.GameThemes&&supported;
        appearance.Visibility=supported?Visibility.Visible:Visibility.Collapsed;
        appearance.Content=H(Motif(15,wind?skin.Accent:Mint),Txt(wind?"切换经典外观":Settings.Games[id].Length>6?"启用游戏主题":$"启用{Settings.Games[id]}主题",13,wind?Ivory:White).Space(9));
        appearance.ToolTip=wind?"换回原来的深色界面，保留进度和设置":$"使用{Settings.Games[id]}主题";
        appearance.Padding=new(8,6,8,6);
        appearance.Background=Br(wind?skin.RailButton:"#253448");
        appearance.Template=accountButton.Template=endfield?UI.FlatButton:UI.StandardButton;
        rail.Background=endfield?fieldRail.Value:wind?Wash(skin.Rail,skin.RailEnd,86):Br(PanelColor);
        status.Foreground=Br(paper?Pen:Soft);
        shell.Background=paper?Journal():wind&&themeId!=0?Wash(skin.Rail,skin.RailEnd,68):wind?Wash("#172D43","#0D172A",68):Br(Ink);
        accountButton.Background=Br(wind?skin.RailButton:"#263449");
        accountLabel.Foreground=Br(wind?Ivory:White);
        accountIcon.Foreground=localIcon.Foreground=Br(endfield?Signal:Mint);
        classicBrand.Visibility=wind?Visibility.Collapsed:Visibility.Visible;
        if(windBrand.Parent==null){DockPanel.SetDock(windBrand,Dock.Top);rail.Children.Insert(0,windBrand);}
        windBrand.Visibility=wind?Visibility.Visible:Visibility.Collapsed;
        page.MaxWidth=wind?1160:double.PositiveInfinity;
        page.Margin=wind?new(26,22,26,22):new(30,25,30,30);
    }
    void WindLink(int id,string glyph,string name,bool on,bool active){
        string color=on?Night:active?skin.Accent:"#E5EDF6";
        FrameworkElement icon=id>=0?Portrait(id,31):Icon(glyph,on?Night:active?skin.Accent:"#AFC7DC",16);
        var row=Row(H(icon,NavLabel(id,name,color,on||active,on?Night:"#C1DDEB").Space(id>=0?8:11)),
            active ? Motif(12,on?Night:skin.Accent) : new Border());
        var b=Btn(row,()=>{if(id==-5){gameFilter=-1;completedTab=false;OpenShelf();}else ShowPage(id);});
        b.Padding=id>=0?new(7,3,9,3):new(13,7,13,7);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        if(endfield)b.Template=UI.FlatButton;
        Brush fill=on?(themeId!=0?Wash(skin.ButtonEnd,skin.ButtonStart):Wash("#F9E7BE","#FFFAEB")):active?Br(themeId!=0?skin.RailButton:"#293F52"):Brushes.Transparent;
        b.Background=fill;
        if(!on){
            b.MouseEnter+=(_,_)=>b.Background=Br(lightVariant?skin.RailButton:darkJourney?skin.Line:"#324C65");
            b.MouseLeave+=(_,_)=>b.Background=fill;
        }
        nav.Children.Add(b.Space(12,1,12,1));
    }
    Border Panorama(UIElement content,bool home){
        // Use the landscape portion for narrow headers, and keep the eyes visible on wide screens.
        var banner=skin;
        var art=new ImageBrush(banner.Image){Stretch=Stretch.Fill};
        var frame=new Grid{Height=home?220:156,Background=art};
        // Cap vertical cropping on wide windows and fade the landscape into the text area.
        // Sela's diagonal blade spans the centre. Keep the whole swing and shade only the text.
        bool sword=themeId==6;
        var surface=frame;
        if(themeId>=2){
            frame.Background=Br(streetTheme?"#152039":skin.Veil);
            surface=new Grid{
                Background=art,HorizontalAlignment=HorizontalAlignment.Right,
                MaxWidth=frame.Height*3/(sword ? 1 : streetTheme ? .82 : .87),
                OpacityMask=new LinearGradientBrush(Colors.Transparent,Colors.White,new Point(0,0),new Point(.24,0))
            };
            RenderOptions.SetBitmapScalingMode(surface,BitmapScalingMode.HighQuality);
            frame.Children.Add(surface);
        }
        frame.SizeChanged+=(_,_)=>{
            var w=Math.Min(frame.ActualWidth,surface.MaxWidth);var h=frame.ActualHeight;
            if(w<=0||h<=0)return;
            if(surface!=frame)surface.Width=w;
            var ratio=(double)banner.Image.PixelWidth/banner.Image.PixelHeight;
            var height=Math.Min(1,ratio*h/w);
            var width=Math.Min(1,w/(ratio*h));
            art.Viewbox=new Rect((1-width)*(sword ? .25 : 1),Math.Clamp(banner.FocusY-height*.54,0,1-height),width,height);
        };
        var veil=new LinearGradientBrush(new GradientStopCollection{
            new(Br("#F1"+skin.Veil[1..]).Color,0),new(Br("#CF"+skin.Veil[1..]).Color,railTheme ? .23 : .29),
            new(Br("#00142842").Color,railTheme ? .49 : home ? .62 : .78),new(Br(home?"#00142842":"#65142842").Color,1)
        },0);
        if(themeId==Profile.PlayerOnly){
            // Keep the controls legible on narrow cards without dimming Xiaoju on the right.
            veil=new LinearGradientBrush(new GradientStopCollection{
                new(Br("#F5093D54").Color,0),new(Br("#D0093D54").Color,.35),
                new(Br("#95093D54").Color,.49),new(Br("#00093D54").Color,.68)
            },0);
        }else if(sword){
            veil=new LinearGradientBrush(Br("#E5111734").Color,Br("#00111734").Color,
                new Point(155,0),new Point(home?310:330,0)){MappingMode=BrushMappingMode.Absolute};
        }
        frame.Children.Add(new Border{Background=veil});
        frame.Children.Add(content);
        frame.Children.Add(new Border{BorderBrush=Br("#66"+skin.Accent[1..]),BorderThickness=new(1),CornerRadius=new(11),IsHitTestVisible=false}.Space(5,5,5,5));
        frame.SizeChanged+=(_,_)=>frame.Clip=new RectangleGeometry(new Rect(frame.RenderSize),14,14);
        return new Border{Child=frame,CornerRadius=new(15),BorderBrush=Br("#8E"+skin.Accent[1..]),BorderThickness=new(1)};
    }
    void WindHead(string title,string hint,UIElement? action){
        var label=V(H(Motif(17,paper?Bronze:skin.Accent),Txt(title,24,paper?Pen:Ivory,true).Space(9)),Txt(hint,13,paper?FadedInk:"#DBE7F3").Space(0,6,8));
        label.VerticalAlignment=VerticalAlignment.Center;
        if(action is FrameworkElement a)a.VerticalAlignment=VerticalAlignment.Center;
        var head=Row(label,action??new Border());
        if(current>=0){
            string game=Settings.Games[current];
            var name=endfield?H(Txt(game,28,Graphite,true)):H(Motif(20,skin.Accent),Txt(game,28,Ivory,true).Space(9));
            string message=!Profile.Supported(current)?hint:s.Active!=current?"预览中  ·  启用后直接进入「我的旅程」":
                endfield?"适配已启用  ·  切回游戏并开启画中画":$"适配已启用  ·  切回{game}并开启画中画";
            if(!Profile.Supported(current)&&s.Active==current)name.Children.Add(Txt("✓ 已启用",13,skin.Accent,true).Space(14));
            var intro=V(name,Txt(message,13,endfield?Pen:White).Space(0,6));
            intro.HorizontalAlignment=HorizontalAlignment.Left;intro.VerticalAlignment=VerticalAlignment.Center;
            if(action is Button enable){
                head.Children.Remove(enable);
                enable.HorizontalAlignment=HorizontalAlignment.Left;enable.Padding=new(17,7,17,7);
                enable.Background=Br(themeId!=0?skin.Accent:Ivory);enable.Foreground=Br(darkJourney?Night:Pen);
                if(endfield)FieldAction(enable,false);
                intro.Children.Add(enable.Space(0,13));
            }
            page.Children.Add((endfield?FieldBanner(intro,false):Panorama(intro.Space(26),false)).Space(0,0,0,12));
        }
        else page.Children.Add(head.Space(0,0,0,17));
    }
    void WindHome(){
        var latest=Recent();
        var last=latest.FirstOrDefault();
        int game=s.Active;
        var tagColor=endfield?Graphite:skin.Accent;
        var tag=Btn(H(Motif(13,tagColor),Txt(Settings.Games[game],13,tagColor,true).Space(7),Icon("\uE76C",tagColor,10).Space(8)),()=>ShowPage(game));
        tag.ToolTip=game==Profile.PlayerOnly?"打开百搭小窗设置":$"打开{Settings.Games[game]}适配设置";
        tag.Background=Brushes.Transparent;tag.Padding=new(0,4,4,4);
        tag.HorizontalAlignment=HorizontalAlignment.Left;
        var next=last==null?SunButton("去我的收藏    ›",()=>{gameFilter=game;completedTab=false;OpenShelf();}):
            SunButton(H(Icon("\uE768",endfield?Signal:Night,14),Txt("继续探索",14,endfield?"#FFFFFF":Night,true).Space(8)),()=>Start(last.Id));
        if(endfield)FieldAction(next,false);
        next.HorizontalAlignment=HorizontalAlignment.Left;
        var line=last==null?skin.Invitation:$"上次停在  P{last.Part}   ·   {Clock(last.Time)}";
        var words=V(tag,Txt($"{skin.PlayerName}，欢迎回来",last==null?31:24,endfield?Graphite:Ivory,true).Space(0,last==null?9:4));
        if(last!=null)words.Children.Add(HomeTitle(last).Space(0,4));
        words.Children.Add(Txt(line,13,endfield?FadedInk:"#E3EDF6").Space(0,5));
        words.Children.Add(last==null?next.Space(0,18):HomeActions(last,next).Space(0,10));
        words.VerticalAlignment=VerticalAlignment.Center;
        page.Children.Add(WelcomeCard(endfield?FieldBanner(words,true):Panorama(words.Space(30),true)));
        Section("打开 B 站攻略");var url=GuideInput();
        if(latest.Length==1){CommonKeys();return;}
        if(last==null&&game==0)Section("推荐路线");
        else{
            var more=Btn("全部记录  ›",()=>ShowPage(-2));
            more.Foreground=Br(Pen);more.Background=Brushes.Transparent;more.Padding=new(10,1,1,1);
            page.Children.Add(Row(WindDivider("最近的冒险",16,true),more).Space(0,16,0,10));
        }
        if(last==null&&game!=0){
            var hint=game==Profile.PlayerOnly?"打开任意游戏的攻略后，进度会保存在这里。":$"打开一条{Settings.Games[game]}攻略后，进度会保存在这里。";
            page.Children.Add(RouteCard("这段旅程还没开始",hint,InkButton("输入链接",()=>url.Focus())));
        }else if(last==null){
            page.Children.Add(RouteCard("至冬 7.2  ·  一条龙全收集","影月月   ·   P3 晶树溶洞已预设地图范围",
                H(InkButton("从 P1 开始",()=>Start("BV1PyxQ6sEbH?p=1",0)),SunButton("前往 P3",()=>Start("BV1PyxQ6sEbH?p=3")).Space(8))));
        }else foreach(var g in latest.Skip(1))page.Children.Add(Adventure(g));
        CommonKeys();
    }
    Border RouteCard(string title,string info,UIElement actions){
        var heading=Txt(title,15,Pen,true);heading.ToolTip=title;
        var details=V(heading,Txt(info,12,FadedInk).Space(0,5));
        var left=new DockPanel();
        var emblem=new Grid{Width=53,Height=41};
        emblem.Children.Add(new Border{CornerRadius=new(7),BorderThickness=new(1),BorderBrush=Br("#8C"+skin.Accent[1..]),Background=new ImageBrush(skin.Image){
            Viewbox=new Rect(.17,.18,.29,.67),Stretch=Stretch.UniformToFill}});
        emblem.Children.Add(new Border{CornerRadius=new(7),Background=Wash("#0017293C","#AA17293C",90)});
        emblem.Children.Add(Motif(15,skin.Accent));
        var glyph=emblem.Space(0,0,13);DockPanel.SetDock(glyph,Dock.Left);
        left.Children.Add(glyph);left.Children.Add(details);
        return PaperTile(Row(left.Space(0,0,10),actions)).Space(0,0,0,6);
    }
}
