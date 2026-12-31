namespace GuideRunner;
internal static class Program {
    [STAThread] static int Main(string[] args){
        #if DEBUG
        if(args.Contains("--test")){
            try{
                using var report=new StreamWriter("voice-report.txt");
                report.AutoFlush=true;
                using var d=new Decoder();
                void Check(bool ok,string name){if(!ok)throw new Exception(name);report.WriteLine("PASS "+name);}
                Check(Guide.Parse("https://www.bilibili.com/video/BV1PyxQ6sEbH/?p=4&vd_source=etc")=="BV1PyxQ6sEbH?p=4","B站分P去跟踪参数");
                Check(Guide.Parse("https://not.bilibili.com/video/BV1PyxQ6sEbH")==null,"拒绝无关网址");
                var fight=new Fight();
                Check(fight.Tick(0,false,true,true,3)==0&&fight.Tick(.2,true,true,true,3)==0&&fight.Tick(3,false,true,true,3)==0,"路过怪物和单次技能不暂停");
                fight.Tick(5,true,true,false,3);fight.Tick(5.5,true,true,false,3);
                Check(fight.Tick(6,true,true,false,3)==1&&fight.Tick(7,false,true,false,3)==0&&fight.Tick(9.1,false,true,true,3)==-1,"主动输出、短间歇、移动恢复");
                fight.Override();Check(Enumerable.Range(1,6).All(i=>fight.Tick(10+i*.2,true,true,false,3)==0),"手动恢复后忽略连续攻击");
                var f=new HintFilter();
                f.Accept("看小地图左",false,true,0);
                Check(f.Poll(.18)==null,"不抢报左下的左");
                f.Accept("看小地图左下",false,true,.3);
                Check(f.Poll(.3)?.Index==5,"左下组合");
                Check(Directions.Parse("小地图上有个东西")==null&&Directions.Parse("不要往右边跑")==null&&Directions.Parse("从树的左边走")==null,"地标、否定和非方向语句");
                Check(Directions.Parse("把视角转向小地图右上角")?.Index==1&&Directions.Parse("西北方向",false)?.Index==-1,"固定和旋转地图");
                int mismatches=0;
                int[] wanted=[0,1,2,3,4,5,6,7,-2,-2,1,7,3,0,4,6,2,6,2,-2,-1,-2,5,2,5,2,5,5,1,2];
                var sw=Stopwatch.StartNew();
                for(int i=0;i<wanted.Length;i++){
                    var bytes=File.ReadAllBytes("voice"+i+".wav");
                    int start=System.Text.Encoding.ASCII.GetString(bytes).IndexOf("data")+8;
                    var b=bytes[start..].Concat(new byte[32000]).ToArray();
                    d.Reset();f.Reset();string recognized=""; int first=-1,actual=-2;var fired=new List<int>();
                    for(int j=0;j+2560<b.Length;j+=2560){
                        double now=j/32000d+.08;
                        d.Feed(b[j..(j+2560)],(s,end)=>{if(s.Length>=recognized.Length)recognized=s;f.Accept(s,end,true,now,d.QuietSeconds);});
                        if(f.Poll(now) is Hint hit){
                            fired.Add(hit.Index);actual=hit.Index;
                            if(first<0&&actual==wanted[i])first=j/32+80;
                        }
                    }
                    int last=b.Length-2;
                    while(last>0&&Math.Abs((int)BitConverter.ToInt16(b,last))<328)last-=2;
                    int tail=first-last/32;
                    if(actual!=wanted[i])mismatches++;
                    report.WriteLine($"{i} | {recognized} | {actual} vs {wanted[i]} | {first}/{bytes.Length/32} ms | {string.Join(",",fired)} | tail={tail}");
                }
                // Replay two separate instructions through one streaming decoder, including
                // revisions and endpoint notifications (no manual segmentation).
                d.Reset();
                var reminders=new RouteReminders();
                double stamp=0;
                bool ordered=false;
                string expected=args.Contains("--compass")?"东北  →  左下":args.Contains("--alternate")?"东北  →  往左下走":"右上  →  左下";
                foreach(int index in new[]{1,24}){
                    var bytes=File.ReadAllBytes("voice"+index+".wav");
                    int start=System.Text.Encoding.ASCII.GetString(bytes).IndexOf("data")+8;
                    var pcm=bytes[start..].Concat(new byte[32000]).ToArray();
                    for(int j=0;j+2560<pcm.Length;j+=2560){
                        stamp+=.08;
                        d.Feed(pcm[j..(j+2560)],(words,end)=>reminders.Accept(words,end,stamp,4));
                        string label=reminders.Visible(stamp);
                        if(label==expected)ordered=true;
                    }
                }
                Check(ordered,"连续语音依次提醒 "+expected+"，实际 "+reminders.Visible(stamp));
                Check(mismatches==0,$"方向回放错误 {mismatches}/{wanted.Length}");
                report.WriteLine(sw.Elapsed);
                return 0;
            }catch(Exception e){File.WriteAllText("test-error.txt",e.ToString());return 1;}
        }
        #endif
        try{
            var app=new Application();
            if(args.Contains("--self-check"))return PortableCheck.Run(app);
#if DEBUG
            if(args.Contains("--update-test"))return UpdateChecks.Run(app,args.Contains("--online-check"));
            if(args.Contains("--controls-test")){
                var main=new Main(true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000,Top=-4000};
                main.ContentRendered+=(_,_)=>{main.CheckInteractions();main.Close();};
                return app.Run(main);
            }
            if(args.Contains("--preview-test")){
                var main=new Main(true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000,Top=-4000};
                main.ContentRendered+=async(_,_)=>await main.CheckPreview();
                return app.Run(main);
            }
            if(args.Length==2&&args[0]=="--zen-replay"){SystemPages.ReplayZen(args[1]);return 0;}
            if(args.Contains("--page-test")){
                PageChecks.Run(args.Skip(1).ToArray());
                return 0;
            }
            if(args.Contains("--hud-test")){
                OverlayChecks.Run();
                return 0;
            }
            if(args.Contains("--account-test")){
                File.WriteAllText("account-test.log","");
                var account=new AccountWindow(true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-4000};
                account.Loaded+=async(_,_)=>await account.Probe();
                return app.Run(account);
            }
            if(args.Contains("--smoke")||args.Contains("--site")){
                File.WriteAllText("smoke.log","");
                var settings=new Settings{Active=args.Contains("--generic")?Profile.PlayerOnly:args.Contains("--zen")?Profile.Zen:args.Contains("--silver")?Profile.Silver:args.Contains("--rail")?Profile.Rail:0};
                int index=Array.IndexOf(args,"--profile-index");
                if(index>=0&&index+1<args.Length&&int.TryParse(args[index+1],out int game)&&game>=0&&game<Settings.Games.Length)settings.Active=game;
                if(args.Contains("--autoplay"))settings.PauseOnOpen=false;
                var p=new Player(settings,"BV1PyxQ6sEbH?p=1",null,true){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-4000};
                return app.Run(p);
            }
            #endif
#if DEBUG
            if(args.Contains("--keys-test")||args.Contains("--views")||args.Contains("--theme-test")){
                var test=new Main{ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000,Top=-4000};
                if(args.Contains("--theme-test")){test.Width=1760;test.MaxHeight=1100;test.Height=1000;}
                test.ContentRendered+=async(_,_)=>{if(args.Contains("--theme-test")){test.CheckThemes();test.Close();return;}if(args.Contains("--keys-test"))test.CheckKeys();test.Capture();if(args.Contains("--library-test"))await test.CheckLibrary();test.Close();};
                return app.Run(test);
            }
#endif
            using var instance=new Mutex(true,@"Local\GuideRunner.Desktop.01",out bool first);
            if(!first){MessageBox.Show("伴途已在运行，请从任务栏打开。","伴途");return 0;}
            if(!File.Exists(Path.Combine(AppContext.BaseDirectory,"WebView2","msedgewebview2.exe"))){
                try{ _=Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(); }
                catch(Microsoft.Web.WebView2.Core.WebView2RuntimeNotFoundException){
                    if(MessageBox.Show("播放视频需要 Microsoft Edge WebView2 运行时。现在打开微软下载页吗？安装后请重新启动伴途。",
                        "伴途",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
                        Process.Start(new ProcessStartInfo("https://developer.microsoft.com/microsoft-edge/webview2/"){UseShellExecute=true});
                    return 1;
                }
            }
            var w=new Main();
            if(args.Contains("--render")){
                w.ShowInTaskbar=false;w.ShowActivated=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-5000;w.Top=-4000;
                w.ContentRendered+=(_,_)=>{w.Capture();w.Close();};
            }
            else{
                if(args.Length==2&&args[0]=="--updated"&&Guid.TryParseExact(args[1],"N",out var updateId))_=UpdateFiles.Cleanup(updateId);
                w.EnableUpdates();
            }
            return app.Run(w);
        }catch(Exception ex){
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"startup-error.log"),ex.ToString());
            if(args.Length==0)MessageBox.Show(ex.Message,"伴途启动失败");
            return 2;
        }
    }
}