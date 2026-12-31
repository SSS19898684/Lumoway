using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
namespace GuideRunner;
partial class Player {
    bool gotAudio,gotMap;
    public static void TestLog(string log)=>File.AppendAllText("smoke.log",log+Environment.NewLine);
    void Track(string? op,JsonElement m){
        if(op=="pcm"&&!gotAudio){TestLog("PCM connected");gotAudio=true;}
        if(op=="map"&&!gotMap){TestLog("map frame");gotMap=true;}
        if(op=="warn")TestLog(m.GetProperty("text").GetString()!);
    }
#if DEBUG
    async Task CheckPipEnd(){
        await Task.Delay(1100);
        guide.PartTotal=guide.Part;
        keys[Shortcut.Pip]=keys[Shortcut.Through]=true;
        SwitchPip();
        if(through!=Silver||Desktop.PassesMouse(hwnd)!=Silver||P.Through!=Silver)
            throw new Exception("Unexpected per-profile passthrough default");
        Command(Shortcut.Through);
        if(through==Silver||P.Through!=Silver)throw new Exception("Hotkey changed stored default");
        SwitchPip();SwitchPip();
        if(through!=Silver)throw new Exception("Reopening did not restore profile preference");
        TestLog("PASS per-profile PiP default and temporary hotkey "+s.Active);
        keys[Shortcut.Pip]=keys[Shortcut.Through]=false;
        through=true;Layer();
        CheckPlayback(lastMotion+9,false);
        if(recovering)throw new Exception("Idle player unlocked without hover");
        CheckPlayback(lastMotion+9,true);
        if(!recovering||Desktop.PassesMouse(hwnd)||s.SeriesFor(guide).Done.Contains(guide.Part))
            throw new Exception("Stalled player could not be unlocked or was marked complete");
        TestLog("PASS stalled playback recovers on hover without marking complete");
        Command(Shortcut.Toggle);await Task.Delay(450);
        if(recovering||!Desktop.PassesMouse(hwnd))throw new Exception("Motion did not restore passthrough");
        Seek(39);
        for(int i=0;i<40&&!s.SeriesFor(guide).Done.Contains(guide.Part);i++)await Task.Delay(100);
        await Task.Delay(400);
        TestLog($"PiP ended {s.Active} time={time} paused={paused} grip={grip.IsVisible} passthrough={Desktop.PassesMouse(hwnd)}");
        if(!s.SeriesFor(guide).Done.Contains(guide.Part)||!grip.IsVisible||Desktop.PassesMouse(hwnd))
            throw new Exception("Final part left controls inaccessible");
        if(!closePip.IsVisible||!Equals(compactPlay.Content,"重播"))throw new Exception("Missing replay or close action");
        TestLog("PASS final part restores controls");
        Command(Shortcut.Pip);await Task.Delay(150);
        if(pip||hud.IsVisible||Desktop.PassesMouse(hwnd)||!topbar.IsVisible)throw new Exception("Could not exit PiP");
        Command(Shortcut.Pip);through=true;Layer();await Task.Delay(200);
        if(!grip.IsVisible||Desktop.PassesMouse(hwnd))throw new Exception("Reopening a finished PiP relocked controls");
        TestLog("PASS exit and reopen finished PiP");
        P.Through=P.ForegroundOnly=true;GuardMouse(true,Now);Layer();
        if(Desktop.PassesMouse(hwnd))throw new Exception("Game foreground relocked finished player");
        compactPlay.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(750);
        if(paused||time>=2||recovering||!Desktop.PassesMouse(hwnd))throw new Exception("Replay failed");
        TestLog("PASS replay from start and restore passthrough");
        guide.PartTotal=2;s.SeriesFor(guide).SetDone(guide.Part,false);
        Seek(39);
        for(int i=0;i<40&&endedAt==0;i++)await Task.Delay(100);
        if(endedAt==0||recovering||grip.IsVisible)throw new Exception("Between-part transition interrupted");
        CheckPlayback(endedAt+3.1);
        if(!recovering||Desktop.PassesMouse(hwnd))throw new Exception("Missing fallback for stalled next part");
        TestLog("PASS normal part grace and fallback");
        UpdateLayout();
        closePip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!closed)throw new Exception("Close failed");
        TestLog("PASS close player directly after end");
    }
    async Task CheckOpening(CoreWebView2 core){
        await Task.Delay(1500);
        if(Environment.GetCommandLineArgs().Contains("--autoplay")){
            if(paused||time<.3)throw new Exception("Page autoplay was blocked with pause-on-open disabled");
            TestLog("PASS page autoplay allowed");
            return;
        }
        if(!paused||Math.Abs(time-6)>.2)throw new Exception($"Expected pause at saved position, got {time}, paused={paused}");
        await core.ExecuteScriptAsync("document.querySelector('video').play().catch(()=>{})");
        await Task.Delay(450);
        if(!paused||Math.Abs(time-6)>.2)throw new Exception("Delayed autoplay was not stopped");
        if(!Equals(playButton.Content,"播放")||!Equals(compactPlay.Content,"播放"))throw new Exception("Missing play action");
        TestLog("PASS open paused at saved position despite autoplay retries");
        Command(Shortcut.Toggle);await Task.Delay(550);
        await core.ExecuteScriptAsync("history.replaceState(null,'','?p=1&from=history')");
        Configure();await Task.Delay(500);
        if(paused||time<6.4)throw new Exception("Manual start did not persist");
        if(!Equals(playButton.Content,"暂停")||!Equals(compactPlay.Content,"暂停"))throw new Exception("Missing pause action");
        TestLog("PASS manual start survives same-part URL and config changes");
        await core.ExecuteScriptAsync("history.pushState(null,'','?p=2')");
        await Task.Delay(450);
        if(paused||openingScript!=null)throw new Exception("Reused player paused on new part");
        TestLog("PASS reused video plays through part change");
        core.Navigate("https://guide.test/index.html");
        for(int i=0;i<40;i++){
            await Task.Delay(150);
            if(core.Source=="https://guide.test/index.html"&&started&&!paused&&time>.4&&time<6)break;
        }
        if(!started||paused||time<.4||time>=6)throw new Exception("New document failed to continue");
        TestLog("PASS new document continues after initial manual start");
    }
    async Task CheckVideoLayout(CoreWebView2 core){
        await core.ExecuteScriptAsync("document.body.insertAdjacentHTML('afterbegin','<header>Page navigation</header>')");
        SwitchPip();
        await core.ExecuteScriptAsync("""
            (()=>{
              const v=document.querySelector('video'), c=document.createElement('canvas');
              c.width=640;c.height=360;
              v.srcObject=c.captureStream(10);v.muted=true;v.play();
              const g=c.getContext('2d');
              window.frameContext=g;
              window.frameTest=setInterval(()=>{g.fillStyle='#3489ba';g.fillRect(0,0,640,360)},100);
            })()
            """);
        for(int i=0;i<30&&!gotMap;i++)await Task.Delay(100);
        var ok=await core.ExecuteScriptAsync("""
            (()=>{
              const v=document.querySelector('video'),r=v.getBoundingClientRect();
              return v.videoWidth===640 && !v.paused && r.x===0 && r.y===0 &&
                Math.abs(r.width-innerWidth)<1 && Math.abs(r.height-innerHeight)<1 &&
                getComputedStyle(document.querySelector('header')).visibility==='hidden';
            })()
            """);
        if(!gotMap||!hud.IsVisible||hud.Map.Source==null||ok!="true")
            throw new Exception($"Reopened PiP failed, map={gotMap} video fills viewport={ok}");
        TestLog("PASS reopen with video frames, hidden web header and map crop");
        if(Environment.GetCommandLineArgs().Contains("--map-test")){
            if(ProbeMap!=(s.Active!=Profile.PlayerOnly))throw new Exception("FAIL incorrect automatic map mode");
            await core.ExecuteScriptAsync("""
                clearInterval(frameTest);
                window.frameTest=setInterval(()=>{
                  const g=frameContext;
                  g.fillStyle='#383034';g.fillRect(0,0,640,360);
                  g.strokeStyle='#e7cbad';g.lineWidth=3;g.beginPath();g.arc(116,89,64,0,2*Math.PI);g.stroke();
                  g.fillStyle='#00dcff';g.fillRect(110,84,6,10);
                  g.fillStyle='#ffcf10';g.fillRect(116,84,6,10);
                  document.querySelector('video').srcObject.getVideoTracks()[0].requestFrame();
                },100)
                """);
            for(int i=0;i<40&&MapSeries?.DetectedCrop==null;i++)await Task.Delay(100);
            if(s.Active==Profile.PlayerOnly?MapSeries?.DetectedCrop!=null:MapSeries?.DetectedCrop is not {Length:4} rect||
                Math.Abs(rect[0]+rect[2]/2-116d/640)>.01||Math.Abs(rect[2]-.21)>.02||ProbeMap)
                throw new Exception("FAIL shifted map in game "+s.Active);
            TestLog("PASS shifted map or manual-only in profile "+s.Active);
            var album=s.SeriesFor(guide);
            double[] manual=[.2,.1,.25,.44];
            album.CalibrateMap(guide,manual,true);ApplyCrop("test");
            await Task.Delay(350);
            if(ProbeMap||hud.Map.Source is not BitmapSource {PixelWidth:160})throw new Exception("FAIL shared crop");
            TestLog("PASS shared manual crop in actual PiP");
            string[] insets=Zen?["zenInset"]:Rail?["railInset"]:s.Active==Profile.Endfield?["endfieldInset","reward"]:[];
            double[]? previousInset=null;
            foreach(string insetName in insets){
                if(!File.Exists($"fixture/{insetName}.png"))continue;
                await core.ExecuteScriptAsync($$"""
                    clearInterval(frameTest);
                    window.guideInset=new Image();
                    guideInset.onload=()=>window.frameTest=setInterval(()=>{
                      frameContext.drawImage(guideInset,{{(Zen?"3,616,599,338":Rail?"5,630,561,317":"3,608,588,331")}},0,0,640,360);
                      document.querySelector('video').srcObject.getVideoTracks()[0].requestFrame();
                    },100);
                    guideInset.src='/{{insetName}}.png'
                    """);
                await Task.Delay(400);
                album.MapCrop=null;
                album.DetectedCrop=insetName=="endfieldInset"?[.035,.066,.099,.176]:null;
                ApplyCrop("test");
                for(int i=0;i<50&&ProbeMap;i++)await Task.Delay(100);
                await Task.Delay(250);
                if(album.DetectedCrop is not {} expanded||expanded[2] is <.28 or >.35||
                    (Zen?expanded[0]<.64:expanded[0]>.02)||hud.Map.Source is not BitmapSource {PixelWidth:>=179 and <=224})
                    throw new Exception("FAIL enlarged map in actual player "+JsonSerializer.Serialize(album.DetectedCrop));
                if(previousInset!=null&&!VideoMapDetector.Consistent(previousInset,expanded))
                    throw new Exception("FAIL inconsistent crops between scenes");
                previousInset=expanded;
                TestLog("PASS author-enlarged map in actual player "+insetName+" "+JsonSerializer.Serialize(expanded));
            }
        }else if(s.Active==0&&File.Exists("fixture/pair.png")){
            async Task ExpectSide(int side,string message){
                for(int i=0;i<40;i++){
                    if(hud.Map.Source is BitmapSource image&&image.PixelWidth==side&&image.PixelHeight==side){
                        TestLog("PASS "+message);return;
                    }
                    await Task.Delay(100);
                }
                throw new Exception($"FAIL {message}, actual {hud.Map.Source?.Width}");
            }
            void Choose(string label)=>grip.ContextMenu!.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,"本 P 截取范围 · "+label)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Choose("自动识别");
            await core.ExecuteScriptAsync("""
                clearInterval(frameTest);
                window.frameTest=setInterval(()=>{
                  const g=frameContext;
                  g.fillStyle='#554422';g.fillRect(0,0,640,360);
                  g.fillStyle='#00dfff';g.beginPath();g.moveTo(55,37);g.lineTo(51,45);g.lineTo(59,45);g.fill();
                  document.querySelector('video').srcObject.getVideoTracks()[0].requestFrame();
                },100)
                """);
            await ExpectSide(72,"native Genshin map");
            await core.ExecuteScriptAsync("""
                clearInterval(frameTest);
                const inset=new Image();
                inset.onload=()=>window.frameTest=setInterval(()=>{
                  frameContext.drawImage(inset,4,318,542,305,0,0,640,360);
                  document.querySelector('video').srcObject.getVideoTracks()[0].requestFrame();
                },100);
                inset.src='/pair.png'
                """);
            for(int i=0;i<60&&MapSeries?.DetectedCrop==null;i++)await Task.Delay(100);
            if(MapSeries?.DetectedCrop is not {} learned||learned[2]<.28||learned[2]>.34)
                throw new Exception("FAIL enlarged guide boundary not learned");
            await ExpectSide((int)Math.Ceiling(learned[2]*640),"enlarged guide detected from actual screenshot");
            Choose("游戏原尺寸");
            await Task.Delay(1500);
            await ExpectSide(72,"manual native crop wins");
            Choose("左上放大图");
            await ExpectSide(192,"manual enlarged crop");
        }
        SwitchPip();await Task.Delay(300);
        if(hud.IsVisible||await core.ExecuteScriptAsync("getComputedStyle(document.querySelector('header')).visibility==='visible'")!="true")
            throw new Exception("Failed to restore full page");
        TestLog("PASS restore web page and hide overlay");
    }
    async Task TestWorldMap(Action<bool,string> check){
        void Frames(GameView view){for(int i=0;i<4;i++)ObservePage(view);}
        var saved=(P.Combat,P.Pause,P.Fade,P.Alpha,s.Opacity,P.FollowMenus);
        P.Combat=P.Pause=P.Fade=true;P.Alpha=0;s.Opacity=.65;P.FollowMenus=false;Layer();
        bool Visible()=>Desktop.Alpha(hwnd)==(int)(255*s.Opacity)&&hud.Panel.IsVisible&&!pages.Hidden&&!fight.Active;
        foreach(bool key in new[]{true,false}){
            Frames(GameView.Exploration);
            mapTransition.Poll(key,!key,!key,Now);
            Frames(GameView.SystemPage);await Task.Delay(200);
            check(!paused&&Visible()&&!pagePaused,"map opening animation "+(key?"M":"click"));
            Frames(GameView.WorldMap);Frames(GameView.SystemPage);await Task.Delay(200);
            check(!paused&&Visible()&&worldMap,"map controls briefly obscured");
            mapTransition.Poll(false,false,false,Now);
        }
        Frames(GameView.Exploration);Frames(GameView.SystemPage);await Task.Delay(350);
        check(paused&&pagePaused&&Desktop.Alpha(hwnd)==0,"ordinary menu still pauses and hides");
        ObservePage(GameView.WorldMap);await Task.Delay(350);
        check(!paused&&Visible()&&!pagePaused,"menu to map restores immediately");
        Frames(GameView.Exploration);
        for(int i=0;i<3;i++)if(fight.Tick(Now,true,true,false,3)==1)EnterCombat();
        await Task.Delay(350);
        check(paused&&byUs&&Desktop.Alpha(hwnd)==0,"combat hides before map");
        double position=time;
        Frames(GameView.WorldMap);await Task.Delay(400);
        check(!paused&&Visible()&&!byUs&&time>=position,"combat to map restores without rewind");
        Frames(GameView.Exploration);Command(Shortcut.Toggle);await Task.Delay(300);
        Frames(GameView.Dialogue);Frames(GameView.WorldMap);await Task.Delay(300);
        check(paused&&Visible(),"map respects manual pause after dialogue");
        Frames(GameView.Exploration);Command(Shortcut.Toggle);await Task.Delay(300);
        (P.Combat,P.Pause,P.Fade,P.Alpha,s.Opacity,P.FollowMenus)=saved;
        Layer();
    }
    async Task TestPages(Action<bool,string> check){
        void Enter(GameView view){
            for(int i=0;i<(Silver&&view==GameView.SystemPage?4:2);i++)ObservePage(view);
        }
        void World(){for(int i=0;i<3;i++)ObservePage(GameView.Exploration);}
        s.Opacity=.65;s.Captions=false;s.Hints=false;
        P.FollowMenus=false;
        Enter(GameView.WorldMap);await Task.Delay(280);
        check(!paused&&!pages.Hidden&&!pagePaused&&hud.Panel.IsVisible&&Desktop.Alpha(hwnd)==(int)(255*s.Opacity),"map keeps playback and opacity without narration");
        World();P.FollowMenus=true;
        Text("接下来我们传送到这个传送点",true,20,0);
        Enter(GameView.SystemPage);await Task.Delay(300);
        check(!pages.Hidden&&!paused&&follow.Active&&Desktop.Alpha(hwnd)==255,"guided menu plays fully opaque even with captions and hints off");
        ObservePage(GameView.Unknown);Enter(GameView.SystemPage);
        check(!pages.Hidden&&follow.Active&&!pagePaused,"nested guided menu stays visible");
        World();await Task.Delay(220);
        check(!follow.Active&&Desktop.Alpha(hwnd)==(int)(255*s.Opacity),"normal opacity on field return");
        if(Silver){
            ObservePage(GameView.SystemPage);ObservePage(GameView.SystemPage);
            ObservePage(GameView.Safe);Enter(GameView.SystemPage);await Task.Delay(200);
            check(!pages.Hidden&&!pagePaused&&follow.Active&&!paused,"safe opening and momentary menu misclassification");
            Enter(GameView.Safe);await Task.Delay(200);
            check(!paused&&follow.Active&&Desktop.Alpha(hwnd)==255,"safe keeps playing");
            Enter(GameView.Stealth);await Task.Delay(200);
            check(!paused&&follow.Active&&Desktop.Alpha(hwnd)==255,"stealth keeps playing");
            World();
        }
        P.FollowMenus=false;Text("打开地图",true,20,0);
        s.Opacity=1;s.Captions=s.Hints=true;
        P.PauseMenus=false;Enter(GameView.SystemPage);
        check(!pages.Hidden&&!paused,"menu opt-out");P.PauseMenus=true;
        P.PauseDialogue=false;Enter(GameView.Dialogue);
        check(!pages.Hidden&&!paused,"dialogue opt-out");P.PauseDialogue=true;
        Enter(GameView.SystemPage);await Task.Delay(420);
        check(Desktop.Alpha(hwnd)==0&&Desktop.PassesMouse(hwnd)&&paused&&pagePaused&&!hud.Panel.IsVisible,"menus pause and hide everything, pass mouse");
        P.FollowMenus=true;
        var position=time;
        ObservePage(GameView.Unknown);Enter(GameView.Dialogue);await Task.Delay(360);
        check(paused&&Math.Abs(time-position)<.2&&pages.Hidden&&pagePaused,"menu to dialogue with no playback");
        World();await Task.Delay(460);
        check(!paused&&time>=position&&Desktop.Alpha(hwnd)==255&&!Desktop.PassesMouse(hwnd)&&hud.Panel.IsVisible,"return to world at same position");
        Command(Shortcut.Toggle);await Task.Delay(350);
        Enter(GameView.WorldMap);await Task.Delay(200);
        check(paused&&!pages.Hidden&&!pagePaused,"map respects a manual pause");
        World();Enter(GameView.Dialogue);await Task.Delay(300);
        check(paused&&pages.Hidden&&!pagePaused,"dialogue preserves manual pause");
        World();await Task.Delay(350);
        check(paused&&Desktop.Alpha(hwnd)==255,"manual pause still held after dialogue");
        Command(Shortcut.Toggle);await Task.Delay(350);
        for(int i=0;i<3;i++)if(fight.Tick(Now,true,true,false,3)==1)EnterCombat();
        await Task.Delay(400);
        Enter(GameView.SystemPage);await Task.Delay(350);
        check(byUs&&paused&&!pagePaused&&Desktop.Alpha(hwnd)==0,"combat to menu hides the remaining 20%");
        World();await Task.Delay(350);
        check(byUs&&paused&&fight.Active&&Desktop.Alpha(hwnd)==51,"menu exit respects combat pause");
        EndCombat(false);await Task.Delay(400);
        check(!paused&&!fight.Active,"resume after combat only");
        through=true;Layer();Enter(GameView.Dialogue);await Task.Delay(400);
        check(paused&&pagePaused&&Desktop.Alpha(hwnd)==0,"dialogue automatic pause");
        Command(Shortcut.Toggle);await Task.Delay(420);Enter(GameView.Dialogue);
        check(!paused&&!pages.Hidden&&through&&Desktop.PassesMouse(hwnd)&&Desktop.Alpha(hwnd)==255,"manual unhide preserves passthrough and bypasses current page");
        World();through=false;Layer();
        await TestSmartPause(check);
    }
    async Task TestSmartPause(Action<bool,string> check){
        void Enter(GameView view){
            for(int i=0;i<4;i++)ObservePage(view);
        }
        var saved=(P.Combat,P.Pause,P.Fade,P.Resume,P.Alpha,s.Opacity);
        P.Combat=P.Pause=P.Fade=true;P.Resume=false;P.Alpha=0;s.Opacity=.65;Layer();
        var profile=JsonSerializer.Serialize(P);
        Enter(GameView.SystemPage);await Task.Delay(350);
        check(pagePaused&&paused&&Desktop.Alpha(hwnd)==0,"smart pause starts from a hidden menu");
        var beforeRelease=time;
        bool handled=false;
        Hot(hwnd,0x312,600+Shortcut.SmartPause,0,ref handled);
        check(handled,"smart pause Windows hotkey dispatch");
        await Task.Delay(400);
        check(smartPauseSuspended&&!pages.Hidden&&!pagePaused&&!paused&&time>=beforeRelease&&hud.Panel.IsVisible&&
            !Desktop.PassesMouse(hwnd)&&Desktop.Alpha(hwnd)==(int)(255*s.Opacity),"smart pause restores menu video and normal opacity without rewind");
        foreach(var view in new[]{GameView.SystemPage,GameView.Dialogue,GameView.Camera,GameView.Combat,GameView.Defense,GameView.ChallengeCombat})
            Enter(view);
        PreviewCombat();ApplySettings();await Task.Delay(300);
        check(!paused&&!pages.Hidden&&!fight.Active&&!MonitorAttacks&&JsonSerializer.Serialize(P)==profile,"smart pause bypasses all automated states without changing profile");
        Command(Shortcut.SmartPause);Enter(GameView.Dialogue);await Task.Delay(350);
        check(!smartPauseSuspended&&paused&&pagePaused&&pages.Hidden,"smart pause re-enables dialogue in place");
        Command(Shortcut.SmartPause);await Task.Delay(350);
        check(!paused&&!pages.Hidden&&hud.Panel.IsVisible,"smart pause releases dialogue pause");
        Command(Shortcut.SmartPause);Enter(GameView.Exploration);
        for(int n=0;n<3;n++)if(fight.Tick(Now,true,true,false,3)==1)EnterCombat();
        await Task.Delay(350);
        check(paused&&byUs&&Desktop.Alpha(hwnd)==0,"smart pause starts from zero opacity battle");
        Command(Shortcut.SmartPause);await Task.Delay(400);
        check(!paused&&!fight.Active&&!byUs&&Desktop.Alpha(hwnd)==(int)(255*s.Opacity)&&!Desktop.PassesMouse(hwnd),
            "smart pause releases combat even when automatic resume is disabled");
        Command(Shortcut.Toggle);await Task.Delay(350);
        Command(Shortcut.SmartPause);Command(Shortcut.SmartPause);await Task.Delay(300);
        check(paused&&smartPauseSuspended&&JsonSerializer.Serialize(P)==profile,"smart pause preserves manual pause and profile");
        Command(Shortcut.SmartPause);Command(Shortcut.Toggle);await Task.Delay(350);
        (P.Combat,P.Pause,P.Fade,P.Resume,P.Alpha,s.Opacity)=saved;Layer();
    }
    async Task TestPip(CoreWebView2 core){
        void Check(bool pass,string title){
            if(!pass)throw new Exception("FAIL "+title);
            TestLog("PASS "+title);
        }
        if(!Supported)P.Compass=true;
        if(s.Active==Profile.PlayerOnly){
            P.Compass=P.RoundInset=P.SquareCompass=true;
            P.Pip[2]=490;P.MapSize=210;
        }
        SwitchPip();await Task.Delay(350);
        Check(hud.IsVisible&&hud.Panel.Children.OfType<CompassBadge>().Count(b=>b.IsVisible&&b.ActualWidth>6)==4,"real PiP overlay opens with four visible badges");
        const string bar="document.querySelector('#lumoway-progress')";
        Check(await core.ExecuteScriptAsync(bar+"===null")=="true","PiP scrubber hidden initially");
        SetHover(true);
        Check(await core.ExecuteScriptAsync(bar+"?.shadowRoot.querySelector('input').max")=="\"40\"","hover shows PiP scrubber");
        await core.ExecuteScriptAsync("(()=>{const bar="+bar+".shadowRoot.querySelector('input');bar.value=10;bar.dispatchEvent(new Event('input'))})()");
        await Task.Delay(450);
        Check(Math.Abs(time-10)<1.5&&!paused,"scrub position without pausing");
        SetHover(false);
        Check(await core.ExecuteScriptAsync(bar+"===null")=="true","scrubber hides after leaving");
        double saved=time;
        time=guide.Duration-4.6;guide.PartTotal=2;
        Check(Ending().Contains("P2")&&Ending().Contains("5 秒"),"next part countdown");
        guide.PartTotal=1;
        Check(Ending().Contains("最后一 P"),"last part countdown");
        s.CenterPrompts=false;
        Check(Ending()==""&&!s.ShowHints&&!s.ShowCaptions,"master suppresses reminders and guidance");
        s.CenterPrompts=true;guide.PartTotal=0;time=saved;
        Check(Ending()==""&&s.ShowHints&&s.ShowCaptions,"leave ending window and restore preferences");
        if(s.Active==Profile.PlayerOnly){
            Check(!grip.ContextMenu!.Items.Contains(battleItem)&&!ProbeMap&&grip.ContextMenu.Items.Contains(subtitleItem)&&Width==490,"generic map command and PiP width without combat");
            Check(hud.Map.Clip is EllipseGeometry {RadiusX:105}&&hud.Panel.Children.OfType<CompassBadge>().Any(b=>b.IsVisible&&b.Child is TextBlock t&&t.Text=="上"),"generic round guide, relative directions");
            P.RoundInset=false;ResizePip(520);SaveSize();await Task.Delay(300);
            Check(hud.Map.Clip==null&&P.Pip[2]==520,"generic square guide and PiP resize");
            SwitchPip();return;
        }
        if(Rail||Zen||FieldGame)Check(grip.ContextMenu!.Items.Contains(battleItem)&&guide.Game==s.Active&&guide.Crop.SequenceEqual(Guide.DefaultCrop(s.Active,guide.Id))&&
            hud.Panel.Children.OfType<CompassBadge>().Any(b=>b.IsVisible&&b.Child is TextBlock t&&t.Text=="上"),"relative compass, controls and crop");
        if(Silver)Check(grip.ContextMenu!.Items.Contains(battleItem)&&guide.Game==Profile.Silver&&guide.Crop.SequenceEqual(Guide.DefaultCrop(Profile.Silver,guide.Id))&&
            hud.Panel.Children.OfType<CompassBadge>().Any(b=>b.IsVisible&&b.Child is TextBlock t&&t.Text=="上"),"silver controls, relative compass and guide crop");
        if(Rail||Zen||FieldGame){
            guide.Crop=[.11,.12,.15,.3];P.Map=false;
            ((MenuItem)grip.ContextMenu!.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(P.Map&&guide.Crop.SequenceEqual(Guide.DefaultCrop(s.Active,guide.Id)),"reset current guide crop");
            noticeUntil=0;
        }
        if(Silver){
            var menu=grip.ContextMenu!;
            ((MenuItem)menu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(guide.Crop.SequenceEqual(Guide.SilverCrop(true))&&P.Map,"switch to enlarged inset");
            ((MenuItem)menu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(guide.Crop.SequenceEqual(Guide.SilverCrop(false)),"switch back to original map");
            noticeUntil=0;
        }
        var overlayHandle=new System.Windows.Interop.WindowInteropHelper(hud).Handle;
        Check(Desktop.Protected(overlayHandle),"map and reminders protected at source creation");
        Desktop.Layer(hud,false,1,true);hud.EnsurePassive();
        Check(Desktop.Protected(overlayHandle),"repair overlay after style loss");
        double stamp=Now,originalHeight=Height;
        GuardMouse(true,stamp);Desktop.EnsureLayer(hwnd,PassMouse,TargetAlpha);
        Check(!P.ForegroundOnly&&!PassMouse&&!Desktop.PassesMouse(hwnd),"without registered escape keys PiP stays interactive");
        P.Through=P.ForegroundOnly=true;
        Check(JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!.Profiles[s.Active] is {Through:true,ForegroundOnly:true},"save profile-specific foreground mode");
        GuardMouse(true,stamp);Desktop.EnsureLayer(hwnd,PassMouse,TargetAlpha);
        Check(Desktop.Protected(hwnd)&&Height==originalHeight,"automatic game passthrough protects player and keeps layout");
        GuardMouse(false,stamp+.1);
        Check(PassMouse,"ignore transient foreground loss");
        ToggleThrough();Check(!PassMouse&&!Desktop.PassesMouse(hwnd),"temporary manual unlock");
        GuardMouse(true,stamp+.15);Check(!PassMouse,"respect manual unlock");
        ToggleThrough();Check(Desktop.Protected(hwnd),"hotkey can rearm protection");
        GuardMouse(false,stamp+1);Desktop.EnsureLayer(hwnd,PassMouse,TargetAlpha);
        Check(!Desktop.PassesMouse(hwnd)&&!through,"restore interactive player after focus loss");
        P.Through=false;
        GuardMouse(true,stamp+2);
        Check(!PassMouse,"disable automatic passthrough again");
        SetHover(true);UpdateLayout();
        Check(guide.Duration>0,"playback duration recorded");
        Check(grip.ContextMenu!.Items.Contains(subtitleItem)&&cropButton.IsVisible,"subtitle menu and crop in regular PiP");
        var originalHints=s.Hints;
        direction=Directions.Parse("小地图左下角");tipUntil=Now+5;
        caption="测试旁白";captionUntil=Now+5;
        subtitleItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Tick();
        Check(!s.Captions&&s.Hints==originalHints&&hud.DirectionVisible&&!hud.CaptionVisible,"turn off caption while keeping direction");
        Text("先往左走然后往右转",true,3,0);Tick();
        Check(!hud.CaptionVisible&&hud.DirectionVisible&&hud.SequenceText=="往左走  →  右转","route reminders without captions");
        captionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Tick();
        Check(hud.CaptionVisible&&hud.SequenceText.Length>0,"route and narration coexist");
        Check(s.Captions&&hud.DirectionVisible&&hud.CaptionVisible,"restore caption from full player");
        s.CenterPrompts=false;ApplyCaptionLabel();FlipCaptions();
        Text("往小地图右边走",true,5,0);Tick();
        Check(!hud.DirectionVisible&&!hud.CaptionVisible&&hud.SequenceText==""&&s.Captions&&s.Hints&&!subtitleItem.IsEnabled&&hud.Panel.Children.OfType<CompassBadge>().Any(b=>b.Highlight&&b.IsVisible),"master hides central cues and keeps compass highlight");
        s.CenterPrompts=true;ApplyCaptionLabel();
        ClearHints();Tick();Check(hud.SequenceText.Length==0,"seek clears route");
        ResizePip(100);SaveSize();UpdateLayout();
        Check(!cropButton.IsVisible&&moreButton.IsVisible,"collapse extra control in narrow PiP");
        Check(Width==300&&Math.Abs(Height-200.75)<1&&P.Pip[2]==300&&grip.ActualWidth>=299&&mini.ActualWidth>10,$"resize 300 and compact controls W={Width} H={Height} saved={P.Pip[2]} bar={grip.ActualWidth} time={mini.ActualWidth}");
        ResizePip(880);SaveSize();
        Check(Width==850&&P.Pip[2]==850,"resize 850");
        ResizePip(440);SaveSize();
        await core.ExecuteScriptAsync("let mask=document.createElement('div');mask.className='bili-mini-mask';mask.style='position:fixed;inset:0';document.body.append(mask)");
        await Task.Delay(400);
        Check(!login&&!paused,"ignore leftover mask while playing");
        if(Rail){
            P.Combat=true;P.Delay=1;
            void Sample(GameView v,int n=2){for(int i=0;i<n;i++)ObservePage(v);}
            Text("打开手机进入编队",true,20,0);
            Sample(GameView.SystemPage);await Task.Delay(240);
            Check(follow.Active&&!paused&&Desktop.Alpha(hwnd)==255,"rail guided phone remains visible");
            Sample(GameView.Combat);await Task.Delay(360);
            Check(!follow.Active&&paused&&byUs&&fight.Active&&Desktop.Alpha(hwnd)==51,"rail automatic turn battle");
            Sample(GameView.Unknown);await Task.Delay(1150);
            Check(paused&&fight.Active,"rail skill animation cannot resume");
            Sample(GameView.Exploration,3);await Task.Delay(1050);Sample(GameView.Exploration);
            await Task.Delay(370);
            Check(!paused&&!fight.Active&&Desktop.Alpha(hwnd)==255,"rail field resumes playback");
            Sample(GameView.Dialogue);await Task.Delay(340);Sample(GameView.Combat,3);await Task.Delay(320);
            Check(paused&&byUs&&!pagePaused&&fight.Active&&!pages.Hidden,"rail dialogue to combat pause ownership");
            Command(Shortcut.Toggle);await Task.Delay(350);Sample(GameView.Combat);
            Check(!paused&&!fight.Active&&fight.Ignore,"rail manual battle override");
            P.Combat=false;ResetFight();Sample(GameView.Exploration,3);
        }
        if(Zen||FieldGame){
            void Frames(GameView v,int n=3){for(int i=0;i<n;i++)ObservePage(v);}
            P.Combat=true;P.Delay=1;
            Frames(GameView.Camera);await Task.Delay(350);
            Check(pages.Hidden&&paused&&Desktop.Alpha(hwnd)==0,"zen independent camera hides and pauses");
            Frames(GameView.Exploration);await Task.Delay(350);
            Text("打开相机拍一张照",true,20,0);
            Frames(GameView.Camera);await Task.Delay(200);
            Check(follow.Active&&!paused&&Desktop.Alpha(hwnd)==255,"zen guided camera plays clearly");
            Frames(GameView.Exploration);Frames(GameView.Combat,12);await Task.Delay(225);
            Check(!fight.Active&&!paused,"zen passing enemies never pauses");
            pendingHit=true;ObservePage(GameView.Combat);
            Check(!fight.Active&&!paused,"zen isolated skill without energy change");
            pendingHit=true;ObservePage(GameView.Combat);await Task.Delay(360);
            Check(fight.Active&&byUs&&paused&&Desktop.Alpha(hwnd)==51,"zen active attacks pause and dim");
            Frames(GameView.SystemPage);Frames(GameView.Unknown);await Task.Delay(1150);
            Check(fight.Active&&pages.Hidden&&paused,"zen menu and loading keep pause");
            Frames(GameView.Combat);await Task.Delay(180);
            Check(fight.Active&&!pages.Hidden&&paused&&Desktop.Alpha(hwnd)==51,"zen returns to combat, no premature play");
            Frames(GameView.Exploration);await Task.Delay(1070);Frames(GameView.Exploration);await Task.Delay(370);
            Check(!paused&&!fight.Active&&Desktop.Alpha(hwnd)==255,"zen stable field resumes and restores");
            if(s.Active==Profile.Promilia&&File.Exists("fixture/promiliaBattle.png")&&File.Exists("fixture/promilia005.jpg")){
                GameView Screen(string name)=>pageProbe.FromImage(new BitmapImage(new Uri(Path.GetFullPath("fixture/"+name))),profile:s.Active);
                var arena=Screen("promiliaBattle.png");
                var field=Screen("promilia005.jpg");
                Check(arena==GameView.ChallengeCombat&&field==GameView.Exploration,"Promilia challenge and field classified");
                if(File.Exists("fixture/promiliaPhoto.png")){
                    var photo=Screen("promiliaPhoto.png");
                    Frames(photo,8);await Task.Delay(250);
                    Check(photo==GameView.Exploration&&!paused&&!pages.Hidden&&!fight.Active&&Desktop.Alpha(hwnd)==255,"Promilia photo challenge keeps playing");
                    P.Pip[2]=510;s.Opacity=.6;s.Step=9;s.Rate=1.25;
                    P.Map=false;s.CenterPrompts=false;ApplySettings();await Task.Delay(400);
                    Check(Width==510&&Desktop.Alpha(hwnd)==153&&!ReadMap&&!captionButton.IsEnabled&&rate==1.25&&
                        commandButtons.Any(x=>Equals(x.button.Content,"+9")),"live settings width opacity map prompts speed and skip label");
                    P.Pip[2]=440;s.Opacity=1;s.Step=5;s.Rate=1;P.Map=true;s.CenterPrompts=true;ApplySettings();await Task.Delay(350);
                    Check(Width==440&&Desktop.Alpha(hwnd)==255&&ReadMap&&captionButton.IsEnabled&&rate==1,"live settings restored");
                    var attack=Screen("promilia018.jpg");
                    pendingHit=true;ObservePage(field);ObservePage(attack);
                    Check(!fight.Active,"Promilia first attack needs two combo samples");
                    ObservePage(attack);await Task.Delay(350);
                    Check(fight.Active&&byUs&&paused&&Desktop.Alpha(hwnd)==51,"Promilia first attack before combo pauses and dims");
                    if(File.Exists("fixture/promiliaWheat.png")){
                        var wheat=Screen("promiliaWheat.png");
                        Frames(wheat);await Task.Delay(650);
                        ObservePage(attack);await Task.Delay(70);Frames(wheat);
                        Check(paused&&fight.Active,"Promilia wheat recovery respects configured delay");
                        await Task.Delay(520);Frames(wheat);await Task.Delay(420);
                        Check(!fight.Active&&!paused&&!byUs&&Desktop.Alpha(hwnd)==255&&hud.Panel.IsVisible,
                            "Promilia wheat recovery restores playback and opacity after one stray combat frame");
                        pendingHit=true;ObservePage(field);Frames(attack);await Task.Delay(350);
                        Check(paused&&fight.Active&&Desktop.Alpha(hwnd)==51,"Promilia combat rearms on next encounter");
                    }
                    P.Combat=false;ApplySettings();await Task.Delay(350);
                    Check(!fight.Active&&!paused&&Desktop.Alpha(hwnd)==255,"live settings disable combat releases automatic pause");
                    P.Combat=true;ApplySettings();Frames(field);
                    Frames(GameView.SystemPage);await Task.Delay(350);
                    P.PauseMenus=false;ApplySettings();await Task.Delay(350);
                    Check(!paused&&!pages.Hidden&&Desktop.Alpha(hwnd)==255,"live settings disable menus releases menu pause");
                    P.PauseMenus=true;ApplySettings();Frames(field);
                    Command(Shortcut.Toggle);await Task.Delay(350);Frames(GameView.Dialogue);
                    P.PauseDialogue=false;ApplySettings();await Task.Delay(350);
                    Check(paused&&!pages.Hidden&&!pagePaused,"live settings keep manual pause on dialogue opt-out");
                    P.PauseDialogue=true;ApplySettings();Frames(field);Command(Shortcut.Toggle);await Task.Delay(350);
                }
                if(File.Exists("fixture/promiliaBuildings.png")){
                    var buildings=Screen("promiliaBuildings.png");
                    Frames(buildings);await Task.Delay(380);
                    Check(paused&&pagePaused&&pages.Hidden&&!hud.Panel.IsVisible&&Desktop.Alpha(hwnd)==0,"Promilia building management pauses and hides");
                    if(File.Exists("fixture/promiliaSeeds.png")){
                        var seeds=Screen("promiliaSeeds.png");
                        Check(seeds==GameView.SystemPage,"Promilia seed inventory is not the adventure map");
                        Frames(seeds);await Task.Delay(380);
                        Check(paused&&pagePaused&&pages.Hidden&&!hud.Panel.IsVisible&&Desktop.Alpha(hwnd)==0,"Promilia buildings to seeds stays paused and hidden");
                        Frames(field);await Task.Delay(400);
                        Check(!paused&&!pages.Hidden&&hud.Panel.IsVisible&&Desktop.Alpha(hwnd)==255,"Promilia leaving seeds restores playback");
                        Frames(seeds);await Task.Delay(380);
                        Check(paused&&pagePaused&&pages.Hidden&&!hud.Panel.IsVisible&&Desktop.Alpha(hwnd)==0,"Promilia direct seed inventory pauses and hides");
                        Frames(buildings);await Task.Delay(380);
                        Check(paused&&pagePaused&&pages.Hidden&&Desktop.Alpha(hwnd)==0,"Promilia seeds to buildings stays paused and hidden");
                    }
                    Frames(field);await Task.Delay(400);
                    Check(!paused&&!pages.Hidden&&hud.Panel.IsVisible&&Desktop.Alpha(hwnd)==255,"Promilia leaving buildings restores playback");
                    Command(Shortcut.Toggle);await Task.Delay(350);
                    Frames(buildings);Frames(field);await Task.Delay(350);
                    Check(paused&&!pagePaused,"Promilia buildings preserve manual pause");
                    Command(Shortcut.Toggle);await Task.Delay(350);
                }
                P.Combat=false;Frames(arena);await Task.Delay(200);
                Check(!paused&&!fight.Active,"Promilia detection off keeps playing");
                P.Combat=true;ObservePage(GameView.Combat);ObservePage(arena);
                Check(!paused&&!fight.Active,"Promilia single challenge sample cannot pause");
                ObservePage(arena);await Task.Delay(350);
                Check(paused&&byUs&&fight.Active&&!pages.Hidden&&Desktop.Alpha(hwnd)==51,"Promilia challenge automatically pauses and dims");
                Frames(GameView.Unknown);await Task.Delay(1080);Frames(arena);
                Check(paused&&fight.Active,"Promilia effects cannot end combat");
                Command(Shortcut.Toggle);await Task.Delay(380);Frames(arena);
                Check(!paused&&fight.Ignore&&Desktop.Alpha(hwnd)==255,"Promilia respects manual play");
                Frames(field);await Task.Delay(1080);Frames(field);
                Frames(arena);await Task.Delay(350);
                Check(paused&&byUs&&fight.Active,"Promilia next challenge rearms");
                Frames(field);await Task.Delay(1080);Frames(field);await Task.Delay(400);
                Check(!paused&&!fight.Active&&Desktop.Alpha(hwnd)==255,"Promilia returns to normal playback");
            }
            if(s.Active==Profile.Endfield&&File.Exists("fixture/ship.png")&&File.Exists("fixture/reward.png")){
                GameView Screen(string name)=>pageProbe.FromImage(new BitmapImage(new Uri(Path.GetFullPath($"fixture/{name}.png"))),profile:s.Active);
                var ship=Screen("ship");
                var reward=Screen("reward");
                Frames(ship);await Task.Delay(200);
                Check(!paused&&ship==GameView.Exploration,"Endfield solo exploration continues");
                Frames(reward);await Task.Delay(350);
                Check(paused&&pagePaused&&Desktop.Alpha(hwnd)==0&&!hud.Panel.IsVisible,"Endfield reward selection pauses and hides");
                Frames(ship);await Task.Delay(350);
                Check(!paused&&!pages.Hidden&&Desktop.Alpha(hwnd)==255,"Endfield ship restores playback after reward selection");
                if(File.Exists("fixture/defense.png")){
                    var defense=Screen("defense");
                    P.Combat=false;Frames(defense);await Task.Delay(200);
                    Check(!paused&&!fight.Active,"Endfield defense respects detection off");
                    P.Combat=true;ObservePage(GameView.Combat);ObservePage(defense);
                    Check(!paused&&!fight.Active,"Endfield defense requires independent confirmation");
                    ObservePage(defense);await Task.Delay(340);
                    Check(paused&&byUs&&fight.Active&&!pages.Hidden&&Desktop.Alpha(hwnd)==51,"Endfield defense pauses and dims without attacks");
                    Command(Shortcut.Toggle);await Task.Delay(350);Frames(defense);
                    Check(!paused&&!fight.Active&&fight.Ignore&&Desktop.Alpha(hwnd)==255,"Endfield defense manual play lasts through encounter");
                    Frames(ship);await Task.Delay(1070);Frames(ship);
                    Frames(defense);await Task.Delay(340);
                    Check(paused&&byUs&&fight.Active,"Endfield defense rearms on next encounter");
                    Frames(ship);await Task.Delay(1070);Frames(ship);await Task.Delay(400);
                    Check(!paused&&!fight.Active&&Desktop.Alpha(hwnd)==255,"Endfield defense auto resumes on stable exploration");
                }
                var challenge=File.Exists("fixture/dungeon.png")?Screen("dungeon"):GameView.Combat;
                Frames(challenge);
                Check(challenge==GameView.Combat&&!fight.Active&&!paused,"Endfield challenge timer alone keeps playing");
                pendingHit=true;ObservePage(challenge);pendingHit=true;ObservePage(challenge);
                await Task.Delay(350);
                Check(paused&&byUs&&Desktop.Alpha(hwnd)==51,"Endfield repeated attacks in challenge pause and dim");
                Frames(reward);await Task.Delay(300);
                Check(paused&&pages.Hidden&&Desktop.Alpha(hwnd)==0,"Endfield challenge to reward stays paused");
                Frames(ship);
                Check(paused&&fight.Active&&!pages.Hidden,"Endfield reward exit waits for stable exploration");
                // Leaving the menu resets the combat timer. Continue sampling
                // the field at the same cadence as CheckPages.
                for(int n=0;n<12;n++){await Task.Delay(120);ObservePage(ship);}
                await Task.Delay(350);
                Check(!paused&&!fight.Active&&Desktop.Alpha(hwnd)==255,"Endfield return from challenge rewards resumes");
                P.Alpha=0;
                buttons=1;ObservePage(GameView.Unknown);ObservePage(challenge);
                Check(!fight.Active,"Endfield pre-existing hold needs confirmation");
                await Task.Delay(510);ObservePage(challenge);buttons=0;
                await Task.Delay(350);
                Check(paused&&byUs&&Desktop.Alpha(hwnd)==0&&Desktop.PassesMouse(hwnd),"Endfield combat at zero opacity passes clicks");
                Frames(ship);await Task.Delay(1070);Frames(ship);await Task.Delay(400);
                Check(!paused&&!fight.Active&&Desktop.Alpha(hwnd)==255&&!Desktop.PassesMouse(hwnd),"Endfield solo exit restores combat pause and mouse");
                P.Alpha=.2;
            }
            P.Combat=false;ResetFight();
        }
        if(!Supported){
            Check(!grip.ContextMenu!.Items.Contains(battleItem)&&ProbeMap,"basic game has video map without combat controls");
            Text("传送到这个传送点",true,20,0);
            Check(!follow.Active&&!fight.Active&&!paused,"basic profile keeps normal playback");
            SwitchPip();return;
        }
        await TestPages(Check);
        PreviewCombat();
        TestLog($"immediate alpha={Desktop.Alpha(hwnd)} target={TargetAlpha}");
        await Task.Delay(650);
        TestLog($"preview active={fight.Active} paused={paused} byUs={byUs} login={login} alpha={Desktop.Alpha(hwnd)}");
        Check(fight.Active&&paused&&byUs&&!login,"video paused in preview");
        Check(Desktop.Alpha(hwnd)==51,"window alpha 20% in preview");
        await Task.Delay(2900);
        Check(!fight.Active&&!paused&&!byUs&&Desktop.Alpha(hwnd)==255,"video playing and opaque after preview");
        Command(Shortcut.Toggle);await Task.Delay(450);
        PreviewCombat();EndCombat(false);await Task.Delay(450);
        Check(paused&&!byUs,"keep existing manual pause");
        await core.ExecuteScriptAsync("document.querySelector('.bili-mini-mask').textContent='扫码登录'");
        await Task.Delay(500);Check(login,"recognize paused login dialog");
        await core.ExecuteScriptAsync("document.querySelector('.bili-mini-mask').remove()");
        await Task.Delay(500);Check(!login,"dialog dismissed");
        Command(Shortcut.Toggle);await Task.Delay(500);
        double before=time;
        for(int n=0;n<3;n++)if(fight.Tick(Now,true,true,false,3)==1)EnterCombat();
        await Task.Delay(500);
        Check(paused&&byUs&&Desktop.Alpha(hwnd)==51,"attack pause and fade");
        EndCombat(true);await Task.Delay(650);
        Check(!paused&&!byUs&&time<before-1.5&&time>=before-3.5&&Desktop.Alpha(hwnd)==255,"rewind and play after combat");
        PreviewCombat();await Task.Delay(400);
        Command(Shortcut.Toggle);await Task.Delay(500);
        Check(!fight.Active&&!paused&&!byUs&&Desktop.Alpha(hwnd)==255,"manual override");
        through=true;Layer();await Task.Delay(200);
        Check(grip.Visibility==Visibility.Collapsed&&Desktop.Alpha(hwnd)==255,"through mode hides controls");
        P.Pause=false;
        PreviewCombat();await Task.Delay(500);
        Check(!paused&&Desktop.Alpha(hwnd)==51,"fade only with mouse passthrough");
        EndCombat(false);through=false;P.Pause=true;P.Fade=false;Layer();
        PreviewCombat();await Task.Delay(500);
        Check(paused&&byUs&&Desktop.Alpha(hwnd)==255,"pause only");
        EndCombat(false);P.Fade=true;await Task.Delay(450);
        SwitchPip();
    }
#endif
    async void BeginSmoke(CoreWebView2 core){
        try{
            core.IsMuted=true;
            bool online=Environment.GetCommandLineArgs().Contains("--site");
            if(!online){
#if DEBUG
                if(Environment.GetCommandLineArgs().Contains("--profile-test")){
                    var testCookie=(await core.CookieManager.GetCookiesAsync("https://guide.test/")).FirstOrDefault(c=>c.Name=="guide_profile_probe");
                    if(testCookie?.Value!="ok")throw new Exception("Shared profile check failed");
                    core.CookieManager.DeleteCookie(testCookie);
                    TestLog("PASS dedicated browser profile across account and player processes");
                }
#endif
                core.SetVirtualHostNameToFolderMapping("guide.test",Path.Combine(Environment.CurrentDirectory,"fixture"),CoreWebView2HostResourceAccessKind.DenyCors);
                if(s.PauseOnOpen)seekTo=6;
                core.Navigate("https://guide.test/index.html");
            }else core.Navigate("https://www.bilibili.com/video/BV1PyxQ6sEbH?p=3");
            for(int i=0;i<50&&!ready;i++)await Task.Delay(400);
            TestLog("ready "+ready+" "+core.DocumentTitle+" "+info.Text);
            TestLog(await core.ExecuteScriptAsync("JSON.stringify([...document.querySelectorAll('video')].map(v=>[v.videoWidth,v.duration,v.readyState,v.error?.message]))"));
            if(ready){
#if DEBUG
                if(!online&&Environment.GetCommandLineArgs().Contains("--jump-test")){await CheckJump();return;}
                if(!online&&(Environment.GetCommandLineArgs().Contains("--smart-test")||Environment.GetCommandLineArgs().Contains("--world-map-test"))){
                    Send(new{op="play",manual=true});await Task.Delay(1000);
                    SwitchPip();await Task.Delay(300);
                    void Verify(bool pass,string label){
                        if(!pass)throw new Exception("FAIL "+label);
                        TestLog("PASS "+label);
                    }
                    if(Environment.GetCommandLineArgs().Contains("--world-map-test"))await TestWorldMap(Verify);
                    else await TestSmartPause(Verify);
                    SwitchPip();Close();return;
                }
                if(!online&&Environment.GetCommandLineArgs().Contains("--pip-end")){
                    await CheckPipEnd();return;
                }
                if(!online&&Environment.GetCommandLineArgs().Contains("--map-test")){
                    P.Map=true;Send(new{op="play",manual=true});await Task.Delay(850);
                    await CheckVideoLayout(core);Close();return;
                }
                if(!online)await CheckOpening(core);
#endif
                Send(new{op="play",manual=true});await Task.Delay(850);
                P.Map=true;
                if(online)SwitchPip();else Configure();

                await Task.Delay(1200);
                if(online||Environment.GetCommandLineArgs().Contains("--smoke")){
                    TestLog(await core.ExecuteScriptAsync("JSON.stringify([location.pathname,location.search,innerWidth,innerHeight,document.querySelector('video')?.getBoundingClientRect().toJSON()])"));
                    Seek(18);
                    for(int turn=0;turn<24&&(time<18.35||paused);turn++)await Task.Delay(250);
                    if(login){TestLog("B站登录弹窗已识别，需在网页处理");Close();return;}
                    TestLog($"position before toggle {time}, paused={paused}");
                    Command(Shortcut.Toggle);await Task.Delay(550);
                    double origin=time;
                    if(!paused||origin<15)throw new Exception($"Failed to pause at {time}");
                    long watched=followTime.TotalMs;
                    async Task Skip(int cmd,int count,double delta){
                        for(int n=0;n<count;n++)Command(cmd);
                        await Task.Delay(750);
                        TestLog($"skip {delta:+#;-#} from {origin} to {time}, paused={paused}");
                        if(!paused||Math.Abs(time-origin-delta)>.3)throw new Exception("Incorrect seek");
                        origin=time;
                    }
                    await Skip(Shortcut.Back,1,-s.Step);
                    await Skip(Shortcut.Forward,2,s.Step*2);
                    await Skip(Shortcut.Back,1,-s.Step);
                    if(!online){
                        if(watched<1500||followTime.TotalMs!=watched)throw new Exception($"Follow time changed while seeking: {watched} / {followTime.TotalMs}");
                        TestLog("PASS normal player follow time excludes paused seeks");
                    }
                    Command(Shortcut.Toggle);
                    for(int turn=0;turn<20&&(paused||time<=origin);turn++)await Task.Delay(250);
                    TestLog("after toggle "+await core.ExecuteScriptAsync("JSON.stringify([...document.querySelectorAll('video')].map(v=>[v.currentTime,v.readyState,v.paused,v.seeking,v.error?.message]))"));
                    if(paused||time<=origin)throw new Exception("Resume failed");
                    TestLog("PASS playback buttons");
                    if(!online){
#if DEBUG
                        await TestPip(core);
#endif
                        Seek(39);
                        for(int t=0;t<20&&!s.SeriesFor(guide).Done.Contains(guide.Part);t++)await Task.Delay(150);
                        if(!s.SeriesFor(guide).Done.Contains(guide.Part))throw new Exception("Missing finished flag");
                        TestLog("PASS ended event");
                    }else await Task.Delay(1800);
                }else await Task.Delay(2600);
                TestLog("t="+time+" audio="+gotAudio+" map="+gotMap+" "+direction);
                Send(new{op="pause"});await Task.Delay(400);TestLog("paused="+paused);
                Seek(1);await Task.Delay(600);TestLog("seek="+time);
#if DEBUG
                if(!online&&Environment.GetCommandLineArgs().Contains("--smoke"))await CheckVideoLayout(core);
#endif
                if(online){TestLog($"duration={guide.Duration}, total={guide.PartTotal}");SwitchPip(); TestLog("returned="+!pip);}
            }else throw new Exception("Video did not become ready");
            TestLog("done");
        }catch(Exception e){TestLog(e.ToString());Application.Current.Shutdown(1);return;}
        Close();
    }
}
partial class Main {
    public void CheckKeys(){
        static void Check(bool pass,string name){
            if(!pass)throw new Exception("FAIL "+name);
            File.AppendAllText("keys.log","PASS "+name+Environment.NewLine);
        }
        File.WriteAllText("keys.log","");
        var a=new Settings{Keys=[Key.F6,Key.F7,Key.F8,Key.F9,Key.F10,Key.F11,Key.F12,Key.F5],Active=3};
        a.NormalizeShortcuts();
        Check(a.Active==3&&a.Bindings.SequenceEqual(Shortcut.Defaults()),"default migration");
        a.Keys=[Key.F7,Key.F6,Key.F8,Key.F9,Key.F10,Key.F11,Key.F12,Key.F5];
        a.NormalizeShortcuts();
        Check(a.Bindings[0]==new Shortcut(Key.F7)&&a.Bindings[1]==new Shortcut(Key.F6)&&a.Bindings[8]==new Shortcut(Key.V),"user overrides survive");
        a.Bindings[2]=new Shortcut(Key.R,ModifierKeys.Alt|ModifierKeys.Shift);
        var read=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(a))!;
        read.NormalizeShortcuts();
        Check(read.Bindings.SequenceEqual(a.Bindings),"shortcut roundtrip");
        Check(!new Shortcut(Key.A,ModifierKeys.None).Supported()&&new Shortcut(Key.F1,ModifierKeys.None).Supported(),"bare keys");
        var h=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        foreach(var cmd in Shortcut.Frequent){
            var shortcut=Shortcut.Defaults()[cmd];Check(shortcut.CanRegister(h),"Windows registration "+shortcut);
        }
        var side=new SideButtons();List<int> calls=[];
        foreach(int mask in new[]{0,1,1,1,0,2,0})side.Poll(true,mask,0,1,calls.Add);
        side.Poll(false,0,0,1,calls.Add);side.Poll(true,2,0,1,calls.Add);
        Check(calls.SequenceEqual(new[]{0,1}),"side buttons debounce & focus");
    }
    public async Task CheckLibrary(){
        void Check(bool pass,string name){
            File.AppendAllText("keys.log",(pass?"PASS ":"FAIL ")+name+Environment.NewLine);
            if(!pass)throw new InvalidOperationException(name);
        }
        void Picture(string name){
            UpdateLayout();
            var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render((Visual)Content);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using var stream=File.Create(name+".png");png.Save(stream);
        }
        var g=new Guide{Game=0,Id="BV1PyxQ6sEbH?p=3",Time=207};
        var a=s.SeriesFor(g);a.Star=true;
        Check(await a.Refresh()&&a.Parts.Count==23,"P1-P23 fetched");
        a.SetDone(1,true);a.SetDone(3,true);
        Check(a.Count==2&&a.Parts.Count-a.Count==21,"count ignores gap");
        a.SetDone(3,false);s.Guides.Insert(0,g);s.Active=1;
        var other=s.SeriesFor(new Guide{Game=1,Id=g.Id});
        Check(a.Next(s.Guides)==3&&other!=a&&other.Count==0,"game isolation and resume P3");
        s.Save();var restored=Settings.Load();var restoredItem=restored.SeriesFor(g);
        Check(restoredItem.Star&&restoredItem.Count==1&&restoredItem.Next(restored.Guides)==3&&restored.Guides.First(restoredItem.Matches).Time==207,"restore after restart");
        OpenShelf();Picture("shelf");
        OpenShelf(a);Picture("parts");
        a.FinishAll();completedTab=true;OpenShelf();Picture("complete");
        Check(a.Complete&&a.Count==23,"archive series");
        a.Restore();Check(!a.Complete&&a.Count==1&&a.Next(s.Guides)==3,"restore partial progress");
        a.SetDone(3,true);Check(a.Next(s.Guides)==4,"continue next");
        for(int i=4;i<=23;i++)a.SetDone(i,true);
        Check(a.Next(s.Guides)==2&&!a.Complete,"find unfinished earlier P");
        a.SetDone(2,true);Check(a.Complete,"auto archive");
    }
#if DEBUG
    public void CheckThemes(){
        using var report=new StreamWriter("themes.log"){AutoFlush=true};
        void Check(bool ok,string name){
            if(!ok)throw new Exception(name);report.WriteLine("PASS "+name);
        }
        IEnumerable<DependencyObject> Tree(DependencyObject obj){
            yield return obj;
            foreach(var child in LogicalTreeHelper.GetChildren(obj).OfType<DependencyObject>())
                foreach(var desc in Tree(child))yield return desc;
        }
        void Picture(string name,int width=1074,int height=761){
            shell.HorizontalAlignment=HorizontalAlignment.Left;shell.VerticalAlignment=VerticalAlignment.Top;
            shell.Width=width;shell.Height=height;shell.UpdateLayout();
            if(Math.Abs(shell.ActualWidth-width)>.5||Math.Abs(shell.ActualHeight-height)>.5)throw new Exception("Unexpected theme test size");
            var links=nav.Children.OfType<Button>().ToArray();
            Check(links.Length==5+Settings.Games.Length&&navScroll.ComputedVerticalScrollBarVisibility!=Visibility.Visible&&
                navScroll.ScrollableHeight==0&&links.All(b=>{
                    var bounds=b.TransformToAncestor(navScroll).TransformBounds(new Rect(b.RenderSize));
                    return b.IsVisible&&bounds.Top>=-.5&&bounds.Bottom<=navScroll.ActualHeight+.5&&bounds.Height>0;
                }),$"all sidebar buttons visible {name} {height} ({navScroll.ExtentHeight:F1}/{navScroll.ViewportHeight:F1})");
            if(endfield){
                var mark=Tree(page).OfType<TextBlock>().Single(t=>t.Text=="ENDFIELD");
                var bounds=mark.TransformToAncestor(shell).TransformBounds(new Rect(mark.RenderSize));
                var banner=page.Children[0] as Border;
                Check(skin.Asset=="Rossi.jpg"&&banner!=null&&!Tree(banner).OfType<TextBlock>().Any(t=>
                    t.Text.Contains("祀")||t.Text.Contains("洛茜")||t.Text=="SI"||t.Text.Contains("Rossi",StringComparison.OrdinalIgnoreCase)),
                    "Endfield illustration without nameplate "+name);
                var picture=Tree(page.Children[0]).OfType<Border>().Single(b=>b.Background is ImageBrush&&b.Clip is PathGeometry);
                var crop=((ImageBrush)picture.Background).Viewbox;
                bool Inside(double x,double y)=>picture.Clip.FillContains(new Point((x-crop.X)/crop.Width*picture.ActualWidth,y*picture.ActualHeight));
                Check(Inside(.40,.48)&&Inside(.53,.07)&&Inside(.80,.02)&&Inside(.98,.32)&&Inside(.93,.8),
                    "Endfield ears, stickers and hand visible "+name);
                Check(banner!=null&&banner.TransformToAncestor(shell).TransformBounds(new Rect(banner.RenderSize)).Contains(bounds),"Endfield stripe visible "+name);
            }
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bmp.Render(shell);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using var file=File.Create(name+".png");png.Save(file);
        }
        var old=s.Guides;var oldLibrary=s.Library;int game=s.Active;bool theme=s.GameThemes;
        try{
            s.Guides=[];s.Library=[];s.GameThemes=true;s.Active=0;ShowPage(-1);
            Check(Title.Contains("lumoway")&&Has(shell,"lumoway"),"lumoway window and sidebar");
            Check(wind&&appearance.IsVisible,"home theme");
            Picture("previous-height",1074,717);
            Picture("short-desktop",1074,680);
            Picture("wind-empty");
            Check(Has(nav,"暂未适配"),"unadapted game is labelled in themed navigation");
            Tree(page).OfType<TextBox>().First().Text="BV1PyxQ6sEbH";
            Picture("journey-link");
            Check(Has(page,"累计探索")&&Has(page,"今日探索")&&Has(page,"0小时00分00秒"),"empty welcome time");
            for(int i=0;i<Settings.Games.Length;i++){
                var time=s.TimeFor(i);
                time.TotalMs=90061000+i*3600000;
                time.TodayMs=1234000+i*1000;
                time.Day=DateOnly.FromDateTime(DateTime.Now);
            }
            Check(icons.Value.Length==Settings.Games.Length&&icons.Value.All(image=>image.IsFrozen&&image.PixelWidth==128&&image.PixelHeight==128),"all sidebar portraits loaded and cached");
            for(int i=0;i<Settings.Games.Length;i++){
                var tile=Portrait(i,31);
                Check(tile.Background is ImageBrush brush&&brush.ImageSource==icons.Value[i],"portrait "+portraits[i]+" "+Settings.Games[i]);
            }
            s.Guides=[
                new(){Game=0,Id="BV1PyxQ6sEbH?p=3",Time=286,Title="【原神一条龙全收集】至冬 7.2 · 晶树溶洞  |  超长视频标题演示，包含路线与探索点位",Marks=[new(22,"冒险")]},
                new(){Game=0,Id="BV1PyxQ6sEbH?p=1",Time=30,Title="同一合集先前分 P"},
                new(){Game=0,Id="BV1234567890?p=2",Time=1200,Duration=1486,PartTotal=5,Title="【原神】蒙德风神瞳收集路线"}
            ];
            Check(Recent().Length==2&&Recent()[1].Part==2,"latest per series");
            Check(ProgressOf(s.Guides[0],null)==(1002,23,0),"offline example does not count skipped parts");
            var demoSeries=new Series{Parts=["a","b","c"],Done=[2,3,8],Durations=[50,80,125]};
            Check(ProgressOf(s.Guides[0],demoSeries)==(125,3,2),"catalog duration and explicit completion");
            Check(ProgressOf(s.Guides[2],null)==(1486,5,0),"live player duration");
            Check(ProgressOf(new Guide{Id="BV1234567890?p=1"},null)==(0,0,0),"unknown duration has no guessed percentage");
            (double?,double?) MeasureProgress(Guide g,Series? item)=>Ratios(g,ProgressOf(g,item));
            var album=s.SeriesFor(s.Guides[2]);album.Star=true;album.Parts=["P1","P2","P3","P4","P5"];album.Done=[1,3,6];
            Check(MeasureProgress(s.Guides[2],album)==(.4,1200d/1486),"two independent progress values, gaps and invalid marks");
            album.FinishAll();
            Check(MeasureProgress(s.Guides[2],album)==(1d,1200d/1486),"rewatching completed part preserves time");
            album.Restore();
            Check(MeasureProgress(new Guide{Id="BV0123456789?p=2"},null)==(null,null),"missing totals have no percentage");
            Check(MeasureProgress(new Guide{Id="BV0123456789?p=1",Duration=60,Time=64,PartTotal=1},null)==(0d,1d),"clamped time without false completion");
            OpenShelf();Picture("collection");OpenShelf(album,2);Picture("parts");
            ShowPage(-1);Picture("wind-home");Picture("wind-small",879,581);Picture("wind-wide",1680,930);
            appearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var stored=Settings.Load();
            Check(!wind&&!stored.GameThemes&&stored.Guides[0].Time==286&&stored.Guides[0].Marks.Count==1,"classic survives reload, progress retained");
            Picture("classic");ShowPage(0);Check(!wind,"classic game settings");
            Check(Has(nav,"暂未适配"),"unadapted game is labelled in classic navigation");
            appearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(wind&&Settings.Load().GameThemes,"theme on again");Picture("wind-settings");
            bool Has(DependencyObject root,string name)=>Tree(root).OfType<TextBlock>().Any(t=>t.Text==name);
            void Click(DependencyObject root,string name)=>Tree(root).OfType<Button>()
                .Single(b=>Equals(b.Content,name)||Has(b,name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Click(nav,"我的旅程");
            Check(Has(page,"原神")&&!Tree(page).OfType<TextBlock>().Any(t=>t.Text.Contains("原神   /   蒙德")),"Genshin label");
            string[] prefixes=["wind","rail","street","alf","ruby","rossi","sela","orange"];
            string[] greetings=["旅行者","开拓者","绳匠","侦探","星临者","管理员","蚀务官","探索者"];
            string[] routes=["","匹诺康尼 · 黄金的时刻 宝箱与折纸小鸟","六分街 · 遗失的小卡格车与喵吉长官徽章",
                "街区探索 · 钟楼与河岸的线索","原野探索 · 奇波与沿途宝箱","武陵 · 探索路线与资源收集","街区巡查 · 隐藏区域与收集路线","海风与灯塔 · 海岸宝箱收集路线"];
            Check(prefixes.Length==Settings.Games.Length&&journeys.Length==prefixes.Length,"all profiles have welcome art");
            for(int i=1;i<prefixes.Length;i++){
                string title=Settings.Games[i],prefix=prefixes[i];
                Click(nav,title);Check(wind&&themeId==i&&s.Active==i-1,"preview without profile change "+i);
                if(i==Profile.PlayerOnly){
                    Check(Has(nav,"任意游戏 · 自由配置")&&Has(nav,"百搭小窗")&&skin.Asset=="OrangeSoda.png","orange navigation and banner");
                    Check(Tree(page).OfType<TextBlock>().Any(t=>t.Text.Contains("暂不支持游戏专属智能识别")),"generic preview explains limits");
                    Picture("orange-settings-small",879,581);
                }
                if(i is Profile.Silver or Profile.Rail or Profile.Zen or Profile.Promilia or Profile.Endfield){
                    Check(Has(page,"打开菜单时暂停")&&Has(page,"剧情自动暂停")&&Has(page,"显示四向文字")&&
                        Has(page,"方向文字")&&Has(page,"战斗时淡出画中画")&&Has(page,"战斗结束后回退"),prefix+" map, pages and combat settings");
                    Picture(prefix+"-settings-small",879,581);
                }
                Picture(prefix+"-settings");
                if(i==5)Picture(prefix+"-settings-wide",1680,930);
                if(i==5||i==6)Picture(prefix+"-settings-small",879,581);
                Click(page,"启用此配置");
                Check(current==-1&&themeId==i&&Has(page,title)&&Has(page,"打开 B 站攻略"),"enable opens themed home "+i);
                Check(Settings.Load().Active==i,"profile persisted "+i);
                Click(nav,"原神");Click(nav,"我的旅程");
                Check(wind&&s.Active==i&&themeId==i&&Has(page,title)&&Has(page,greetings[i]+"，欢迎回来"),"home follows active game "+i);
                Check(Recent().Length==0&&Has(page,"这段旅程还没开始")&&!Has(page,"推荐路线"),"no cross-game recommendation "+i);
                if(i==Profile.PlayerOnly)Check(Has(page,"今天想玩点什么？小橘陪你呀。"),"first welcome from Xiaoju");
                Picture(prefix+"-empty");Click(page,"去我的收藏    ›");
                Check(current==-5&&gameFilter==i,"filtered favorites "+i);
                var record=new Guide{Game=i,Id="BV1234567890?p=4",Time=428,Duration=1020,PartTotal=8,
                    Title=$"【{title}】{routes[i]}"};
                s.Guides.Add(record);
                var entry=s.SeriesFor(record);entry.Done=[1,2,3];entry.Star=true;
                Click(nav,"我的旅程");
                Check(Recent().Single()==record&&Has(page,record.Title)&&Has(page,"上次停在  P4   ·   07:08"),"per-game progress "+i);
                Check(Has(page,$"{25+i}小时01分01秒")&&Has(page,$"0小时20分{34+i}秒"),"per-game welcome time "+i);
                if(i==5){
                    Check(endfield&&shell.Background==fieldPaper.Value&&rail.Background==fieldRail.Value,"Endfield terrain");
                    Check(Has(page,"ENDFIELD")&&Tree(page).OfType<Button>().Any(b=>Equals(b.Content,"选择分 P"))&&Has(page,"继续探索")&&Has(page,"上次停在  P4   ·   07:08"),"Endfield header and progress");
                }
                if(i==6)Check(!endfield&&appearance.Template==UI.StandardButton&&rail.Background!=fieldRail.Value,"Endfield style cleared");
                Picture(prefix+"-home");Picture(prefix+"-small",879,581);Picture(prefix+"-wide",1680,930);
                Click(page,title);Check(!Has(page,"在小地图上显示攻略轨迹")&&!Has(page,"镜头偏向提醒"),"no Genshin trail in game "+i);Check(current==i&&s.Active==i,"banner opens own settings "+i);
                if(i==5)Picture("rossi-active-small",879,581);
                SwitchTheme();Click(nav,"我的旅程");Check(!wind&&s.Active==i&&Has(page,title),"classic "+i);
                if(i==Profile.PlayerOnly){
                    Check(Has(nav,"任意游戏 · 自由配置"),"classic two-line label");
                    Picture("orange-classic",879,581);
                }
                Check(Has(page,$"{25+i}小时01分01秒")&&Has(page,$"0小时20分{34+i}秒"),"classic welcome time "+i);
                if(i==5)Check(!endfield&&appearance.Template==UI.StandardButton&&!Has(page,"ENDFIELD"),"Endfield classic restored");
                SwitchTheme();Check(wind&&themeId==i,"theme restored "+i);
            }
            Click(nav,"原神");Check(!Has(page,"在小地图上显示攻略轨迹")&&!Has(page,"镜头偏向提醒"),"retired settings removed");Click(page,"启用此配置");
            Check(current==-1&&s.Active==0&&Has(page,"旅行者，欢迎回来")&&Has(page,"上次停在  P3   ·   04:46"),"enable Genshin returns to saved journey");
            Click(nav,"原神");Click(page,"停用适配");
            Check(current==0&&s.Active==7&&Settings.Load().Active==7,"disable stays on settings");
            Click(nav,"百搭小窗");
            Check(Has(page,"✓ 已启用")&&s.Active==Profile.PlayerOnly,"generic fallback stays enabled");
            s.Profiles[Profile.PlayerOnly].Map=true;ShowPage(Profile.PlayerOnly);Click(page,"高级设置   ▾");
            foreach(var name in new[]{"放大视频小地图","显示四向文字","游戏小地图形状","视频小地图形状","拖动调整","校准位置","画中画宽度","绑定进程名"})
                Check(Has(page,name)||Tree(page).OfType<Button>().Any(b=>Equals(b.Content,name)),"generic "+name);
            Check(!Has(page,"战斗自动暂停")&&!Has(page,"剧情自动暂停"),"no game detection on generic settings");
            Click(nav,"通用设置");
            Check(!Has(page,"鼠标穿透")&&!Has(page,"游戏前台自动穿透")&&!Has(page,"开启画中画时穿透鼠标"),"no global passthrough");
            for(int i=0;i<Settings.Games.Length;i++){
                ShowPage(i);UpdateLayout();
                var row=page.Children.Cast<UIElement>().Single(child=>Has(child,"鼠标穿透"));
                var toggle=Tree(row).OfType<System.Windows.Controls.Primitives.ToggleButton>().Single();
                var label=Tree(page).OfType<TextBlock>().Single(t=>t.Text=="穿透方式");
                var before=s.Profiles.Select(p=>p.Through).ToArray();
                bool original=before[i]==true;
                void Set(bool on){
                    toggle.IsChecked=on;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
                    before[i]=on;
                    Check(label.IsVisible==on&&Settings.Load().Profiles.Select(p=>p.Through).SequenceEqual(before),"isolated mouse switch "+i+" "+on);
                }
                Set(true);Click(page,"仅游戏前台");
                Check(Settings.Load().Profiles[i].ForegroundOnly,"foreground mode persists "+i);
                Click(page,"常驻");Set(false);
                if(original)Set(true);
            }
            ShowPage(-3);UpdateLayout();
            var promptLabel=Tree(page).OfType<TextBlock>().Single(t=>t.Text=="方向箭头与转向提醒");
            var master=Tree(page).OfType<System.Windows.Controls.Primitives.ToggleButton>().ElementAt(1);
            void SwitchPrompts(bool on){
                master.IsChecked=on;master.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));UpdateLayout();
                Check(s.CenterPrompts==on&&Settings.Load().CenterPrompts==on&&promptLabel.IsVisible==on,"prompt options visible and saved "+on);
            }
            SwitchPrompts(false);SwitchPrompts(true);
            Check(Tree(page).OfType<Button>().Any(b=>Equals(b.Content,"发布页  ↗")),"open latest GitHub release");
            Check(Tree(page).OfType<Button>().Any(b=>Equals(b.Content,"检查更新")),"check for updates");
            Click(nav,"百搭小窗");
            Picture("generic-settings");Picture("generic-small",879,581);
            var generic=s.Profiles[Profile.PlayerOnly];
            void Shape(string label,int row)=>Tree(page).OfType<Button>().Where(b=>Equals(b.Content,label)).ElementAt(row).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            bool round=generic.RoundInset,square=generic.SquareCompass;
            try{
                Shape("方形",0);Shape("圆形",1);
                var loaded=Settings.Load().Profiles[Profile.PlayerOnly];
                Check(loaded.RoundInset&&loaded.SquareCompass,"generic separate shapes saved");
                Shape("圆形",0);Shape("方形",1);
                Check(!generic.RoundInset&&!generic.SquareCompass,"generic shapes reversed");
            }finally{generic.RoundInset=round;generic.SquareCompass=square;}
            Click(nav,"原神");
            SwitchTheme();Click(page,"启用此配置");
            Check(current==-1&&!wind&&s.Active==0&&Has(page,"原神"),"enable with classic override");
            SwitchTheme();
            ShowPage(6);
            Check(Tree(page).OfType<TextBlock>().Any(t=>t.Text.StartsWith("暂未适配")),"Green Dream preview explains available functions");
            ShowPage(-4);Picture("shortcuts");
            ShowPage(-3);Picture("common");
            s.Profiles[0].Combat=true;
            ShowPage(0);Picture("combat-top",1140,860);
            scroll.ScrollToVerticalOffset(1000);Picture("combat-full",1140,860);
            scroll.ScrollToEnd();Picture("combat-end",1140,860);
            s.Profiles[Profile.PlayerOnly].Map=s.Profiles[Profile.PlayerOnly].Compass=true;
            ShowPage(Profile.PlayerOnly);Picture("manual-top",1140,860);
            scroll.ScrollToVerticalOffset(400);Picture("manual-full",1140,860);
            ShowPage(-1);Picture("journey-preview");
            foreach(int i in new[]{-1,-2,-3,-4,-5}){ShowPage(i);UpdateLayout();Check(wind,"theme shared page "+i);}
        }finally{s.Active=game;s.GameThemes=theme;s.Guides=old;s.Library=oldLibrary;s.Save();}
    }
#endif
    public void Capture(){
        foreach(int tab in new[]{-1,0,-3,-4,-2,6}){
            ShowPage(tab);UpdateLayout();
            var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render((Visual)Content);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using var stream=File.Create("view"+tab+".png");png.Save(stream);
        }
    }
}
