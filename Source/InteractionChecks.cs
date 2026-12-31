#if DEBUG
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
namespace GuideRunner;
partial class Player {
    internal bool LivePrompts=>captionButton.IsEnabled;
    async Task CheckJump(){
        void Check(bool pass,string title){
            if(!pass)throw new Exception("FAIL "+title+" "+guide.Id+" position="+time+" paused="+paused);
            TestLog("PASS "+title);
        }
        async Task WaitFor(int part){
            for(int i=0;i<100&&(jumping||!started||guide.Part!=part);i++)await Task.Delay(100);
            await Task.Delay(250);
            Check(guide.Part==part&&started&&!jumping,"arrive P"+part);
        }
        await WaitFor(1);
        var album=s.SeriesFor(guide);
        album.Parts=["A","B","C"];
        album.Durations=[];
        guide.PartTotal=3;
        var first=guide;
        Seek(26);await Task.Delay(400);
        Width=MinWidth;await Task.Delay(150);
        Check(topbar.Children.OfType<Button>().Last().TranslatePoint(new Point(0,0),topbar).X+topbar.Children.OfType<Button>().Last().ActualWidth<=topbar.ActualWidth+1,"full player fits minimum width");
        SwitchPip();await Task.Delay(250);
        Check(!grip.IsVisible,"idle toolbar hidden");
        SetHover(true);ResizePip(300);await Task.Delay(180);
        Check(grip.IsVisible&&closePip.IsVisible&&nextButton.IsVisible&&closePip.TranslatePoint(new Point(closePip.ActualWidth,0),grip).X<=grip.ActualWidth+1,"compact controls fit");
        Check(!cropButton.IsVisible&&grip.ContextMenu!.Items.OfType<MenuItem>().Any(m=>m.Header.ToString()!.StartsWith("框选视频小地图")),"compact crop menu");
        ResizePip(520);await Task.Delay(180);
        Check(cropButton.IsVisible&&Equals(cropButton.ToolTip,"框选视频小地图"),"wide crop button");
        moreButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(120);
        var menu=grip.ContextMenu!;
        void ActivateItem(string name)=>menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,name)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        bool map=P.Map,mode=P.Fixed,sub=s.ShowCaptions;
        Check(menu.IsOpen,"more opens menu");
        ActivateItem("放大视频小地图");Check(P.Map!=map,"map toggled");
        ActivateItem(mode?"切换为上下左右":"切换为东南西北");Check(P.Fixed!=mode,"direction toggled");
        ActivateItem("攻略语音字幕");Check(s.ShowCaptions!=sub,"caption toggled");
        menu.IsOpen=false;
        SetHover(false);Check(!grip.IsVisible,"exit hides controls");
        ResizePip(300);await Task.Delay(100);
        album.Done.Add(3);
        SetHover(true);partsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var list=partList!;
        PartOption Option(int index)=>(PartOption)list.Items[index];
        Check(list.Items.Count==3&&Option(0).Title=="A"&&Option(2).Title=="C","correct first and last part titles");
        Check(Option(1).Progress=="00:00 / --:--","unknown duration is not zero");
        await web.CoreWebView2.ExecuteScriptAsync("""
            window.__INITIAL_STATE__={videoData:{bvid:'index.html',pages:[
              {part:'A',duration:42},{part:'B',duration:900},{part:'C very long title '.repeat(15),duration:3723}]}};
            """);
        for(int i=0;i<30&&album.Durations.Count==0;i++)await Task.Delay(100);
        Check(album.Durations.SequenceEqual([42,900,3723])&&partList==list&&list.SelectedIndex==0&&!jumping,"live catalog updates part menu without navigation");
        Check(Option(0).Progress=="00:26 / 00:40"&&Option(1).Progress=="00:00 / 15:00","player duration and unstarted duration");
        Check(Option(2).Done&&Option(2).Progress=="00:00 / 01:02:03"&&Option(2).Tip.Contains("已完成"),"manual completion preserves actual time and hour duration");
        IEnumerable<TextBlock> Texts(DependencyObject node){
            if(node is TextBlock text)yield return text;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var child in Texts(VisualTreeHelper.GetChild(node,i)))yield return child;
        }
        list.UpdateLayout();
        var rendered=Texts(list).Where(t=>t.Text.Contains(" / ")).ToList();
        Check(rendered.Count==3&&rendered.All(t=>t.ActualWidth>=t.DesiredSize.Width-t.Margin.Right-1&&t.TranslatePoint(new Point(t.ActualWidth,0),list).X<=list.ActualWidth),"compact part menu fits all time values");
        using var partialCatalog=JsonDocument.Parse("""[{"part":"A"},{"part":"B","duration":0},{"part":"different"}]""");
        album.SetCatalog(partialCatalog.RootElement);
        Check(Option(1).Progress=="00:00 / 15:00"&&Option(2).Progress=="00:00 / --:--","preserve known duration only for matching catalog entries");
        album.Done.Remove(3);
        partList!.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        await Task.Delay(150);
        Check(partList==null&&!jumping,"escape closes part menu without jump");
        Check(followTime.TotalMs==0,"pause, seek and browsing parts do not add follow time");
        ResizePip(520);SetHover(true);
        nextButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await WaitFor(2);
        Check(paused&&first.SkippedPercent==65&&first.JumpTarget==2&&!album.Done.Contains(1),"P1 paused 65% jump recorded");
        Command(Shortcut.Toggle);await Task.Delay(500);
        Check(!paused,"P2 starts on command");
        await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('video').playbackRate=2");
        long beforePlay=followTime.TotalMs;
        await Task.Delay(1400);
        Command(Shortcut.Toggle);await Task.Delay(400);
        long afterPlay=followTime.TotalMs;
        Check(paused&&afterPlay-beforePlay is >=1100 and <2100,"double speed counts real PiP follow time");
        await Task.Delay(500);
        Check(followTime.TotalMs==afterPlay,"manual pause freezes follow time");
        await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('video').playbackRate=1");
        Command(Shortcut.Toggle);await Task.Delay(400);
        var second=guide;
        Command(Shortcut.Next);await WaitFor(3);
        Check(!paused&&second.JumpTarget==3&&album.Done.Count==0,"playing jump keeps playing and incomplete");
        GoNext();Check(!jumping&&note=="已是最后一 P","last P notice");
        P.Through=true;through=true;Layer();Seek(39);
        for(int i=0;i<60&&!endingPanel.IsVisible;i++)await Task.Delay(100);
        Check(endingPanel.IsVisible&&!PassMouse&&album.Done.SetEquals([3]),"summary unlocks final P with gaps");
        var actions=((StackPanel)endingPanel.Child).Children.OfType<WrapPanel>().Single();
        actions.Children.OfType<Button>().Single(b=>Equals(b.Content,"继续未完成部分")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await WaitFor(1);
        Check(!paused&&time>=26&&time<29&&album.Done.SetEquals([3]),"resume first missing at saved position");
        Seek(39);
        for(int i=0;i<90&&guide.Part!=2;i++)await Task.Delay(100);
        await WaitFor(2);
        Check(!paused&&album.Done.SetEquals([1,3]),"automatic advance plays and counts finished P1");
        SetHover(true);partsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        partList!.SelectedIndex=2;
        await WaitFor(3);
        Check(!album.Done.Contains(2),"part menu selects correct P without marking skipped P done");
        closePip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(closed&&ReturnHome,"close returns home");
    }
}
partial class Main {
    bool captureLaunch,acceptChange;
    (int game,string id,double? at) launch;
    public void CheckInteractions(){
        using var log=new StreamWriter("controls.log"){AutoFlush=true};
        void Check(bool ok,string label){
            log.WriteLine((ok?"PASS ":"FAIL ")+label);
            if(!ok)throw new Exception(label);
        }
        IEnumerable<DependencyObject> Tree(DependencyObject root){
            yield return root;
            foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach(var node in Tree(child))yield return node;
        }
        bool Has(DependencyObject root,string name)=>Tree(root).OfType<TextBlock>().Any(t=>t.Text==name);
        Button ButtonFor(string name,DependencyObject? root=null)=>Tree(root??page).OfType<Button>().First(b=>Equals(b.Content,name)||Has(b,name));
        void Click(string name,DependencyObject? root=null){
            ButtonFor(name,root).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
        }
        void Menu(string name){
            var mi=Tree(page).OfType<Button>().Where(b=>b.ContextMenu!=null).SelectMany(b=>b.ContextMenu!.Items.OfType<MenuItem>()).First(m=>Equals(m.Header,name));
            mi.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));UpdateLayout();
        }
        void Toggle(DependencyObject parent){
            var sw=Tree(parent).OfType<ToggleButton>().Single();
            sw.IsChecked=sw.IsChecked!=true;sw.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UpdateLayout();
        }
        void Flip(string label)=>Toggle(Tree(page).OfType<Grid>().Last(b=>Has(b,label)&&Tree(b).OfType<ToggleButton>().Count()==1));
        void Snap(string name){
            UpdateLayout();
            var bmp=new RenderTargetBitmap((int)shell.ActualWidth,(int)shell.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(shell);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using var fs=File.Create(name+".png");png.Save(fs);
        }
        var midnight=new DateTime(2027,1,1);
        var timer=new FollowTime();
        timer.Sample(true,500,midnight.AddSeconds(-1));
        timer.Sample(true,1100,midnight.AddMilliseconds(-400));
        timer.Sample(false,2250,midnight.AddMilliseconds(750));
        Check(timer.TotalMs==1750&&timer.Today(new(2027,1,1))==750,"split follow time across midnight");
        timer.Sample(true,6000,midnight.AddSeconds(5));
        timer.Sample(true,90000,midnight.AddSeconds(89));
        timer.Sample(false,90250,midnight.AddSeconds(89.25));
        Check(timer.TotalMs==2000&&timer.Today(new(2027,1,1))==1000,"exclude pause and sleep, retain partial seconds");
        Check(timer.Today(new(2027,1,2))==0&&FollowTime.Format(90061000)=="25小时01分01秒","idle midnight and total hours over 24");
        var oldSettings=JsonSerializer.Deserialize<Settings>("{}")!;
        Check(oldSettings.TimeFor(0).TotalMs==0,"legacy follow time starts empty");
        oldSettings.FollowTimes[0]=timer;
        var loaded=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(oldSettings))!;
        Check(loaded.TimeFor(0).TotalMs==2000&&loaded.TimeFor(0).Today(new(2027,1,1))==1000&&loaded.TimeFor(1).TotalMs==0,"persist follow time per game");
        captureLaunch=true;
        s.Active=Profile.PlayerOnly;
        var custom=new Guide{Game=Profile.PlayerOnly,Id="BV1234567890?p=6",Time=72,Title="演示路线"};
        s.Guides=[custom];s.SeriesFor(custom).Star=true;
        s.TimeFor(Profile.PlayerOnly).TotalMs=3723000;
        s.Save();ShowPage(-1);
        Check(Has(page,"探索者，欢迎回来")&&Has(page,"1小时02分03秒")&&Has(page,"上次停在  P6   ·   01:12"),"orange home uses existing generic progress");
        Click("继续探索");Check(launch==(Profile.PlayerOnly,custom.Id,null),"orange home resumes generic P6");
        Click("百搭小窗");Check(current==Profile.PlayerOnly&&Has(page,"✓ 已启用"),"orange tag opens generic settings");
        var restored=Settings.Load();
        Check(restored.Active==7&&restored.SeriesFor(custom).Star&&restored.TimeFor(7).TotalMs==3723000,"generic index, favorite and follow time persist");
        s.Guides=[];s.Library=[];s.FollowTimes.Clear();
        var g=new Guide{Game=0,Id="BV1234567890?p=3",Time=65,Duration=100,Title="全收集",Marks=[new(42,"路口")]};
        var h=new Guide{Game=0,Id="BV1234567890?p=1",Title="前一集"};
        s.Guides=[g,h];g.RecordJump(4);s.Active=0;
        var a=s.SeriesFor(g);a.Author="作者";a.Parts=Enumerable.Range(1,44).Select(i=>"P"+i+" 旅途").ToList();
        a.Done=[1];s.Save();
        ShowPage(-1);
        Check(Has(nav,"探索记录")&&Has(page,"累计探索")&&Has(page,"今日探索")&&ButtonFor("开始探索").IsEnabled,"exploration labels on home and navigation");
        Click("继续探索");Check(launch==(0,g.Id,null),"hero resumes exact part");
        Click("☆");Check(a.Star&&Settings.Load().Library.Single().Star,"star on hero persists");
        var input=Tree(page).OfType<TextBox>().Single();
        input.Text="分享 https://www.bilibili.com/video/BV1234567890/?p=8&x=1 点击";
        Click("从当前链接开始");Check(launch==(0,a.Id(8),0),"shared link P8");
        Click("继续上次进度");Check(launch==(0,g.Id,null),"share resume P3");
        Click("选择分 P");Check(current==-2&&expanded==a&&Has(page,"在 65% 处手动跳转至下一 P"),"skip status and expanded album");
        Check(Has(page,"探索记录")&&ButtonFor("继续探索").IsEnabled,"exploration record opens with resume action");
        Snap("records");
        Click("未完成");Check(!Has(page,"P1   旅途")&&Has(page,"P2   旅途"),"missing filter");
        Click("手动跳过");Check(Has(page,"P3   旅途")&&!Has(page,"P2   旅途"),"jump filter");
        Click("继续");Check(launch.id==a.Id(3),"resume skipped");
        Click("有标记");Click("1 处待补");Click("回看");Check(launch==(0,g.Id,40),"mark seeks two seconds early");
        Click("标记完成");Check(g.Marks.Count==0,"mark removed");
        Click("返回");Click("全部");Click("›");Check(Has(page,"P31   旅途"),"next 30");
        Click("‹");Check(Has(page,"P2   旅途"),"previous 30");
        Click("开始");Check(launch.id==a.Id(2),"start P2");
        Click("回看");Check(launch==(0,a.Id(1),0),"replay P1");
        Menu("将 P1 至 P2 标为完成");Check(a.Done.SetEquals([1,2]),"batch through P2");
        Menu("撤销批量完成");Check(a.Done.SetEquals([1]),"batch undo");
        Menu("全部完成");Check(a.Complete,"finish all");
        Menu("撤销批量完成");Check(a.Done.SetEquals([1]),"restore exact progress");
        Toggle(Tree(page).OfType<ToggleButton>().Single(b=>Equals(b.ToolTip,"切换 P3 完成状态")));
        Check(Settings.Load().Library.Single().Done.SetEquals([1,3]),"individual P3 completed");
        Click("收起 ▴");Check(expanded==null&&!Has(page,"P2   旅途"),"collapse");
        Click("展开 ▾");Check(expanded==a,"expand");
        OpenShelf();Click("分 P 管理");Check(selected==a&&Has(page,"✓ 已完成"),"shared completion in favorites");
        Click("‹   返回收藏");Click("★");Check(!a.Star&&a.Done.Contains(3),"unstar keeps progress");
        Click("撤销");Check(a.Star,"undo unstar");
        Click("继续 P4");Check(launch==(0,a.Id(4),null),"favorite continues next incomplete P");
        Menu("取消收藏");Check(!a.Star&&a.Done.SetEquals([1,3]),"unstar via menu");
        Click("撤销");
        Click("已完成   0");Check(completedTab&&!Has(page,"全收集"),"completed tab filter");
        Click("探索中   1");Check(!completedTab&&Has(page,"全收集"),"active tab filter");
        ShowPage(-1);Menu("从最近冒险移除");Check(Recent().Length==0&&s.Guides.Count==2&&a.Star,"hide whole series only on home");
        var other=new Guide{Game=1,Id=g.Id};s.Guides.Add(other);g.SetPartCrop([.1,.1,.2,.2]);ShowPage(-2);Menu("删除探索记录");
        Check(s.Guides.Count==3,"cancel delete keeps all records");
        acceptChange=true;Menu("删除探索记录");acceptChange=false;
        Check(a.SavedCrops.ContainsKey(3)&&a.Done.Count==0&&a.Star&&s.Guides.Single()==other,"clear selected game only, retain crop and star");
        var legacy=Shortcut.Defaults()[..9];legacy[1]=new Shortcut(Key.B);s.Bindings=legacy;s.NormalizeShortcuts();
        Check(s.Bindings[..9].SequenceEqual(legacy)&&Shortcut.Valid(s.Bindings),"migrate conflicting shortcut without reset");
        var old=s.Bindings[..10];old[Shortcut.Next]=new Shortcut(Key.N,ModifierKeys.Control);
        s.Bindings=old;s.NormalizeShortcuts();
        var smart=s.Bindings[Shortcut.SmartPause];
        Check(s.Bindings[..10].SequenceEqual(old)&&Shortcut.Valid(s.Bindings)&&smart.ToString()=="Alt + ·"&&
            KeyInterop.VirtualKeyFromKey(smart.Code)==0xC0,"smart pause migration preserves custom keys and targets grave key");
        var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        Check(smart.CanRegister(handle),"Windows registers Alt + ·");
        ShowPage(-3);UpdateLayout();var bind=ButtonFor("Alt + ·");
        Click("Alt + ·");
        var replacement=Enumerable.Range((int)Key.F1,12).Select(i=>new Shortcut((Key)i,ModifierKeys.None)).First(k=>k.CanRegister(handle));
        bind.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),0,replacement.Code){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        Check(Settings.Load().Bindings[Shortcut.SmartPause]==replacement,"smart pause rebind from general settings persists");
        ShowPage(-4);UpdateLayout();
        Check(ButtonFor(replacement.ToString()).IsVisible,"smart pause binding shared by shortcuts page");
        ShowPage(-4);Click("恢复默认按键");Check(s.Bindings[Shortcut.Next]==new Shortcut(Key.B),"reset Alt+B");
        Check(s.Bindings[Shortcut.SmartPause]==smart,"restore default smart pause key");
        ShowPage(-3);
        Flip("打开视频时暂停");Check(!s.PauseOnOpen,"opening pause off");Flip("打开视频时暂停");
        Flip("本地方向识别");Check(!s.Speech,"local speech off");Flip("本地方向识别");
        Flip("攻略语音字幕");Check(!s.ShowCaptions&&s.ShowHints,"caption independent");Flip("攻略语音字幕");
        Flip("方向箭头与转向提醒");Check(!s.ShowHints&&s.ShowSteps,"steps independent");
        Flip("方向箭头与转向提醒");Flip("连续任务提示");Check(s.ShowHints&&!s.ShowSteps,"direction independent");
        Flip("分 P 结束提醒");Check(!s.EndingNotice,"ending independent");
        for(int i=0;i<s.Profiles.Length;i++){
            var p=s.Profiles[i];ShowPage(i);UpdateLayout();
            Check(Has(page,"选择游戏窗口")==(i==Profile.PlayerOnly),"window picker only on generic "+i);
            if(i==Profile.PlayerOnly){
                var change=ButtonFor("更换窗口");
                void OnPicker(Action<ProcessPicker> act)=>Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{
                    var picker=OwnedWindows.OfType<ProcessPicker>().Single();
                    try{act(picker);}finally{if(picker.IsVisible)picker.Close();}
                }));
                Check(!change.IsVisible&&Has(page,"不限制窗口"),"unrestricted by default");
                OnPicker(w=>Click("取消",w));Flip("选择游戏窗口");
                Check(!change.IsVisible&&p.Process=="","cancel restores unbound switch");
                string chosen="";
                OnPicker(w=>{
                    var search=Tree(w).OfType<TextBox>().Single();
                    search.Text="impossible|process";
                    Check(Has(w,"没有匹配的进程。请先启动游戏，再点刷新。"),"empty search");
                    var all=Tree(w).OfType<CheckBox>().Single();
                    all.IsChecked=true;all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Click("刷新",w);
                    Check(!Tree(w).OfType<Button>().Any(b=>b.Content is Grid),"refresh retains query");
                    search.Clear();
                    var row=Tree(w).OfType<Button>().First(b=>b.Content is Grid);
                    var exe=Tree(row).OfType<TextBlock>().Last(t=>t.Text.EndsWith(".exe")).Text;
                    chosen=exe[..^4];search.Text=exe.ToUpperInvariant();
                    Click(exe,w);
                });
                Flip("选择游戏窗口");
                Check(chosen.Length>0&&p.Process==chosen&&Settings.Load().Profiles[i].Process==chosen&&change.IsVisible,"bind running process");
                OnPicker(w=>Click("取消",w));Click("更换窗口");
                Check(p.Process==chosen&&change.IsVisible,"cancel replacement keeps binding");
                OnPicker(w=>{
                    var row=Tree(w).OfType<Button>().FirstOrDefault(b=>b.Content is Grid);
                    if(row==null){Click("取消",w);return;}
                    var texts=Tree(row).OfType<TextBlock>().ToArray();
                    chosen=texts.Last().Text[..^4];
                    row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                });
                Click("更换窗口");
                Check(p.Process==chosen&&Settings.Load().Profiles[i].Process==chosen,"replace with visible window");
                Flip("选择游戏窗口");
                Check(Settings.Load().Profiles[i].Process==""&&!change.IsVisible,"switch off clears binding");
            }
            Check(p.Through==(i==Profile.Silver),"initial pass "+i);
            Flip("鼠标穿透");Check(p.Through==(i!=Profile.Silver),"pass toggle "+i);
            if(p.Through==true){
                Click("仅游戏前台");Check(p.ForegroundOnly,"foreground only "+i);
                Click("常驻");Check(!p.ForegroundOnly,"always "+i);
            }
            Flip("鼠标穿透");
            if(!p.Compass)Flip("显示四向文字");
            Click("东南西北");Check(p.Fixed,"north "+i);
            Click("上下左右");Check(!p.Fixed,"relative "+i);
            if(!p.Map)Flip("放大视频小地图");
            Check(ButtonFor("拖动调整").IsVisible,"map positions visible "+i);
            Flip("放大视频小地图");Check(!ButtonFor("拖动调整").IsVisible,"collapse map "+i);
            Flip("放大视频小地图");
            if(Profile.Supported(i)){
                Flip("战斗检测");Check(p.Combat,"combat "+i);
                Flip("脱战自动恢复");Check(!p.Resume,"resume after combat "+i);Flip("脱战自动恢复");
                Flip("跟随攻略操作时继续播放");Check(!p.FollowMenus,"guided menu "+i);
                Flip("战斗自动暂停");Check(!p.Pause,"combat pause "+i);
                Flip("战斗时淡出画中画");Check(!p.Fade,"fade "+i);
                Flip("打开菜单时暂停");Flip("剧情自动暂停");Check(!p.PauseDialogue&&!p.PauseMenus,"dialogue and menu "+i);
            }
            p.MapSize=285;p.MapPosition=[.2,.3];Click("重置放大图");
            Check(p.MapSize==null&&p.MapPosition==null&&p.Map,"reset inset only "+i);
            Click("高级设置   ▾");var field=Tree(page).OfType<TextBox>().Single();
            Check(field.Text==Profile.GameProcesses(i)&&(field.Text.Length>0)==(i!=Profile.PlayerOnly),"prefilled binding "+i);
            field.Text=" example.exe | client.exe ";
            Click("保存");Check(Settings.Load().Profiles[i].Process=="example|client","binding "+i);
            if(i==Profile.PlayerOnly)Check(ButtonFor("更换窗口").IsVisible&&Has(page,"example.exe / client.exe"),"advanced binding sync");
            Click("高级设置   ▴");Check(!field.IsVisible,"collapse advanced "+i);
            Click("高级设置   ▾");Click("重置此配置");Check(p.Process=="example|client","cancel reset "+i);
            acceptChange=true;Click("重置此配置");acceptChange=false;
            Check(s.Profiles[i].Process==Profile.Defaults(i).Process&&s.Profiles[i].Through==(i==Profile.Silver),"reset profile "+i);
        }
        var editor=new LayoutEditor(s,7){Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false,Topmost=false};
        editor.Show();editor.UpdateLayout();Click("恢复默认",editor);Click("取消",editor);
        Check(!editor.IsVisible,"layout preview cancel");
        s.Profiles[7].Pip[2]=740;
        var save=new LayoutEditor(s,7){Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false,Topmost=false};
        save.Loaded+=(_,_)=>Dispatcher.BeginInvoke(()=>{Click("恢复默认",save);Click("保存布局",save);});
        Check(save.ShowDialog()==true&&s.Profiles[7].Pip.SequenceEqual(Profile.Defaults(7).Pip),"save default layout");
        var crop=new Calibrate(null,true,false){Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false,Topmost=false};
        crop.Show();Click("切换圆形",crop);Check(crop.Round,"video square to round");
        Click("切换方形",crop);Check(!crop.Round,"video round to square");crop.Close();
        var ring=new MapRing(s.Profiles[7].Region,Rect.Empty,7,true){Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false,Topmost=false};
        ring.Show();Click("切换圆形",ring);Check(!ring.Square,"square to round in editor");
        Click("切换方形",ring);Check(ring.Square,"round to square in editor");ring.Close();
        captureLaunch=false;
        for(int i=0;i<s.Profiles.Length;i++){
            s.Active=i;
            Start(g.Id);
            Check(IsVisible&&player?.IsVisible==true,"main stays open with player "+i);
            ShowPage(-3);UpdateLayout();
            bool before=s.CenterPrompts;
            Flip("屏幕中央提示");
            Check(player!.LivePrompts==!before,"live settings from main window "+i);
            Flip("屏幕中央提示");
            player.Close();
            Check(IsVisible&&player==null,"return to same main window "+i);
        }
    }
}
#endif
