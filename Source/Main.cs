using static GuideRunner.UI;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace GuideRunner;
partial class Main:Window {
    readonly Settings s=Settings.Load();
    readonly StackPanel nav=new(),page=new();
    readonly ScrollViewer navScroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    readonly List<(Button button,Thickness padding)> navButtons=[];
    readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    readonly TextBlock accountIcon=Icon("\uE77B",Mint,16),localIcon=Icon("\uE73E",Mint,13);
    readonly TextBlock accountLabel=Txt(BiliSession.Label,14,White,true);
    readonly TextBlock status=Txt("",12,Soft);
    readonly bool demo;
    Player? player;
    int current=-1;
    public Main(bool demo=false){
        this.demo=demo;Title="伴途   ·   lumoway";Background=Br(Ink);Foreground=Br(White);
        FontFamily=new FontFamily("Microsoft YaHei UI");
        var work=SystemParameters.WorkArea;
        Width=Math.Min(1090,work.Width);MinWidth=Math.Min(895,work.Width);
        MaxHeight=work.Height;MinHeight=Math.Min(620,MaxHeight);Height=Math.Min(800,MaxHeight);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var side=rail;
        var brand=classicBrand=Brand(false);
        DockPanel.SetDock(brand,Dock.Top);side.Children.Add(brand);
        var account=accountButton=Btn(Row(H(accountIcon,accountLabel.Space(10)),Txt("›",18,Soft)),()=>{
            var dialog=new AccountWindow{Owner=this};
            dialog.ShowDialog();accountLabel.Text=BiliSession.Label;
        });
        account.ToolTip="使用 B 站官方二维码登录或管理本机登录状态";
        account.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        account.Background=Br("#263449");
        DockPanel.SetDock(account,Dock.Top);side.Children.Add(account.Space(12,0,12,12));
        appearance=Btn("",SwitchTheme);
        var foot=V(appearance,H(localIcon,Txt("本地运行  ·  v"+AppVersion,12,Soft).Space(9)).Space(13,8,0,0)).Space(12,6,12,12);
        DockPanel.SetDock(foot,Dock.Bottom);side.Children.Add(foot);
        navScroll.Content=nav;side.Children.Add(navScroll);
        navScroll.SizeChanged+=(_,e)=>{if(e.HeightChanged)FitSidebar();};
        var root=shell;DockPanel.SetDock(side,Dock.Left);root.Children.Add(side);
        scroll.Content=page;page.Margin=new(30,25,30,30);root.Children.Add(scroll);Content=root;
        Closing+=(_,_)=>{closingMain=true;player?.Close();s.Save();};
        ShowPage(-1);
    }
    public void ShowPage(int index){
        if(current!=index)undoStar=null;
        accountLabel.Text=BiliSession.Label;current=index;page.Children.Clear();nav.Children.Clear();navButtons.Clear();scroll.ScrollToTop();
        StyleWindow(index);
        void Nav(int id,string icon,string name){
            bool on=id==index,active=s.Active==id;
            if(wind){WindLink(id,icon,name,on,active);return;}
            var c=on?Mint:White;
            var row=Row(H(id>=0?Portrait(id,30):Icon(icon,on?Mint:Soft,16),NavLabel(id,name,c,on,Soft).Space(id>=0?8:12)),Txt(active?"●":"",11,Mint));
            var b=Btn(row,()=>{if(id==-5){gameFilter=-1;completedTab=false;OpenShelf();}else ShowPage(id);});b.Background=Br(on?"#203D43":PanelColor);b.Padding=id>=0?new(9,3,9,3):new(14,7,14,7);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.MouseEnter+=(_,_)=>b.Background=Br("#263747");
            b.MouseLeave+=(_,_)=>b.Background=Br(on?"#203D43":PanelColor);
            AddNavButton(b);
        }
        Nav(-1,"\uE80F","我的旅程");Nav(-5,"\uE734","视频收藏");Nav(-2,"\uE81C","探索记录");Nav(-3,"\uE713","通用设置");Nav(-4,"\uE765","快捷键");
        nav.Children.Add(wind ? WindDivider("游戏适配").Space(22,12,20,6) : Txt("游戏适配",12,Soft,true).Space(26,16,0,6));
        string[] glyphs=["\uE7AD","\uE735","\uE916","\uE80F","\uE7C1","\uE943","\uE8D4","\uE714"];
        for(int i=0;i<Settings.Games.Length;i++)Nav(i,glyphs[i],Settings.Games[i]);
        FitSidebar();
        if(index==Profile.PlayerOnly){
            var selectedLink=(FrameworkElement)nav.Children[nav.Children.Count-1];
            selectedLink.Loaded+=(_,_)=>selectedLink.BringIntoView();
        }
        status.Text="";status.TextWrapping=TextWrapping.Wrap;
        switch(index){case -1:Home();break;case -5:Library();break;case -2:History();break;case -3:General();break;case -4:Keys();break;default:Game(index);break;}
        if(index is -1 or -2 or -5)UndoRow();
        page.Children.Add(status.Space(0,12));
    }
    void AddNavButton(Button button){
        navButtons.Add((button,button.Padding));
        nav.Children.Add(button.Space(12,1,12,1));
    }
    void FitSidebar(){
        // Keep labels and portraits at their normal size on short desktops.
        if(navScroll.ActualHeight<=0||navButtons.Count==0)return;
        bool compact=rail.ActualHeight<650;
        classicBrand.Margin=windBrand.Margin=compact?new(19,5,0,5):new(19,16,0,15);
        accountButton.Margin=new(12,0,12,compact?3:12);
        nav.Measure(new Size(rail.Width,double.PositiveInfinity));
        double fixedHeight=nav.DesiredSize.Height-navButtons.Sum(x=>x.button.Padding.Top+x.button.Padding.Bottom);
        double padding=navButtons.Sum(x=>x.padding.Top+x.padding.Bottom);
        double scale=Math.Clamp((navScroll.ActualHeight-fixedHeight-2)/padding,0,1);
        navScroll.VerticalScrollBarVisibility=fixedHeight+2<=navScroll.ActualHeight?
            ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
        foreach(var (button,p) in navButtons)
            button.Padding=new(p.Left,p.Top*scale,p.Right,p.Bottom*scale);
    }
    static FrameworkElement NavLabel(int id,string name,string color,bool strong,string muted){
        var label=Txt(name,14,color,strong);
        if(id==Profile.PlayerOnly)return V(label,Txt("任意游戏 · 自由配置",11,muted));
        if(id>=0&&!Profile.Supported(id))return V(label,Txt("暂未适配",11,muted));
        return label;
    }
    void Head(string title,string hint,UIElement? action=null){
        if(wind){WindHead(title,hint,action);return;}
        page.Children.Add(Row(V(Txt(title,25,White,true),Txt(hint,13,Soft).Space(0,7)),action??new Border()).Space(0,0,0,21));
    }
    void Section(string text)=>page.Children.Add(wind?WindDivider(text,16,paper).Space(0,16,0,10):Txt(text,16,White,true).Space(0,18,0,12));
    void Item(string title,string hint,UIElement control,StackPanel? group=null){
        if(endfield&&paper)FieldSetting(control);
        var desc=Txt(hint,12,paper?FadedInk:Soft).Space(0,5,12);desc.TextWrapping=TextWrapping.Wrap;
        var row=Row(V(Txt(title,14,paper?Pen:wind?Ivory:White,true),desc),control);
        (group??page).Children.Add((paper?PaperTile(row):wind?WindTile(row):Tile(row,16)).Space(0,0,0,6));
    }
    void Save(){player?.ApplySettings();s.Save();status.Text="已在本机保存更改";}
    void Flag(string name,string desc,bool v,Action<bool> set,StackPanel? group=null)=>Item(name,desc,Toggle(v,b=>{set(b);Save();}),group);
    void Scale(string name,string desc,double value,double min,double max,double step,string unit,Action<double> set,StackPanel? group=null){
        string F(double x)=>x.ToString("0.##")+unit;
        var label=Txt(F(value),13,paper?Teal:Mint,true);label.Width=65;label.TextAlignment=TextAlignment.Right;
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=true,Width=140,VerticalAlignment=VerticalAlignment.Center};
        slider.ValueChanged+=(_,e)=>{label.Text=F(e.NewValue);set(e.NewValue);player?.ApplySettings();};
        slider.LostMouseCapture+=(_,_)=>Save();
        Item(name,desc,H(slider,label),group);
    }
    void Home(){
        if(wind){WindHome();return;}
        string game=Settings.Games[s.Active];
        Head("我的旅程","接着上次的路线走，也可以换个地方逛逛。",Btn(H(Icon("\uE8AB",Mint,14),Txt(game,14,White,true).Space(9)),()=>ShowPage(s.Active)));
        var hero=new Grid{Height=190,ClipToBounds=true};
        var scene=new Canvas{Width=800,Height=190};
        void Shape(string data,string color){
            scene.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=Br(color)});
        }
        scene.Children.Add(new Rectangle{Width=800,Height=190,Fill=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#203448"),(Color)ColorConverter.ConvertFromString("#38777B"),0)});
        scene.Children.Add(new Ellipse{Width=110,Height=110,Fill=Br("#F5DCA1")}.Space(561,25));
        Shape("M240,190 L397,115 439,127 538,56 592,110 635,86 733,22 800,54 800,190Z","#638E92");
        Shape("M490,91 L538,56 576,94 537,76 520,88 515,82Z M681,56 L733,22 789,49 741,39 722,47 712,44Z","#BCD6CC");
        Shape("M260,190 L460,104 531,128 625,84 666,100 763,66 800,98 800,190Z","#2D626D");
        Shape("M150,190 Q410,95 565,148 L660,125 701,135 800,86 800,190Z","#1D4356");
        Shape("M410,190 Q535,138 663,161 L800,121 800,190Z","#132D41");
        for(int i=0;i<14;i++){
            double x=684+i*10,y=159-(x-680)*.26,h=10+i%5*7;
            Shape(FormattableString.Invariant($"M{x-6},{y} L{x},{y-h} {x+6},{y}Z"),"#132D41");
        }
        scene.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M410,192 Q450,160 533,164 C696,164 535,124 671,108"),Stroke=Br("#FFE2A6"),StrokeThickness=2,StrokeDashArray=new(){3,4}});
        scene.Children.Add(new Ellipse{Width=13,Height=13,Stroke=Br("#FFDA92"),StrokeThickness=3,Fill=Br(PanelColor)}.Space(665,101));
        scene.Children.Add(new Rectangle{Width=535,Height=190,Fill=new LinearGradientBrush(new GradientStopCollection{new(Br("#1C3045").Color,0),new(Br("#1C3045").Color,.47),new(Br("#001C3045").Color,1)},0)});
        hero.Children.Add(new Viewbox{Child=scene,Stretch=Stretch.Fill});
        var latest=Recent();
        if(latest.FirstOrDefault() is {} last)hero.Children.Add(V(Txt(game,15,Mint,true),HomeTitle(last).Space(0,8),Txt($"上次探索  P{last.Part}   ·   {Clock(last.Time)}").Space(0,6),HomeActions(last,Btn("继续探索",()=>Start(last.Id),true)).Space(0,14)).Space(25,25));
        else hero.Children.Add(V(Txt("lumoway     /     "+game,12,Mint,true),Txt("今天想去哪儿？",26,White,true).Space(0,10),Txt("收藏喜欢的路线，随时回来接着玩",13,"#CDDAE8").Space(0,9),
            Btn("去我的收藏   ›",()=>{gameFilter=-1;completedTab=false;OpenShelf();}).Space(0,16)).Space(25,21));
        ((StackPanel)hero.Children[1]).HorizontalAlignment=HorizontalAlignment.Left;
        hero.SizeChanged+=(_,_)=>hero.Clip=new RectangleGeometry(new Rect(hero.RenderSize),15,15);
        page.Children.Add(WelcomeCard(hero));
        Section("打开 B 站攻略");
        var url=GuideInput();
        if(latest.Length!=1)page.Children.Add(Row(Txt("最近的冒险",16,White,true),Small("全部记录 ›",()=>ShowPage(-2))).Space(0,16,0,10));
        if(latest.Length==0){
            if(s.Active==0)Item("至冬 7.2  ·  一条龙全收集","影月月    ·    P3 晶树溶洞已预设地图范围",H(Btn("从 P1 开始",()=>Start("BV1PyxQ6sEbH?p=1",0)),Btn("前往 P3",()=>Start("BV1PyxQ6sEbH?p=3"),true).Space(8)));
            else Item("这段旅程还没开始","打开一条视频后，播放进度会按当前游戏保存。",Btn("输入链接",()=>url.Focus()));
        }else foreach(var g in latest.Skip(1))page.Children.Add(Adventure(g));
        CommonKeys();
    }
    string pendingGuide="";
    TextBox GuideInput(){
        var url=Field("");url.ToolTip="输入 BV 号，或含分 P 的完整 B 站视频链接";
        var hint=Txt("粘贴分享文字、视频链接或 BV 号",13,Soft).Space(13);hint.IsHitTestVisible=false;
        var input=new Grid();input.Children.Add(url);input.Children.Add(hint);
        var details=V();
        int rev=0;string? resolved=null;Series? lookup=null;
        var open=Btn("开始探索",Open,true);
        void Launch(string id,bool restart=false){
            if(lookup!=null&&lookup.Parts.Count>0&&!s.Library.Any(a=>a.Game==lookup.Game&&a.Bv==lookup.Bv))s.Library.Add(lookup);
            pendingGuide="";Start(id,restart?0:null);
        }
        async void Identify(){
            var token=++rev;var game=s.Active;var text=url.Text;
            details.Children.Clear();lookup=null;resolved=Guide.FromShare(text);open.Content="开始探索";
            if(text.Length==0)return;
            if(resolved==null){
                var link=Regex.Match(text,@"https?://b23\.tv/[a-zA-Z0-9]+");
                if(!link.Success)return;
                details.Children.Add(Txt("正在识别分享链接…",12,paper?FadedInk:Soft));
                var id=await Series.ResolveShare(link.Value);
                if(token!=rev||game!=s.Active||current!=-1)return;
                details.Children.Clear();resolved=id;
                if(id==null){details.Children.Add(Txt("短链接无法识别，请粘贴完整视频链接或 BV 号。",13,paper?Pen:White));return;}
            }
            var part=new Guide{Game=game,Id=resolved!};
            var old=s.Guides.FirstOrDefault(g=>g.Game==game&&g.Bv==part.Bv);
            var a=lookup=s.Library.FirstOrDefault(x=>x.Matches(part))??new Series{Game=game,Bv=part.Bv,StartPart=part.Part};
            var label=Txt("",13,paper?Pen:White);details.Children.Add(label.Space(0,8));
            void Summary(){
                label.Text=(a.Title.Length>0?a.Title:part.Bv)+(a.Author==""?"":"  ·  "+a.Author)+$"  ·  P{part.Part}"+(a.Parts.Count>0?$" / {a.Parts.Count}":"")+(a.Star?"  ·  ★ 已收藏":"");
                label.ToolTip=label.Text;label.TextWrapping=TextWrapping.Wrap;
            }
            Summary();
            if(old!=null){
                open.Content="从当前链接开始";
                details.Children.Add(Row(Txt($"上次停在 P{old.Part} · {Clock(old.Time)}",13,paper?Pen:White),Small("继续上次进度",()=>Launch(old.Id),true)).Space(0,6));
            }
            if(a.Parts.Count==0||a.Author==""){
                await Task.Delay(320);
                if(token==rev&&current==-1&&game==s.Active&&await a.Refresh()&&token==rev)Summary();
            }
        }
        url.TextChanged+=(_,_)=>{pendingGuide=url.Text;hint.Visibility=url.Text.Length>0?Visibility.Hidden:Visibility.Visible;Identify();};
        void Open(){
            if(resolved==null){status.Text="请粘贴 B 站分享链接或 BV 号，等待识别完成。";url.ToolTip=status.Text;url.BorderBrush=Br("#E79482");status.BringIntoView();return;}
            Launch(resolved,true);
        }
        url.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Open();};
        if(wind){
            url.Foreground=Br(Pen);url.CaretBrush=Br(Teal);hint.Foreground=Br(FadedInk);
            url.Background=Brushes.Transparent;url.BorderThickness=new(0);
            input.Children.Insert(0,Icon("\uE71B",Teal,17).Space(14));
            url.Padding=new(41,9,12,9);hint.Margin=new(42,0,0,0);
            var box=new Border{Background=Br(skin.Field),BorderThickness=new(1),BorderBrush=Br(themeId!=0?skin.Line:"#C5B89E"),CornerRadius=new(endfield?2:9),Child=input};
            url.GotKeyboardFocus+=(_,_)=>box.BorderBrush=Br(Teal);
            url.LostKeyboardFocus+=(_,_)=>box.BorderBrush=Br(themeId!=0?skin.Line:"#C5B89E");
            url.TextChanged+=(_,_)=>{box.BorderBrush=Br(Teal);status.Text="";url.ToolTip="粘贴 BV 号或完整 B 站链接，按回车打开";};
            url.ToolTip="粘贴 BV 号或完整 B 站链接，按回车打开";
            open.Background=Br(skin.Rail);open.Foreground=Br(Ivory);page.Children.Add(Row(box.Space(0,0,10),open));
        }else page.Children.Add(Row(input.Space(0,0,10),open));
        page.Children.Add(details);url.Text=pendingGuide;
        return url;
    }
    public static string Clock(double t)=>TimeSpan.FromSeconds(t).ToString(t>=3600?@"hh\:mm\:ss":@"mm\:ss");
    static string AppVersion=>ReleaseFeed.DisplayVersion(ReleaseFeed.Current);
    const string Releases="https://github.com/SSS19898684/Lumoway/releases/latest";
    void OpenReleases(){
        try{Process.Start(new ProcessStartInfo(Releases){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){
            MessageBox.Show(this,"请在浏览器打开以下地址查看新版\n"+Releases,"伴途 · lumoway");
        }
    }
    Button BindingButton(int cmd){
        Button? b=null;
        bool waiting=false;
        void Stop(){
            waiting=false;b!.Content=s.Bindings[cmd].ToString();b.Background=Br("#2C394F");b.Foreground=Br(White);
        }
        b=Btn(s.Bindings[cmd].ToString(),()=>{
            if(waiting){Stop();return;}
            waiting=true;b!.Focus();b.Content="请按新快捷键…";b.Background=Br(Mint);b.Foreground=Br(Ink);
        });
        b.MinWidth=130;b.LostKeyboardFocus+=(_,_)=>Stop();
        b.PreviewKeyDown+=(_,e)=>{
            if(!waiting)return;
            Key code=e.Key switch{Key.System=>e.SystemKey,Key.ImeProcessed=>e.ImeProcessedKey,_=>e.Key};
            if(code==Key.Tab)return;
            e.Handled=true;
            if(e.IsRepeat||code is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift)return;
            if(code==Key.Escape){Stop();return;}
            var incoming=new Shortcut(code,Keyboard.Modifiers);
            int other=Array.IndexOf(s.Bindings,incoming);
            string? error=null;
            if(!incoming.Supported())error="请使用 Alt 或 Ctrl 搭配字母、数字或 · 键，也可用功能键。";
            else if(other>=0&&other!=cmd)error="已用于「"+Shortcut.Title(other,s.Step)+"」，请换一组。";
            else if(other!=cmd&&!incoming.CanRegister(new System.Windows.Interop.WindowInteropHelper(this).Handle))error="系统或其他程序已占用，请换一组。";
            if(error!=null){
                b!.Content=error;b.Background=Br("#56363D");b.Foreground=Br("#FFDDDC");return;
            }
            s.Bindings[cmd]=incoming;Stop();Save();
        };
        return b;
    }
    void General(){
        Head("通用设置","对全部游戏生效。设置会保存在本机。",H(Btn("发布页  ↗",OpenReleases),UpdateActions().Space(8)));
        Item("智能暂停快捷键","临时关闭战斗、菜单和剧情的自动暂停与淡出，再按恢复本游戏设置。点击右侧改键。",BindingButton(Shortcut.SmartPause));
        Section("语音与提示");
        Flag("本地方向识别","只分析网页播放器的音轨，不使用麦克风。",s.Speech,x=>s.Speech=x);
        var promptOptions=new StackPanel{Margin=new(20,0,0,0)};
        void ShowOptions(bool on){
            s.CenterPrompts=on;
            promptOptions.Visibility=on?Visibility.Visible:Visibility.Collapsed;
        }
        Flag("屏幕中央提示","关闭后保留子项设置，小地图方向仍会高亮。",s.CenterPrompts,ShowOptions);
        ShowOptions(s.CenterPrompts);page.Children.Add(promptOptions);
        Flag("攻略语音字幕","显示伴途听写的攻略旁白。",s.Captions,x=>s.Captions=x,promptOptions);
        Flag("方向箭头与转向提醒","显示屏幕中央的方向与转向。",s.Hints,x=>s.Hints=x,promptOptions);
        Flag("连续任务提示","显示攻略中的连续步骤。",s.Steps??s.Hints,x=>s.Steps=x,promptOptions);
        Flag("分 P 结束提醒","片尾前 5 秒显示倒计时。",s.EndingNotice,x=>s.EndingNotice=x,promptOptions);
        Scale("字幕字号","调整屏幕上攻略旁白的字号。",s.CaptionSize,16,34,1," px",x=>s.CaptionSize=x,promptOptions);
        Scale("提示停留","方向与连续步骤提示共用此时长。",s.Seconds,1,10,.5," 秒",x=>s.Seconds=x,promptOptions);
        Section("画中画与播放");
        Flag("打开视频时暂停","每次开始探索或续看时等待手动播放。开始后，自动切换分 P 时连续播放。",s.PauseOnOpen,x=>s.PauseOnOpen=x);
        Flag("智能变速","识别到方向指令后临时降到 0.8 倍，提示结束后还原。",s.Slow,x=>s.Slow=x);
        Scale("默认播放速度","同时调整当前视频的播放速度。",s.Rate,.5,2,.25," ×",x=>s.Rate=x);
        Scale("画面不透明度","仅对画中画生效。",s.Opacity*100,25,100,5," %",x=>s.Opacity=x/100);
        Scale("视频小地图大小","按主屏幕缩放比例显示。单独调整过大小的游戏优先使用自己的设置。",s.Size,100,340,4," px",x=>s.Size=x);
        Item("参考图","按 "+s.Bindings[7]+" 保存当前攻略画面。只截取视频，不截取桌面。",Btn("打开参考图",()=>{
            var dir=Directory.CreateDirectory(System.IO.Path.Combine(Settings.Root,"References"));
            Process.Start("explorer.exe",dir.FullName);
        }));
        Item("本地数据","仅分享程序文件，勿分享含登录信息的 Data 目录。",Btn("打开目录",()=>Process.Start("explorer.exe",Settings.Root)));
    }
    void Keys(){
        Head("快捷键","点右侧按键后，按下想用的组合。Esc 取消。",Btn("恢复默认按键",()=>{
            s.Bindings=Shortcut.Defaults();s.MouseBack=s.MouseForward=-1;Save();ShowPage(-4);
        }));
        var note=Txt("播放器打开时生效。可用 Alt 或 Ctrl 搭配字母、数字或 · 键（数字 1 左侧），也能单独用 F1 至 F12。",12,Soft);
        note.TextWrapping=TextWrapping.Wrap;
        page.Children.Add(note.Space(0,0,0,14));
        void Bind(int cmd){
            var b=BindingButton(cmd);
            var title=cmd switch{Shortcut.Back=>"快退",Shortcut.Forward=>"快进",_=>Shortcut.Title(cmd,s.Step)};
            var line=Row(Txt(title,14,White,true),b);
            page.Children.Add(Tile(line,9).Space(0,0,0,5));
        }
        foreach(int cmd in Shortcut.Frequent)Bind(cmd);
        Bind(Shortcut.SmartPause);
        Scale("快退与快进时长","每按一次移动的秒数，保留当前播放或暂停状态。",s.Step,1,15,1," 秒",x=>s.Step=(int)x);
        Section("鼠标侧键");
        var tip=Txt("可选，仅在画中画开启且绑定的游戏位于前台时生效。游戏本身仍会收到侧键。",12,Soft);
        tip.TextWrapping=TextWrapping.Wrap;page.Children.Add(tip.Space(0,0,0,10));
        void Side(string title,int current,Action<int> set){
            int[] choices=[-1,Shortcut.Toggle,Shortcut.Back,Shortcut.Forward,Shortcut.Next,Shortcut.Repeat];
            string[] labels=["关闭","播放 / 暂停","快退","快进","下一 P","重听上一句"];
            int idx=Array.IndexOf(choices,current);
            Button? button=null;
            button=Btn(labels[idx]+"   ›",()=>{
                idx=(idx+1)%choices.Length;button!.Content=labels[idx]+"   ›";set(choices[idx]);Save();
            });button.MinWidth=130;
            page.Children.Add(Tile(Row(Txt(title),button),9).Space(0,0,0,5));
        }
        Side("侧键 1（后退） · 点击切换",s.MouseBack,x=>s.MouseBack=x);
        Side("侧键 2（前进） · 点击切换",s.MouseForward,x=>s.MouseForward=x);
        Section("其他操作");
        foreach(int cmd in new[]{Shortcut.Mark,Shortcut.Map,Shortcut.Pip,Shortcut.Through,Shortcut.Snapshot})Bind(cmd);
    }
    Overlay? preview;
    void PreviewHints(int game){
        preview?.Close();
        var demo=preview=new Overlay{Owner=this};
#if DEBUG
        if(this.demo){demo.Topmost=false;demo.Left=demo.Top=-5000;}
#endif
        var cycle=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        demo.Closed+=(_,_)=>{cycle.Stop();preview=null;};
        void Paint(string words)=>demo.Draw(s,Directions.Parse(words,s.Profiles[game].Fixed),s.ShowCaptions?words:"",true,false,game);
        Paint("看小地图左下角");demo.Show();
        int step=0;
        cycle.Tick+=(_,_)=>{
            if(++step==1)Paint("往小地图右边走");
            else demo.Close();
        };
        cycle.Start();
    }
    StackPanel Choice(string first,string second,bool selectedFirst,Action<bool> apply){
        var picker=H();
        picker.Children.Add(Btn(first,()=>Choose(true)));
        picker.Children.Add(Btn(second,()=>Choose(false)).Space(6));
        void Paint(Button b,bool selected){
            b.Background=Br(selected?Mint:"#2C394F");
            b.Foreground=Br(selected?Ink:White);
        }
        void Choose(bool value){
            Paint((Button)picker.Children[0],value);Paint((Button)picker.Children[1],!value);
            if(selectedFirst==value)return;
            if(endfield&&paper)FieldSetting(picker);
            selectedFirst=value;apply(value);Save();
        }
        Choose(selectedFirst);
        return picker;
    }
    bool ConfirmChange(string title,string message){
#if DEBUG
        if(captureLaunch)return acceptChange;
#endif
        return MessageBox.Show(this,message,title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    void Game(int i){
        var p=s.Profiles[i];
        bool generic=i==Profile.PlayerOnly,supported=Profile.Supported(i),silver=i==Profile.Silver,rail=i==Profile.Rail,zen=i==Profile.Zen;
        string name=Settings.Games[i];
        Head(name,generic?"适用于任意游戏，自由配置画中画、小地图和四向文字。\n支持全局播放快捷键，暂不支持游戏专属智能识别。":supported?$"探索与战斗  /  切回{name}并保持画中画开启":"暂未适配 · 可使用通用播放功能，暂不支持智能暂停",
            generic&&s.Active==i?Txt("已启用",14,Mint,true):Btn(s.Active==i?(supported?"停用适配":"停用此配置"):"启用此配置",()=>{
                bool enabling=s.Active!=i;
                if(generic&&!enabling)return;
                if(!FinishCurrent("切换游戏配置"))return;
                s.Active=enabling?i:Profile.PlayerOnly;
                s.Save();
                ShowPage(enabling?-1:i);
            },s.Active!=i));
        Visibility Visible(bool on)=>on?Visibility.Visible:Visibility.Collapsed;
        StackPanel Options(bool on)=>new(){Margin=new(16,0,0,0),Visibility=Visible(on)};
        void Refresh(){Save();Redraw();}
        Item("布局预览","无需播放视频，直接拖动或滚轮调整。",Btn("预览探索效果",()=>{
            preview?.Close();Hide();
            try{if(new LayoutEditor(s,i).ShowDialog()==true)Refresh();}
            finally{Show();}
        },true));
        var proc=Field(p.Process);proc.Width=silver?285:210;
        Action syncBinding=()=>{};
        if(generic){
            var label=Txt("",13,paper?Teal:Mint,true);
            label.MaxWidth=185;
            void Pick(){
                var dialog=new ProcessPicker{Owner=this};
                if(dialog.ShowDialog()==true){
                    proc.Text=p.Process=dialog.Selection;
                    Save();
                }
                syncBinding();
            }
            var change=Small("更换窗口",Pick);
            var enabled=Toggle(p.Process.Length>0,on=>{
                if(on){Pick();return;}
                proc.Text=p.Process="";
                syncBinding();Save();
            });
            enabled.ToolTip="开启后选择游戏窗口，关闭后解除绑定";
            syncBinding=()=>{
                bool bound=p.Process.Length>0;
                enabled.IsChecked=bound;
                change.Visibility=Visible(bound);
                label.Text=bound?string.Join(" / ",p.Process.Split('|').Select(n=>n+".exe")):"不限制窗口";
                label.ToolTip=label.Text;
            };
            syncBinding();
            Item("选择游戏窗口","仅在所选游戏位于前台时显示四向文字和放大的视频小地图。视频和全局快捷键不受影响。",
                H(label,change.Space(10),enabled.Space(14)));
        }
        Section("画中画");
        Scale("画中画宽度","拖动标题栏定位，滚轮或拖动右侧 ↔ 调大小。",p.Pip[2],300,850,10," px",x=>p.Pip[2]=x);
        var mode=new StackPanel{Margin=new(20,0,0,0),Visibility=p.Through==true?Visibility.Visible:Visibility.Collapsed};
        Flag("鼠标穿透","只对「"+name+"」生效。开启后鼠标可穿过画中画，按 "+s.Bindings[Shortcut.Through]+" 临时切换。",p.Through==true,on=>{
            p.Through=on;
            mode.Visibility=on?Visibility.Visible:Visibility.Collapsed;
        });
        Item("穿透方式","常驻时收起操作栏。仅游戏前台需要绑定进程，切出游戏后可操作小窗。",
            Choice("常驻","仅游戏前台",!p.ForegroundOnly,always=>p.ForegroundOnly=!always),mode);
        page.Children.Add(mode);

        Section("游戏小地图");
        var compass=Options(p.Compass);
        Flag("显示四向文字","识别到小地图方向时自动高亮，不受屏幕中央提示影响。",p.Compass,x=>{p.Compass=x;compass.Visibility=Visible(x);});
        Item("方向文字","与作者的说法保持一致。",Choice("东南西北","上下左右",p.Fixed,x=>p.Fixed=x),compass);
        Scale("文字大小","高亮方向会额外放大。",p.DirectionSize,18,34,1," px",x=>p.DirectionSize=x,compass);
        page.Children.Add(compass);
        if(generic)Item("游戏小地图形状","校准时也可切换。",Choice("圆形","方形",!p.SquareCompass,x=>p.SquareCompass=!x));
        var positions=H(Small("预览方向",()=>PreviewHints(i)),Small("恢复默认位置",()=>{p.Region=Profile.DefaultMap(i);Save();PreviewHints(i);}).Space(6),Small("校准位置",()=>{
            preview?.Close();Hide();
            try{
                var editor=new MapRing(p.Region,Desktop.Game(p.Process,out _),i,generic&&p.SquareCompass);
                if(editor.ShowDialog()==true){p.Region=editor.Selection!;if(generic)p.SquareCompass=editor.Square;Refresh();}
            }finally{Show();}
        },true).Space(6));
        Item("游戏小地图位置",zen?"街区和野外自动调整，手动校准后固定。":"拖动对齐，滚轮缩放，方向键微调。",positions);
        Section("视频小地图");
        var inset=Options(p.Map);
        Flag("放大视频小地图",generic?"在播放器中框选，可应用到本 P 或整套视频。":"自动识别位置。可在播放器中手动框选。",p.Map,x=>{p.Map=x;inset.Visibility=Visible(x);});
        if(generic)Item("视频小地图形状","圆形裁去四角，方形保留完整画面。",Choice("圆形","方形",p.RoundInset,x=>p.RoundInset=x),inset);
        Scale("视频小地图大小","仅对当前配置生效。",p.MapSize??s.Size,100,340,4," px",x=>p.MapSize=x,inset);
        Item("视频小地图位置","画中画右键菜单也可调整。",H(Small("拖动调整",()=>{
            preview?.Close();Hide();
            try{MapPlacement.Edit(s,i,Desktop.Game(p.Process,out _));Redraw();}
            finally{Show();}
        },true),Small("重置放大图",()=>{p.MapPosition=null;p.MapSize=null;Refresh();}).Space(6)),inset);
        page.Children.Add(inset);
        if(supported){
            Section("智能暂停");
            var detect=Options(p.Combat);
            Flag("战斗检测",rail?"识别回合制战斗和自动战斗。":i==Profile.Endfield?"能量淤积点防守时自动触发，滑索行进保持播放。":i==Profile.Promilia?"限时挑战中识别连击面板，野外结合攻击操作判断。":"仅在游戏前台检测，路过怪物不触发。",p.Combat,x=>{p.Combat=x;detect.Visibility=Visible(x);});
            var pause=Options(p.Pause);
            Flag("战斗自动暂停","手动恢复可忽略本场战斗。",p.Pause,x=>{p.Pause=x;pause.Visibility=Visible(x);},detect);
            var resume=Options(p.Resume);
            Flag("脱战自动恢复","只恢复伴途自动暂停的视频。",p.Resume,x=>{p.Resume=x;resume.Visibility=Visible(x);},pause);
            Scale("战斗结束后回退","恢复时回看几秒。",p.Rewind,0,10,.5," 秒",x=>p.Rewind=x,resume);
            pause.Children.Add(resume);detect.Children.Add(pause);
            var fade=Options(p.Fade);
            Flag("战斗时淡出画中画","同时隐藏地图和字幕。",p.Fade,x=>{p.Fade=x;fade.Visibility=Visible(x);},detect);
            Scale("战斗不透明度","调到 0% 可完全隐藏画中画。",p.Alpha*100,0,100,5," %",x=>p.Alpha=x/100,fade);
            detect.Children.Add(fade);
            Scale("恢复播放延迟","确认脱战所需的等待时间。",p.Delay,1,10,.5," 秒",x=>p.Delay=x,detect);
            page.Children.Add(detect);
            var followPanel=Options(p.PauseMenus);
            Flag("打开菜单时暂停","进入系统菜单时暂停并隐藏画中画和提示，回到探索后恢复。打开大地图时保持播放状态和透明度。",p.PauseMenus,x=>{p.PauseMenus=x;followPanel.Visibility=Visible(x);});
            Flag("跟随攻略操作时继续播放",zen?"攻略要求打开系统、编队或拍照时保持播放和清晰。需要开启本地方向识别。":"听到传送、调时间、进队伍或菜单等指令后，下一次菜单操作保持播放。需要开启本地方向识别。",p.FollowMenus,x=>p.FollowMenus=x,followPanel);
            page.Children.Add(followPanel);
            Flag("剧情自动暂停",i==Profile.Endfield?"剧情对话、选项和录音回放时暂停并隐藏画中画。只恢复伴途自动暂停的视频。":i==Profile.Promilia?"识别剧情播放按钮和跳过确认框。只恢复伴途自动暂停的视频。":zen?"识别场景对话和分屏剧情的对话框。只恢复伴途自动暂停的视频。":rail?"识别剧情工具栏和对话区域。跑图时的路人气泡不会触发暂停。":silver?"检测右上角剧情快进控件。只恢复伴途自动暂停的视频。":"通过左上角对话工具栏识别。只恢复伴途自动暂停的视频。",p.PauseDialogue,x=>p.PauseDialogue=x);

        }
        var advanced=Options(false);
        Button? expand=null;
        expand=Btn("高级设置   ▾",()=>{
            bool show=advanced.Visibility!=Visibility.Visible;
            advanced.Visibility=Visible(show);expand!.Content=show?"高级设置   ▴":"高级设置   ▾";
        });
        page.Children.Add(expand.Space(0,14,0,8));
        if(!generic)proc.ToolTip="默认进程名："+Profile.GameProcesses(i);
        Item("绑定进程名",generic?"多个名称用 | 隔开，可带 .exe。留空时不限制前台游戏。":"通常无需修改。多个名称用 | 隔开，留空不检测。",H(proc,Btn("保存",()=>{
            p.Process=string.Join("|",proc.Text.Split('|',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
                .Select(name=>Regex.Replace(name,@"\.exe$","",RegexOptions.IgnoreCase)));
            proc.Text=p.Process;syncBinding();Save();
        }).Space(8)),advanced);

        Item("恢复默认设置","仅恢复当前配置，探索记录和收藏不变。",Btn("重置此配置",()=>{
            if(ConfirmChange("恢复默认设置","恢复「"+name+"」的默认设置？")){s.Profiles[i]=Profile.Defaults(i);Refresh();}
        }),advanced);
        page.Children.Add(advanced);
    }
    bool closingMain,replacingPlayer;
    bool FinishCurrent(string action){
        if(player==null)return true;
        if(!ConfirmChange(action,"要结束当前探索并"+action+"吗？当前进度会保留。"))return false;
        replacingPlayer=true;
        try{player.Close();}finally{replacingPlayer=false;}
        return player==null;
    }
    void Start(string id,double? start=null,int? game=null){
        if(player!=null&&player.IsCurrent(id,game??s.Active)&&start==null){
            player.BringBack();return;
        }
        if(!FinishCurrent("打开所选视频"))return;
        if(game is int index&&index!=s.Active){s.Active=index;s.Save();ShowPage(-1);}
#if DEBUG
        if(captureLaunch){launch=(s.Active,id,start);return;}
#endif
        preview?.Close();
        player=new Player(s,id,start,demo);
        player.SettingsChanged+=index=>{if(current==index)Redraw();};
#if DEBUG
        if(demo){
            player.WindowStartupLocation=WindowStartupLocation.Manual;
            player.Left=player.Top=-5000;player.ShowInTaskbar=false;player.ShowActivated=false;
        }
#endif
        player.Closed+=(_,_)=>{
            var last=player;player=null;
            if(closingMain||replacingPlayer||Application.Current.Dispatcher.HasShutdownStarted)return;
            if(last.ReturnRecord!=null)Browse(last.ReturnRecord,last.ReturnMarks?2:0);
            else if(!last.ReturnHome&&current==-5){completedTab=selected?.Complete??completedTab;ShowPage(-5);}
            else ShowPage(-1);
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Activate();
        };
        player.Show();
    }
}
