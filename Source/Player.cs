using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using static GuideRunner.UI;
namespace GuideRunner;
partial class Player:Window {
    readonly Settings s;
    internal event Action<int>? SettingsChanged;
    Profile P=>s.Profiles[s.Active];
    bool Supported=>Profile.Supported(s.Active);
    bool FieldGame=>s.Active is Profile.Endfield or Profile.Promilia;
    bool Zen=>s.Active==Profile.Zen;
    bool Rail=>s.Active==Profile.Rail;
    bool Silver=>s.Active==Profile.Silver;
    readonly WebView2 web=new();
    readonly Overlay hud=new();
    readonly Fight fight=new();
    readonly PageTracker pages=new();
    readonly MapTransition mapTransition=new();
    readonly GuideFollow follow=new();
    readonly SystemPages pageProbe=new();
    bool pagePaused,enteringPage,worldMap,visualCombat;
    // Session override only. Keep game preferences intact across parts and PiP switches.
    bool smartPauseSuspended;
    bool MonitorAttacks=>Supported&&!Rail&&P.Combat&&!smartPauseSuspended;
    double nextPageScan;
    bool PageCovered=>pip&&endedAt==0&&pages.Hidden&&(detectorInFront||test);
    bool guarding,allowControls;
    double guardUntil;
    bool AutoPass=>guarding&&!allowControls;
    bool recovering,advanced;
    double endedAt,lastMotion,observedTime;
    bool PassMouse=>pip&&(PageCovered||fight.Active&&P.Fade&&P.Alpha==0||!recovering&&(through||AutoPass));
    void Recovery(bool show){
        if(recovering==show)return;
        recovering=show;

        resize.Visibility=show||grip.ActualWidth<360?Visibility.Collapsed:Visibility.Visible;
        Layer();
    }
    void ResetRecovery(){
        ShowSummary(false);endedAt=0;lastMotion=Now;observedTime=time;
        Recovery(false);
    }
    void CheckPlayback(double now,bool? pointerInside=null){
        if(endedAt>0){
            if(now-endedAt>.2&&PartCount()==guide.Part)ShowSummary(true);
            // Let the site advance between parts without flashing the toolbar.
            if(!recovering&&(now-endedAt>=3||PartCount()==guide.Part))Recovery(true);
            if(now-endedAt>=5&&!advanced&&!jumping&&ready&&!login&&guide.Part<PartCount()){
                advanced=true;
                Jump(guide.Part+1,true);
            }
            return;
        }
        if(Math.Abs(time-observedTime)>.25){
            observedTime=time;lastMotion=now;
            if(!paused)Recovery(false);
        }
        // A page may stop reporting video before the end event. Never infer completion
        // from inactivity. Reveal controls only on hover, outside game-driven pauses.
        if(!recovering&&PassMouse&&!PageCovered&&!byUs&&!pagePaused&&
            now-lastMotion>=8&&(pointerInside??Desktop.CursorInside(hwnd)))Recovery(true);
    }
    void GuardMouse(bool gameFocused,double now){
        // Don't change the video geometry on focus changes. A single lost frame
        // (e.g. a viewport resize) must not briefly turn the player into a mouse target.
        bool enabled=P is {Through:true,ForegroundOnly:true};
        if(gameFocused&&enabled)guardUntil=now+.30;
        guarding=pip&&enabled&&now<guardUntil;
        if(!guarding){guardUntil=0;allowControls=false;}
    }
    void ToggleThrough(){
        if(endedAt>0)return;
        if(recovering){
            through=true;ResetRecovery();return;
        }
        if(guarding){
            allowControls=through||AutoPass;
            through=false;
        }else through=!through;
        Layer();
    }
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(65)};
    readonly TextBlock info=Txt("正在准备播放器…",12,Soft),clock=Txt("00:00",13,Mint,true),mini=Txt("",11,Mint);
    readonly DockPanel root=new(){Background=Br(Ink)};
    readonly StackPanel topbar;
    readonly Grid footer;
    readonly Button favorite,finish,account;
    bool accountOpen,holdAfterLogin,hover;
    string? openingScript;
    string webEnding="";
    bool login;
    readonly Border grip;
    readonly Button closePip;
    readonly TextBlock resize;
    readonly Button captionButton,playButton,compactPlay;
    void ApplyCaptionLabel(){
        captionButton.IsEnabled=subtitleItem.IsEnabled=s.CenterPrompts;
        captionButton.Content=s.ShowCaptions?"字幕开":"字幕关";
        captionButton.Foreground=Br(s.ShowCaptions?Mint:Soft);
        captionButton.ToolTip=subtitleItem.ToolTip=(s.Captions?"关闭":"开启")+"攻略语音字幕，保留方向和连续步骤提示";
    }
    void FlipCaptions(){
        if(!s.CenterPrompts)return;
        s.Captions=!s.Captions;
        ApplyCaptionLabel();
        SettingsChanged?.Invoke(-3);
        if(!test)s.Save();
    }
    nint gameHandle;
    double previewUntil;
    bool pendingHit,enemy;
    readonly bool[] keys;
    readonly SideButtons sideButtons=new();
    readonly DispatcherTimer mouseTimer=new(){Interval=TimeSpan.FromMilliseconds(20)};
    bool gameInFront,detectorInFront;
    readonly List<double> sentences=[];
    readonly bool test;
    Voice? voice;
    Guide guide;
    bool pip,through,ready,paused=true,byUs,closed,started,reading,wasDown,slow;
    int buttons;
    double time,startTime,tipUntil,captionUntil,seekTo=-1,restoreRate,rate=1,lastSave,lastBar,resumeAt,back,previous=-1,noticeUntil,firstTick;
    string caption="",note="",speech="等待播放";
    Hint? direction;
    readonly HintFilter filter=new();
    readonly RouteReminders route=new();
    Rect desktopRect;
    nint hwnd;
    static double Now=>Environment.TickCount64/1000d;
    readonly FollowTime followTime;
    public Player(Settings settings,string id,double? seek=null,bool test=false){
        s=settings;keys=new bool[s.Bindings.Length];this.test=test;guide=Find(id);
        followTime=s.TimeFor(guide.Game);
        applied=ReadSettings();registered=[..s.Bindings];
        seekTo=seek??(guide.Time>0?guide.Time:-1);
        FontFamily=new FontFamily("Microsoft YaHei UI");
        Title="伴途   ·   攻略播放";Width=1110;Height=750;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        MaxHeight=SystemParameters.WorkArea.Height;Height=Math.Min(Height,MaxHeight);MinWidth=850;MinHeight=500;
        Background=Br(Ink);
        Button Control(int id,string text){
            var button=Btn(text,()=>Command(id),id==Shortcut.Pip);
            commandButtons.Add((button,id));
            button.ToolTip=Shortcut.Title(id,s.Step)+"    "+s.Bindings[id];
            button.Padding=new(11,9,11,9);return button;
        }
        playButton=Control(Shortcut.Toggle,"播放");
        compactPlay=Control(Shortcut.Toggle,"播放");
        topbar=H(Btn("‹  返回",Close),Control(Shortcut.Back,$"退 {s.Step} 秒").Space(8),playButton.Space(6),
            Control(Shortcut.Forward,$"进 {s.Step} 秒").Space(6),Control(Shortcut.Repeat,"重听上句").Space(6),Control(Shortcut.Mark,"添加标记").Space(6),
            Control(Shortcut.Next,"下一 P").Space(6),Btn("框选视频小地图",RequestCrop).Space(8),Control(Shortcut.Pip,"画中画").Space(8));
        topbar.Margin=new(12,10,12,10);
        favorite=Btn("收藏整套",AddFavorite);
        finish=Btn("标记本集完成",()=>{
            var a=s.SeriesFor(guide);
            a.SetDone(guide.Part,!a.Done.Contains(guide.Part));
            s.Save();UpdateFavorite();
            Notice(a.Done.Contains(guide.Part)?$"已完成 P{guide.Part}":$"已撤销 P{guide.Part} 的完成标记");
        });
        account=Btn(BiliSession.Label,Account);
        account.ToolTip="检查伴途内的 B 站登录状态或扫码登录";
        account.Padding=favorite.Padding=finish.Padding=new(11,5,11,5);
        captionButton=Btn("",FlipCaptions);
        captionButton.Padding=new(10,5,10,5);
        ApplyCaptionLabel();
        UpdateFavorite();
        footer=Row(info,H(captionButton.Space(0,0,8),account.Space(0,0,8),favorite,finish.Space(8),clock.Space(15)));footer.Margin=new(15,7,15,7);
        closePip=Btn("×",BackHome);closePip.ToolTip="关闭播放器，返回伴途";

        resize=Txt("↔",18,Mint,true).Space(5,0,1);
        resize.Cursor=Cursors.SizeWE;resize.ToolTip="左右拖动缩放 · 标题栏滚轮也能调节";
        double startX=0,startWidth=0;
        resize.MouseLeftButtonDown+=(_,e)=>{
            e.Handled=true;startWidth=Width;startX=e.GetPosition(this).X;resize.CaptureMouse();
        };
        resize.MouseMove+=(_,e)=>{
            if(resize.IsMouseCaptured)ResizePip(startWidth+e.GetPosition(this).X-startX);
        };
        resize.MouseLeftButtonUp+=(_,e)=>{if(resize.IsMouseCaptured)resize.ReleaseMouseCapture();};
        resize.LostMouseCapture+=(_,_)=>SaveSize();
        mini.ToolTip="拖动定位 · 滚轮缩放 · "+s.Bindings[6]+" 切换鼠标穿透";
        partsButton=Btn("P"+guide.Part,SelectPart);partsButton.ToolTip="选择分 P";
        moreButton=Btn("⋯",()=>grip!.ContextMenu!.IsOpen=true);moreButton.ToolTip="更多操作";
        nextButton=Control(Shortcut.Next,"下一P");
        cropButton=Btn("框选",RequestCrop);cropButton.ToolTip="框选视频小地图";
        var tools=H(Control(Shortcut.Back,"−"+s.Step),compactPlay,Control(Shortcut.Forward,"+"+s.Step),nextButton,cropButton,moreButton,Btn("返回",SwitchPip),resize,closePip);
        foreach(var b in tools.Children.OfType<Button>().Append(partsButton)){b.Padding=new(4,3,4,3);b.FontSize=12;b.Margin=new(2,0,0,0);}
        var handle=Row(mini.Space(5),tools);
        handle.ColumnDefinitions.Insert(0,new(){Width=GridLength.Auto});Grid.SetColumn(mini,1);Grid.SetColumn(tools,2);
        handle.Children.Add(partsButton);
        grip=Tile(handle,4,PanelColor,0);grip.Height=32;grip.Visibility=Visibility.Collapsed;
        grip.ContextMenu=new ContextMenu();MoreCommands(grip.ContextMenu);
        grip.SizeChanged+=(_,_)=>{
            cropButton.Visibility=grip.ActualWidth>=390?Visibility.Visible:Visibility.Collapsed;
            resize.Visibility=grip.ActualWidth>=360&&!recovering?Visibility.Visible:Visibility.Collapsed;
        };
        grip.PreviewMouseWheel+=(_,e)=>{if(!PassMouse){e.Handled=true;ResizePip(Width+Math.Sign(e.Delta)*30);SaveSize();}};
        grip.MouseLeftButtonDown+=(_,_)=>{if(!PassMouse){DragMove();SaveLocation();}};
        DockPanel.SetDock(grip,Dock.Top);DockPanel.SetDock(topbar,Dock.Top);DockPanel.SetDock(footer,Dock.Bottom);
        root.Children.Add(grip);root.Children.Add(topbar);root.Children.Add(footer);var body=new Grid();body.Children.Add(web);endingPanel.Visibility=Visibility.Collapsed;
        body.Children.Add(endingPanel);root.Children.Add(body);Content=root;
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(hwnd)?.AddHook(Hot);
            if(!test)for(int i=0;i<keys.Length;i++)keys[i]=s.Bindings[i].Register(hwnd,600+i);
        };
        Deactivated+=(_,_)=>{
            if(!test&&pip&&!closed&&!Desktop.Game(P.Process,out _).IsEmpty){
                GuardMouse(true,Now);Desktop.EnsureLayer(hwnd,PassMouse,TargetAlpha);
            }
        };
        Loaded+=async(_,_)=>await Init();
        timer.Tick+=(_,_)=>Tick();
        mouseTimer.Tick+=(_,_)=>{
            bool foreground=pip&&gameInFront&&Desktop.StillForeground(gameHandle);
            if(foreground&&detectorInFront&&!smartPauseSuspended&&P.PauseMenus){
                bool left=Desktop.Down(1);
                bool click=left&&!mapTransition.LeftDown&&!worldMap&&
                    Desktop.OverMinimap(s.Active,P,lastViewport,pageProbe.ZenOutdoor,VisualTreeHelper.GetDpi(this));
                mapTransition.Poll(Desktop.Down(77),left,click,Now);
            }
            bool enabled=foreground&&!pages.Hidden&&!enteringPage;
            if(MonitorAttacks&&enabled&&!worldMap&&!follow.Active&&detectorInFront&&previewUntil==0)PollAttacks();
            int mask=enabled?((s.MouseBack>=0&&Desktop.Down(5)?1:0)|(s.MouseForward>=0&&Desktop.Down(6)?2:0)):0;
            sideButtons.Poll(enabled,mask,s.MouseBack,s.MouseForward,Command);
        };
        Closed+=(_,_)=>{
            followTime.Track(false);
            closed=true;timer.Stop();mouseTimer.Stop();voice?.Dispose();hud.Close();
            for(int i=0;i<keys.Length;i++)if(keys[i])Desktop.UnregisterHotKey(hwnd,600+i);
            if(pip&&!test)SaveLocation();web.Dispose();if(!test)s.Save();
        };
    }
    void Account(){
        if(accountOpen||closed||pip)return;
        bool wasPaused=paused;
        string id=guide.Id;
        double position=started&&time>0?time:Math.Max(guide.Time,seekTo);
        accountOpen=true;
        try{
            if(!paused)Send(new{op="pause"});
            var dialog=new AccountWindow(test){Owner=this};
            dialog.ShowDialog();
            if(closed)return;
            account.Content=BiliSession.Label;
            if(dialog.Changed&&web.CoreWebView2!=null&&guide.Id==id){
                seekTo=position;holdAfterLogin=wasPaused&&openingScript==null;
                login=false;ready=started=false;firstTick=0;
                web.CoreWebView2.Navigate(guide.Link);
            }else if(!wasPaused&&!login&&guide.Id==id)Send(new{op="play"});
        }finally{accountOpen=false;}
    }
    void UpdateFavorite(){
        var a=s.Library.FirstOrDefault(item=>item.Matches(guide));
        favorite.Content=a?.Star==true?"★ 已收藏":"☆ 收藏整套";
        favorite.Foreground=Br(a?.Star==true?Mint:White);
        finish.Content=a?.Done.Contains(guide.Part)==true?$"P{guide.Part} 已完成 ✓":$"标记 P{guide.Part} 完成";
    }
    async void AddFavorite(){
        var a=s.SeriesFor(guide);
        if(a.Star){a.Star=false;s.Save();UpdateFavorite();Notice("已取消收藏 · 点击星标可恢复");return;}
        a.Star=true;a.StartPart=guide.Part;a.Touch();s.Save();UpdateFavorite();
        Notice("已收藏，正在获取目录…");
        var ok=await a.Refresh();
        if(!closed){s.Save();if(a.Star&&a.Matches(guide))Notice(ok?$"已收藏整套，共 {a.Parts.Count} P":"已收藏，可在分 P 管理中刷新目录");}
        else if(Application.Current?.Dispatcher.HasShutdownStarted==false)s.Save();
    }
    Guide Find(string id)=>s.Guides.FirstOrDefault(g=>g.Id==id&&g.Game==s.Active)??new Guide{
        Game=s.Active,Id=id,
        Crop=Guide.DefaultCrop(s.Active,id)
    };
    void Notice(string text,double seconds=4){note=text;noticeUntil=Now+seconds;info.Text=text;}
    async Task Init(){
#if DEBUG
        // The controls test opens and closes a player for each profile in one
        // dispatcher turn. WebView initialization is covered by the smoke run.
        if(test&&Environment.GetCommandLineArgs().Contains("--controls-test"))return;
#endif
        try{
            var env=await BiliSession.EnvironmentFor(test);
            if(closed)return;
            await web.EnsureCoreWebView2Async(env);
            if(closed)return;
            var core=web.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsZoomControlEnabled=true;
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(Guide.Parse(e.Uri) is string bv)core.Navigate("https://www.bilibili.com/video/"+bv);};
            core.NavigationStarting+=(_,e)=>{
                if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!(uri.Host=="www.bilibili.com"||uri.Host=="passport.bilibili.com"||test&&uri.Host=="guide.test")){
                    e.Cancel=true;Notice("已阻止非 B 站页面");return;
                }
                followTime.Track(false);
                InvalidateCrop();ResetRecovery();started=false;firstTick=0;ready=false;voice?.Reset();ClearHints();sentences.Clear();ResetPages();ResetFight();
            };
            core.DownloadStarting+=(_,e)=>e.Cancel=true;
            using var reader=new StreamReader(typeof(Player).Assembly.GetManifestResourceStream("GuideRunner.bridge.js")!);
            // Remove just the initial hold after the first real start. Later documents
            // then inherit normal site playback, even before NavigationCompleted.
            if(s.PauseOnOpen)openingScript=await core.AddScriptToExecuteOnDocumentCreatedAsync("if(self===top)window.__lumowayWait=true;");
            await core.AddScriptToExecuteOnDocumentCreatedAsync(reader.ReadToEnd());
            core.WebMessageReceived+=(_,e)=>{
                if(!Uri.TryCreate(e.Source,UriKind.Absolute,out var url)||url.Scheme!="https"||
                    !(url.Host=="www.bilibili.com"&&url.AbsolutePath.StartsWith("/video/")||test&&url.Host=="guide.test"))return;
                try{Receive(e.WebMessageAsJson);}catch(Exception err){Notice("视频数据无法读取 · "+err.Message);}
            };
            core.NavigationCompleted+=async(_,e)=>{
                if(closed)return;
                if(!e.IsSuccess){Notice("网页未加载 · "+e.WebErrorStatus,10);return;}
                Configure();Notice("网页已打开 · 可在网页中选择清晰度",3);
                if(BiliSession.IsSite(core.Source)){
                    try{await core.ExecuteScriptAsync(BiliSession.StatusScript);}
                    catch(InvalidOperationException){ /* The view closed or navigated again. */ }
                    catch(COMException){ /* Account status is optional for playback. */ }
                }
            };
            if(s.Speech)voice??=new Voice(Text,status=>speech=status);
            timer.Start();
            if(test)BeginSmoke(core);
            else {core.Navigate(guide.Link);if(keys.Any(k=>!k))Notice("以下快捷键被占用，请在「快捷键」调整 "+Conflicts(),10);}
        }catch(Exception e){
            if(closed)return;
            Notice("无法初始化 WebView2 · "+e.Message,120);if(test)TestLog(e.ToString());
        }
    }
    string Conflicts()=>string.Join(" ",Enumerable.Range(0,keys.Length).Where(i=>!keys[i]).Select(i=>s.Bindings[i].ToString()));
    void Send(object message){
        if(web.CoreWebView2==null||closed)return;
        web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    }
    Series? MapSeries=>s.Library.FirstOrDefault(a=>a.Matches(guide));
    bool ReadMap=>pip&&P.Map&&!pages.Hidden;
    bool ProbeMap=>ReadMap&&(started||test)&&(MapSeries?.ShouldDetect(guide)??guide.AutoMap);
    int cropRevision;
    bool detecting,calibrating;
    double[]? candidate;
    void InvalidateCrop(){
        cropRevision++;candidate=null;hud.Map.Source=null;
    }
    void Configure(){
        applied=applied with {Map=P.Map};
        bool probe=ProbeMap;
        Send(new{op="config",voice=s.Speech,pip,hover,revision=cropRevision,
            probe,autoMap=probe&&guide.Game==0?guide.Id:null,crop=ReadMap?PreviewInset??MapSeries?.CropFor(guide)??guide.Crop:null});
    }
    // A paused video may offer only one frame. Show an enlarged inset
    // immediately, but require a second, distinct frame before saving it.
    double[]? PreviewInset=>ProbeMap&&(Zen||Rail||s.Active==Profile.Endfield)&&candidate is {Length:4}&&candidate[2]>.20?candidate:null;
    async Task ProbeCrop(string jpg,int height,int revision){
        if(detecting||!ProbeMap||revision!=cropRevision||jpg.Length>1200000)return;
        detecting=true;
        var part=guide;
        try{
            bool insetOnly=part.Game==Profile.Endfield&&MapSeries?.DetectedCrop!=null;
            var found=await Task.Run(()=>VideoMapDetector.Detect(Convert.FromBase64String(jpg),height,part.Game,insetOnly));
            if(closed||part!=guide||revision!=cropRevision||!ProbeMap)return;
            if(found==null||!VideoMapDetector.Consistent(candidate,found)){
                bool preview=PreviewInset!=null;
                candidate=found;
                if(preview||PreviewInset!=null)Configure();
                return;
            }
            s.SeriesFor(part).DetectedCrop=found;
            InvalidateCrop();Configure();
            if(!test)s.Save();
        }catch(Exception ex){
            Debug.WriteLine(ex);candidate=null;
        }finally{detecting=false;}
    }
    void Receive(string json){
        using var doc=JsonDocument.Parse(json);
        var m=doc.RootElement;string? op=m.GetProperty("type").GetString();
        if(test)Track(op,m);
        switch(op){
            case "bili-account":
                var state=m.GetProperty("state").GetString();
                if(state=="in"||state=="out"){BiliSession.Update(state=="in");account.Content=BiliSession.Label;}
                break;
            case "playing":
                if(ready&&!login&&!accountOpen&&!jumping)followTime.Track(true);
                ResetRecovery();
                if(openingScript!=null){
                    web.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(openingScript);
                    openingScript=null;
                }
                break;
            case "finished":
                if(endedAt==0&&!jumping&&started&&(Guide.Parse(m.GetProperty("url").GetString()??"")==guide.Id||
                    test&&m.GetProperty("url").GetString()!.StartsWith("https://guide.test/index.html"))){
                    followTime.Track(false);
                    endedAt=Now;advanced=false;paused=true;
                    var done=s.SeriesFor(guide);done.SetDone(guide.Part,true);UpdateFavorite();
                    if(!test)s.Save();Notice($"P{guide.Part} 已完成");
                }
                break;
            case "tick":
                login=m.TryGetProperty("login",out var mask)&&mask.GetBoolean();
                string? id=Guide.Parse(m.GetProperty("url").GetString()??"");
                if(test&&requested!=null&&m.GetProperty("url").GetString()!.EndsWith(requested[requested.IndexOf("?p=")..]))id=requested;
                if(id==null&&!test||jumping&&id!=requested){followTime.Track(false);return;}
                if(id!=null&&id!=guide.Id){
                    ResetRecovery();
                    var previousGuide=guide;
                    InvalidateCrop();guide=Find(id);
                    if(guide.Bv==previousGuide.Bv&&guide.PartTotal==0)guide.PartTotal=previousGuide.PartTotal;
                    seekTo=guide.Time>0?guide.Time:-1;started=false;firstTick=0;ClearHints();voice?.Reset();sentences.Clear();ResetPages();ResetFight();UpdateFavorite();Configure();
                }
                paused=m.GetProperty("paused").GetBoolean();
                rate=m.GetProperty("rate").GetDouble();
                time=m.GetProperty("time").GetDouble();
                double duration=m.GetProperty("duration").GetDouble();
                int readyState=m.GetProperty("ready").GetInt32();
                ready=readyState>=1&&duration>0;
                followTime.Track(ready&&!paused&&!login&&!accountOpen&&readyState>=3&&!m.GetProperty("seeking").GetBoolean());
                if(!ready||login||accountOpen)return;
                if(m.TryGetProperty("pages",out var pages)){
                    var catalog=s.SeriesFor(guide);
                    catalog.SetCatalog(pages);
                    catalog.Author=m.GetProperty("author").GetString()??"";
                }
                if(firstTick==0)firstTick=Now;
                if(!started){
                    if(Now-firstTick<.65)return;
                    started=true;s.Guides.Remove(guide);s.Guides.Insert(0,guide);
                    var album=s.SeriesFor(guide);album.HiddenFromHome=false;
                    if(album.SavedCrops.Remove(guide.Part,out var saved))guide.SetPartCrop(saved);
                    if(album.Star)album.Touch();
                    if(seekTo>=0&&seekTo<duration-1)Seek(seekTo);
                    seekTo=-1;Send(new{op="rate",rate=s.Rate});Configure();
                    if(jumping){
                        if(pendingJump is {} from){
                            from.RecordJump(guide.Part);
                            if(!s.Guides.Contains(from))s.Guides.Add(from);
                            pendingJump=null;
                            if(!test)s.Save();
                        }
                        requested=null;jumping=false;
                        if(holdPart)Send(new{op="pause"});else Send(new{op="play",manual=true});
                    }
                    if(holdAfterLogin){holdAfterLogin=false;Send(new{op="pause"});}
                }else guide.Time=time;
                if(double.IsFinite(duration)&&duration>0)guide.Duration=duration;
                if(m.TryGetProperty("partTotal",out var count)&&count.ValueKind==JsonValueKind.Number&&count.TryGetInt32(out int n)&&n>=guide.Part&&n<=5000)guide.PartTotal=n;
                var title=m.GetProperty("title").GetString()??"";
                if(title.Length>0)guide.Title=title[..Math.Min(180,title.Length)];
                if(MapSeries is {} series){
                    if(series.Title==""&&guide.Title!="")series.Title=guide.Title;

                }
                clock.Text=Main.Clock(time)+" / "+Main.Clock(duration);
                break;
            case "pcm":
                if(m.GetProperty("data").GetString() is string data&&data.Length<16000){
                    voice?.Feed(Convert.FromBase64String(data),m.GetProperty("time").GetDouble());speech="音轨已接入";
                }break;
            case "probe":
                if(ProbeMap&&(test||Guide.Parse(m.GetProperty("url").GetString()??"")==guide.Id))
                    _=ProbeCrop(m.GetProperty("data").GetString()!,m.GetProperty("height").GetInt32(),m.GetProperty("revision").GetInt32());
                break;
            case "map":case "still":case "reference":
                if(op!="reference"&&m.TryGetProperty("revision",out var rev)&&rev.GetInt32()!=cropRevision)return;
                if(op=="still"&&!test&&Guide.Parse(m.GetProperty("url").GetString()??"")!=guide.Id)return;
                if(m.GetProperty("data").GetString() is not string jpg||jpg.Length>3000000)return;
                var bytes=Convert.FromBase64String(jpg);
                if(op=="map"&&!ReadMap)break;
                using(var mem=new MemoryStream(bytes)){
                    var img=BitmapFrame.Create(mem,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);img.Freeze();
                    if(op=="reference"){
                        var dir=Directory.CreateDirectory(Path.Combine(Settings.Root,"References"));
                        File.WriteAllBytes(Path.Combine(dir.FullName,$"{guide.Id.Split('?')[0]}_{(int)time}s_{DateTime.Now:yyyyMMdd_HHmmss_fff}.jpg"),mem.ToArray());
                        Notice("参考图已保存 · 通用设置中查看");
                    }else if(op=="map")hud.Map.Source=img;
                    else {
                        var part=guide;
                        Dispatcher.BeginInvoke(()=>{if(!closed&&guide==part)SetCrop(img);});
                    }
                }break;
            case "warn":Notice(m.GetProperty("text").GetString()??"音轨或画面受限");break;
            case "state":
                paused=m.GetProperty("paused").GetBoolean();
                if(paused)followTime.Track(false);
                else if(byUs)Override();
                break;
            case "waiting":followTime.Track(false);break;
            case "seek":
                followTime.Track(false);
                ResetRecovery();
                voice?.Reset();ClearHints();break;
        }
    }
    void RequestCrop(){
        if(!ready&&!test){Notice("请等待视频画面加载完成");return;}
        Send(new{op="still"});
    }
    void SetCrop(BitmapSource shot){
        if(calibrating)return;
        var part=guide;
        var win=new Calibrate(shot,s.Active==Profile.PlayerOnly,P.RoundInset){Owner=this};
        calibrating=true;
        try{
            if(win.ShowDialog()!=true||closed)return;
            if(guide!=part){Notice("分 P 已切换，请重新框选");return;}
            if(s.Active==Profile.PlayerOnly)P.RoundInset=win.Round;
            s.SeriesFor(guide).CalibrateMap(guide,win.Selection!,win.EntireGuide);
            ApplyCrop(win.EntireGuide?"已保存整套攻略的地图 · 其他 P 的单独校准保留":"已保存本 P 的地图");
        }finally{calibrating=false;}
    }
    void SetMapCrop(double[]? crop,string message){
        guide.SetPartCrop(crop);ApplyCrop(message);
    }
    void ApplyCrop(string message){
        InvalidateCrop();P.Map=true;
        SettingsChanged?.Invoke(s.Active);
        if(!s.Guides.Contains(guide))s.Guides.Insert(0,guide);
        Configure();if(!test)s.Save();
        Notice(message);
    }
    void ClearHints(){
        if(slow)Send(new{op="rate",rate=restoreRate});slow=false;filter.Reset();route.Reset();follow.ClearRequest();direction=null;caption="";reading=false;
    }
    void Text(string words,bool end,double at,double silence){
        if(closed)return;
        caption=words.Length>37?words[^37..]:words;captionUntil=Now+5;
        if(!reading){
            startTime=Math.Max(0,at-.85*rate);
            sentences.RemoveAll(t=>t>=startTime-.2);
            sentences.Add(startTime);reading=true;
        }
        if(pip&&Supported&&!smartPauseSuspended&&P.FollowMenus&&P.PauseMenus&&!fight.Active&&!login&&(!paused||pagePaused))
            follow.Hear(words,end,Now);
        if(s.ShowSteps)route.Accept(words,end,Now,s.Seconds);
        if(s.ShowHints||P.Compass||s.Slow){
            filter.Accept(words,end,P.Fixed,Now,silence);
            if(Regex.IsMatch(words,"不对|不要|不是|别往")&&Directions.Parse(words,P.Fixed)==null)direction=null;
        }
        reading=!end;
        if(test&&end)TestLog("已收到语音分段");
    }
    void Seek(double t){
        time=Math.Max(0,t);Send(new{op="seek",time});voice?.Reset();ClearHints();
    }
    void Override(){
        byUs=false;
        if(previewUntil>0){previewUntil=0;fight.Clear();}else fight.Override();
        Layer();
    }
    void ToggleSmartPause(){
        if(!Supported){Notice("当前配置没有智能暂停");return;}
        smartPauseSuspended=!smartPauseSuspended;
        // A pause command may still be in flight. Release only a pause we own,
        // without seeking back or overriding an unrelated manual pause.
        bool resume=smartPauseSuspended&&(byUs||pagePaused);
        ResetPages();visualCombat=false;ResetFight();
        UpdatePolling();Configure();
        if(resume&&ready&&!login&&endedAt==0)Send(new{op="play"});
        Notice(smartPauseSuspended?"智能暂停已临时关闭 · 按 "+s.Bindings[Shortcut.SmartPause]+" 恢复":"智能暂停已恢复游戏设置",3);
    }
    void Command(int cmd){
        if(accountOpen||closed)return;
        if(cmd==Shortcut.SmartPause){ToggleSmartPause();return;}
        if(cmd==5){SwitchPip();return;}
        if(pages.Hidden&&cmd is Shortcut.Toggle or Shortcut.Repeat or Shortcut.Back or Shortcut.Forward){
            ResetPages(manual:true);Layer();Configure();
        }
        if(cmd==6){
            if(endedAt>0){Notice("播放已结束，可直接操作画中画");return;}
            if(!pip||!keys[6]||!keys[5]){Notice("穿透需在画中画内使用，并确保两个退出快捷键可用");return;}
            GuardMouse(!Desktop.Game(P.Process,out _).IsEmpty,Now);
            ToggleThrough();Notice(PassMouse?"已开启鼠标穿透 · "+s.Bindings[6]+" 解锁":"已解除鼠标穿透",2);return;
        }
        if(cmd==4){P.Map=!P.Map;Configure();SettingsChanged?.Invoke(s.Active);Notice(P.Map?"已启用视频小地图":"已关闭视频小地图");return;}
        if(login){Notice("点击下方 B 站账号按钮，或直接在网页中登录");return;}
        if(!ready){Notice("请先在网页播放视频");return;}
        if(cmd==Shortcut.Next){GoNext();return;}
        if(cmd==7){Send(new{op="reference"});return;}
        if((cmd<3||cmd==Shortcut.Forward)&&byUs)Override();
        switch(cmd){
            case Shortcut.Toggle:
                if(endedAt>0){ShowSummary(false);Seek(0);Send(new{op="play",manual=true});}
                else Send(new{op="toggle"});
                break;
            case Shortcut.Back:case Shortcut.Forward:
                double delta=cmd==Shortcut.Back?-s.Step:s.Step;
                Send(new{op="skip",delta});voice?.Reset();ClearHints();previous=-1;break;
            case 2:
                double boundary=Now-back<2&&previous>=0?previous:time;
                previous=sentences.LastOrDefault(t=>t<boundary-.5,-1);
                back=Now;Seek(previous>=0?previous:boundary-5);Send(new{op="play",manual=true});break;
            case 3:guide.Marks.Add(new(time,string.IsNullOrWhiteSpace(caption)?"待补点位":caption));s.Save();Notice("已标记 "+Main.Clock(time));break;
        }
    }
    nint Hot(nint h,int msg,nint w,nint l,ref bool handled){
        // WPF strips WS_EX_LAYERED on WM_STYLECHANGING for opaque windows. Only
        // our own GWL_EXSTYLE update should bypass its rewrite.
        if(msg==0x7C&&w.ToInt64()==-20&&Desktop.ChangingLayer){handled=true;return 0;}
        if(msg==0x312&&w>=600&&w<600+keys.Length){handled=true;Dispatcher.BeginInvoke(()=>Command((int)w-600));}
        return 0;
    }
    void SaveLocation(){
        P.Pip[0]=Left/SystemParameters.PrimaryScreenWidth;P.Pip[1]=Top/SystemParameters.PrimaryScreenHeight;
        applied=applied with {X=P.Pip[0],Y=P.Pip[1],Width=P.Pip[2]};
    }
    void ResizePip(double width){
        if(!pip||through)return;
        double limit=Math.Min(850,Math.Min(SystemParameters.PrimaryScreenWidth*.95,(SystemParameters.PrimaryScreenHeight-32)*16/9));
        Width=Math.Clamp(Math.Round(width),Math.Min(300,limit),limit);
        Height=Width*9/16+32;
        if(!test){
            Left=Math.Clamp(Left,0,SystemParameters.PrimaryScreenWidth-Width);
            Top=Math.Clamp(Top,0,Math.Max(0,SystemParameters.PrimaryScreenHeight-Height));
        }
    }
    void SaveSize(){
        if(!pip)return;
        P.Pip[2]=Width;
        if(!test){SaveLocation();s.Save();}
        SettingsChanged?.Invoke(s.Active);
    }
    double TargetAlpha=>!pip?1:PageCovered?0:fight.Active&&P.Fade?Math.Min(P.Alpha,s.Opacity):follow.Active&&!fight.Active?1:s.Opacity;
    void Layer(){
        bool toolbar=pip&&(recovering||!through&&(hover||grip.ContextMenu!.IsOpen));
        grip.Visibility=toolbar?Visibility.Visible:Visibility.Collapsed;
        if(pip)Height=Width*9/16+(toolbar?32:0);
        Desktop.Layer(this,PassMouse,TargetAlpha);
    }
    void PlacePip(){
        Width=Math.Min(P.Pip[2],SystemParameters.PrimaryScreenWidth*.85);
        Left=Math.Clamp(P.Pip[0]*SystemParameters.PrimaryScreenWidth,0,SystemParameters.PrimaryScreenWidth-Width);
        Top=Math.Clamp(P.Pip[1]*SystemParameters.PrimaryScreenHeight,0,Math.Max(0,SystemParameters.PrimaryScreenHeight-Width*9/16-36));
        if(test){Left=-4000;Top=-4000;}
    }
    void SwitchPip(){
        if(!pip&&login&&!test){Notice("点击下方 B 站账号按钮，或直接在网页中登录");return;}
        if(!pip&&!ready){Notice("视频未就绪，请先在网页点击播放");return;}
        if(!pip){
            WindowState=WindowState.Normal;desktopRect=new(Left,Top,Width,Height);
            lastMotion=Now;observedTime=time;
            pip=true;through=P is {Through:true,ForegroundOnly:false}&&keys[Shortcut.Through]&&keys[Shortcut.Pip];MinWidth=MinHeight=0;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            topbar.Visibility=footer.Visibility=Visibility.Collapsed;
            PlacePip();
            if(!test)GuardMouse(!Desktop.Game(P.Process,out _).IsEmpty,Now);
            Topmost=!test;Layer();
            if(test){hud.Topmost=false;hud.Left=hud.Top=-5000;}
            Configure();
            hud.Draw(s,null,"",false,false);
            hud.Show();if(PassMouse)Notice("已开启鼠标穿透 · "+s.Bindings[6]+" 解锁",2);
            UpdatePolling();
        }else{
            mouseTimer.Stop();gameInFront=false;sideButtons.Poll(false,0,-1,-1,Command);
            guardUntil=0;guarding=allowControls=false;
            SaveLocation();hud.ShowEnding("");hud.Hide();hover=false;pip=false;through=false;Recovery(false);Topmost=false;ResetPages();ResetFight();
            Configure();
            WindowStyle=WindowStyle.SingleBorderWindow;ResizeMode=ResizeMode.CanResize;MinWidth=850;MinHeight=500;
            topbar.Visibility=footer.Visibility=Visibility.Visible;
            Left=desktopRect.Left;Top=desktopRect.Top;Width=desktopRect.Width;Height=desktopRect.Height;if(!test)Activate();
        }
    }
    void UpdatePolling(){
        bool needed=s.MouseBack>=0||s.MouseForward>=0||MonitorAttacks||Supported&&!smartPauseSuspended&&P.PauseMenus;
        if(!test&&pip&&needed&&P.Process.Length>0)mouseTimer.Start();else mouseTimer.Stop();
    }
    GameView hiddenView;
    void ResetPages(bool manual=false){
        hiddenView=GameView.Unknown;
        mapTransition.Reset();follow.Reset();pages.Clear(manual);pagePaused=enteringPage=worldMap=false;nextPageScan=0;
        hud.Panel.Visibility=Visibility.Visible;
    }
    void ObservePage(GameView view){
        if(smartPauseSuspended)return;
        view=mapTransition.Filter(view,Now);
        // Strong challenge cues can confirm combat without player input.
        // Never count an ordinary attack sample toward their two-frame check.
        bool confirmed=view is GameView.Defense or GameView.ChallengeCombat;
        if(confirmed!=visualCombat){fight.LoseFocus();visualCombat=confirmed;}
        if(confirmed)view=GameView.Combat;
        if(view==GameView.Camera)view=GameView.SystemPage;
        if(view!=GameView.Unknown){
            bool open=view==GameView.WorldMap;
            if(open!=worldMap){worldMap=open;ResetInputs();}
        }
        bool following=follow.Active;
        view=follow.Observe(view,Now);
        if(follow.Active!=following)ResetInputs();
        if(view==GameView.WorldMap){
            // Release only pauses issued by this player, including a pause
            // still in flight. Do not rewind or change a manual pause.
            bool resume=pagePaused||byUs;
            bool restore=pages.Update(view)||fight.Active||resume;
            enteringPage=pagePaused=false;
            hiddenView=GameView.Unknown;
            if(restore){
                hud.Panel.Visibility=Visibility.Visible;
                ResetFight();Configure();
                if(resume&&ready&&!login&&endedAt==0)Send(new{op="play"});
            }
            return;
        }
        if((Rail||Zen||FieldGame)&&P.Combat&&previewUntil==0){
            int edge=Rail||visualCombat?fight.TurnSample(view,Now,P.Delay)
                :s.Active==Profile.Promilia?fight.PromiliaSample(view,Now,P.Delay,pendingHit,(buttons&1)!=0)
                :fight.ActionSample(view,Now,P.Delay,pendingHit,(buttons&1)!=0,Zen&&pageProbe.ZenEnergyChanged,
                        allowHeldStart:FieldGame);
            pendingHit=false;
            if(edge==1){
                // Transfer a dialogue pause directly to battle without a play/pause flash.
                if(pagePaused&&P.Pause){byUs=true;pagePaused=false;resumeAt=Math.Max(0,time-P.Rewind);}
                EnterCombat();
            }else if(edge==-1)EndCombat(true);
        }
        if(view==GameView.SystemPage&&!P.PauseMenus||view==GameView.Dialogue&&!P.PauseDialogue)
            view=GameView.Unknown;
        bool changed=pages.Update(view,Silver);
        if(pages.Hidden&&view is GameView.SystemPage or GameView.Dialogue)hiddenView=view;
        enteringPage=pages.Pending;
        if(enteringPage)ResetInputs();
        if(!changed)return;
        ResetInputs();
        if(pages.Hidden){
            pagePaused=!byUs&&!paused&&ready&&!login;
            if(pagePaused)Send(new{op="pause"});
            hud.Panel.Visibility=Visibility.Collapsed;
        }else{
            fight.ReturnToWorld(Now);
            hud.Panel.Visibility=Visibility.Visible;
            if(pagePaused&&paused&&ready&&!login&&!byUs)Send(new{op="play"});
            pagePaused=false;
        }
        Layer();Configure();
    }
    void CheckPages(Rect region){
        // Zen still needs the outdoor HUD probe for compass placement.
        if(test||!Supported||((smartPauseSuspended||!P.PauseMenus&&!P.PauseDialogue&&!P.Combat)&&!(Zen&&P.Compass)))return;
        if(region.IsEmpty||previewUntil>0){
            mapTransition.Reset();pages.BreakSequence();worldMap=false;if(Rail||Zen||FieldGame)ResetInputs();enteringPage=false;nextPageScan=0;return;
        }
        if(Now<nextPageScan)return;
        nextPageScan=Now+(s.Active==Profile.Promilia&&P.Combat&&!pages.Hidden?.06:.12);
        var view=Desktop.StillForeground(gameHandle)?pageProbe.Read(region,s.Active):GameView.Unknown;
        ObservePage(Desktop.StillForeground(gameHandle)?view:GameView.Unknown);
    }
    void ResetFight(){byUs=false;previewUntil=0;fight.Clear();ResetInputs();Layer();}
    void ResetInputs(){buttons=0;wasDown=pendingHit=enemy=false;lastBar=0;fight.LoseFocus();}
    void PollAttacks(){
        int state=(Desktop.Down(1)?1:0)|(!Silver&&Desktop.Down(69)?2:0)|(!Silver&&Desktop.Down(81)?4:0);
        if(s.Active==Profile.Promilia&&Desktop.Down(82))state|=8;
        if(s.Active==Profile.Endfield)
            for(int key=49;key<=52;key++)if(Desktop.Down(key))state|=8<<(key-49);
        pendingHit|=wasDown&&(state&~buttons)!=0;buttons=state;wasDown=true;
    }
    void PreviewCombat(){
        if(smartPauseSuspended||!pip||pages.Hidden||fight.Active||!ready||login)return;
        fight.BeginPreview(Now);previewUntil=Now+3;EnterCombat();
    }
    void EnterCombat(){
        follow.ClearRequest();
        if(Silver)pages.BreakSequence();
        if(P.Pause&&!paused&&ready&&!login){
            byUs=true;Send(new{op="pause"});
            resumeAt=Math.Max(0,time-(Now-fight.Started)*rate-P.Rewind);
        }
        Layer();
    }
    void EndCombat(bool rewind){
        bool play=byUs&&P.Resume&&paused&&!login;
        ResetFight();
        if(play){if(rewind)Seek(resumeAt);Send(new{op="play"});}
    }
    void CheckGame(Rect region){
        if(previewUntil>0){
            if(Now>=previewUntil)EndCombat(false);
            return;
        }
        if(test||Zen||FieldGame||!pip||!MonitorAttacks)return;
        if(region.IsEmpty){ResetInputs();return;}
        bool move=Desktop.Down(87)||Desktop.Down(65)||Desktop.Down(83)||Desktop.Down(68);
        PollAttacks();
        if(Silver&&fight.Active)enemy=false;
        else if(Now-lastBar>.18){
            var dpi=VisualTreeHelper.GetDpi(this);
            var pipArea=new Rect(Left*dpi.DpiScaleX,Top*dpi.DpiScaleY,Width*dpi.DpiScaleX,Height*dpi.DpiScaleY);
            enemy=Desktop.Enemy(region,pipArea,Silver);lastBar=Now;
        }
        int edge=fight.Tick(Now,pendingHit,enemy,move,P.Delay,(buttons&1)!=0,Silver?pages.Exploring:null);
        pendingHit=false;
        if(edge==1)EnterCombat();
        else if(edge==-1)EndCombat(true);
    }
    int PartCount()=>guide.PartTotal>=guide.Part?guide.PartTotal:Main.ProgressOf(guide,s.Library.FirstOrDefault(a=>a.Matches(guide))).total;
    string Ending(){
        if(!s.CenterPrompts||!s.EndingNotice||!ready||!started||paused||login||guide.Duration<=time||guide.Duration-time>5)return "";
        int left=(int)Math.Ceiling(guide.Duration-time);
        int total=PartCount();
        if(total==0)return $"本 P 即将结束  ·  {left} 秒";
        return guide.Part==total?$"最后一 P  ·  {left} 秒后结束":$"{left} 秒后进入下一 P  ·  P{guide.Part+1}";
    }
    void SetHover(bool over){
        bool show=pip&&!PassMouse&&over;
        if(grip.ContextMenu!.IsOpen)return;
        if(show==hover)return;
        hover=show;Layer();Send(new{op="hover",hover});
    }
    void Tick(){
        if(closed)return;
        string action=endedAt>0?"重播":paused?"播放":"暂停";
        if(!Equals(playButton.Content,action))playButton.Content=compactPlay.Content=action;
        if(filter.Poll(Now) is Hint fired){
            direction=fired;if(test)TestLog("hint "+fired.Label);tipUntil=Now+s.Seconds;
            if(s.Slow&&!slow&&rate>.8){restoreRate=rate;slow=true;Send(new{op="rate",rate=.8});}
        }
        if(Now>tipUntil){direction=null;if(slow){Send(new{op="rate",rate=restoreRate});slow=false;}}
        if(Now>captionUntil)caption="";
        if(Now>lastSave+8){lastSave=Now;if(!test&&started)s.Save();}
        string tip=s.ShowHints&&direction!=null?direction.Label+"   ":"";
        string steps=s.ShowSteps?route.Visible(Now):"";
        string nextMessage=pip?"":Ending();
        if(webEnding!=nextMessage){webEnding=nextMessage;Send(new{op="ending",text=webEnding});}
        if(jumping&&Now>jumpUntil){requested=null;pendingJump=null;jumping=false;Notice("分 P 加载超时，请返回网页重试");}
        CheckPlayback(Now);
        if(!pip){
            if(login){info.Text="点击下方 B 站账号按钮，或直接在网页中登录";return;}
            if(Now>noticeUntil)info.Text=(!test&&keys.Any(k=>!k)?"快捷键冲突 "+Conflicts()+"   ":"")+tip+(steps.Length>0?steps+"   ":"")+(s.Speech?speech+"   "+(s.ShowCaptions?caption:""):"语音已关闭");
            return;
        }
        var game=Desktop.Game(test?"":P.Process,out gameHandle);
        gameInFront=!game.IsEmpty;
        GuardMouse(gameInFront,Now);
        hud.EnsurePassive();
        if(gameInFront)lastViewport=game;
        string known=Profile.GameProcesses(s.Active);
        detectorInFront=Supported&&gameInFront&&(P.Process==known||
            !Desktop.Game(known,out var verified).IsEmpty&&verified==gameHandle);
        var region=detectorInFront?game:Rect.Empty;
        CheckPages(region);
        if((!worldMap||previewUntil>0)&&!pages.Hidden&&!enteringPage&&(!follow.Active||fight.Active))CheckGame(region);
        // WPF can clear WS_EX_LAYERED after updating the window bounds.
        Desktop.EnsureLayer(hwnd,PassMouse,TargetAlpha);
        if(!test)SetHover(!PassMouse&&Desktop.Hovered(hwnd));
        hud.ShowEnding(PageCovered||fight.Active&&P.Fade?"":Now<noticeUntil?note:Ending());
        if(PageCovered)return;
        mini.Text=login?"请登录":Main.Clock(time);
        partsButton.Content="P"+guide.Part;
        bool active=test||P.Process.Length==0||gameInFront;
        hud.Draw(s,login?null:direction,login?"B 站登录提示  ·  "+(keys[5]?"按 "+s.Bindings[5]:"点击返回")+" 回到网页":s.ShowCaptions?caption:"",active,fight.Active&&P.Fade&&!login,game:game,steps:login?"":steps,zenOutdoor:Zen&&pageProbe.ZenOutdoor);
    }
}
