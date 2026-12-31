#if DEBUG
using System.IO.Compression;
using System.Security.Cryptography;
namespace GuideRunner;

internal static class UpdateChecks {
    internal static int Run(Application app,bool online){
        using var log=new StreamWriter("updates.log"){AutoFlush=true};
        void Check(bool ok,string name){
            log.WriteLine((ok?"PASS ":"FAIL ")+name);
            if(!ok)throw new InvalidOperationException(name);
        }
        var current=ReleaseFeed.Current;
        var version=new Version(current.Major,current.Minor+1,0);
        string sha=new string('a',64);
        var json=JsonSerializer.Serialize(new{
            tag_name="v"+version,body="测试更新说明",draft=false,prerelease=false,
            assets=new[]{
                new {name=$"Lumoway-{version}-win-x64.zip",size=999,id=1,digest="sha256:"+sha},
                new {name=$"Lumoway-update-0.6.0-{current}-to-{version}-win-x64.zip",size=123,id=2,digest="sha256:"+sha}
            }
        });
        var next=ReleaseFeed.Parse(json,current,false)!;
        var main=new Main(true){ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Top=-5000,Left=-5000};
        int calls=0,requests=0;
        var feed=new TaskCompletionSource<AppRelease?>(TaskCreationOptions.RunContinuationsAsynchronously);
        main.fetchRelease=(_,_)=>{calls++;return feed.Task;};
        main.EnableUpdates();
        static Button ButtonFor(Window w,string label){
            var stack=((StackPanel)w.Content).Children.OfType<StackPanel>().Single();
            return stack.Children.OfType<Button>().Single(b=>Equals(b.Content,label));
        }
        void Click(Window w,string label)=>ButtonFor(w,label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task WaitFor(Func<bool> ready){
            for(int k=0;k<80&&!ready();k++)await Task.Delay(50);
            if(!ready())throw new TimeoutException("window state");
        }
        main.ContentRendered+=async(_,_)=>{
            try{
                Check(calls==1,"automatic check after first render");
                main.Hide();feed.SetResult(next);await Task.Delay(450);
                Check(!app.Windows.OfType<UpdateWindow>().Any(),"defer during playback");
                main.Show();
                await WaitFor(()=>app.Windows.OfType<UpdateWindow>().Any());
                var dialog=app.Windows.OfType<UpdateWindow>().Single();
                dialog.prepare=(_,_,_)=>{requests++;return Task.CompletedTask;};
                Click(dialog,"稍后再说");await Task.Delay(80);
                Check(requests==0&&!dialog.IsVisible&&main.IsVisible&&calls==1,"later keeps session and never downloads");
                var test=new UpdateWindow(next,()=>{}){Owner=main};
                test.prepare=async(_,_,token)=>{requests++;await Task.Delay(5000,token);};
                test.ContentRendered+=(_,_)=>{Click(test,"立即更新");Click(test,"取消下载");};
                Check(test.ShowDialog()!=true&&requests==1,"explicit confirmation and cancellation");
                var accept=new UpdateWindow(next,()=>{}){Owner=main};
                accept.prepare=(_,_,_)=>{requests++;return Task.CompletedTask;};
                accept.ContentRendered+=(_,_)=>Click(accept,"立即更新");
                Check(accept.ShowDialog()==true&&requests==2,"consent starts exactly one install");
                Check(next.Package is {Id:2,Patch:true}&&next.Notes=="测试更新说明","eligible multi-source patch");
                Check(ReleaseFeed.Parse(json,new Version(0,1,1),false)?.Package?.Id==1,"full fallback");
                Check(ReleaseFeed.Parse(json,version,false)==null&&ReleaseFeed.Parse(json,new Version(8,1,0),false)==null,"no equal versions or downgrades");
                Check(ReleaseFeed.Parse(json.Replace("false","true"),current,false)==null,"skip preview");
                Check(ReleaseFeed.Parse(json.Replace(sha,"missing"),current,false)?.Package==null,"missing checksum cannot install");
                var bytes=new byte[]{1,2,3};
                var valid=next.Package! with {Bytes=3,Digest=Convert.ToHexString(SHA256.HashData(bytes))};
                await ReleaseFeed.CopyVerified(new MemoryStream(bytes),Stream.Null,valid,new Progress<double>(),default);
                Check(true,"checksum and length");
                foreach(byte[] bad in new byte[][]{[1,2,4],[1,2],[1,2,3,4]}){
                    bool rejected=false;
                    try{await ReleaseFeed.CopyVerified(new MemoryStream(bad),Stream.Null,valid,new Progress<double>(),default);}
                    catch(InvalidDataException){rejected=true;}
                    Check(rejected,"reject invalid data "+bad.Length);
                }
                string root=Settings.Root;
                foreach(string invalid in new[]{"伴途/App/Data/new","伴途/App/../new","伴途/App/DATA/config","伴途/unknown"}){
                    string work=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N"))).FullName;
                    using(var archive=ZipFile.Open(Path.Combine(work,"download.zip"),ZipArchiveMode.Create))archive.CreateEntry(invalid);
                    bool refused=false;
                    try{UpdateFiles.Stage(work,next,true,default);}catch(InvalidDataException){refused=true;}
                    Check(refused,"reject "+invalid);
                }
                foreach(bool portable in new[]{true,false}){
                    string host=Path.Combine(root,portable?"portable":"local");
                    string work=Directory.CreateDirectory(Path.Combine(host,".lumoway-"+Guid.NewGuid().ToString("N"))).FullName;
                    string folder=portable?Path.Combine(host,"App"):host;
                    Directory.CreateDirectory(Path.Combine(folder,"Data"));
                    var file=Path.Combine(folder,"GuideRunner.dll");
                    var data=Path.Combine(folder,"Data","preferences.json");
                    File.WriteAllText(file,"old");File.WriteAllText(data,"personal");
                    using(var archive=ZipFile.Open(Path.Combine(work,"download.zip"),ZipArchiveMode.Create)){
                        archive.CreateEntryFromFile(typeof(Main).Assembly.Location,"伴途/App/GuideRunner.dll");
                        archive.CreateEntry("伴途/使用说明.txt");
                    }
                    UpdateFiles.Stage(work,next with {Version=current},portable,default);
                    Check(File.Exists(Path.Combine(work,"install.exe")),"stage installer "+portable);
                    bool rolled=false;
                    try{UpdateInstaller.Apply(host,work,()=>throw new IOException());}catch(IOException){rolled=true;}
                    Check(rolled&&File.ReadAllText(file)=="old"&&!File.Exists(Path.Combine(host,"使用说明.txt")),"restore on launch failure "+portable);
                    Check(File.ReadAllText(data)=="personal","preserve preferences "+portable);
                }
                if(online){
                    using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(15));
                    var actual=await ReleaseFeed.Check(new Version(0,8,15),timeout.Token);
                    Check(actual?.Package!=null,"real release and package "+actual?.Version);
                    Check(actual!.Version==current&&!actual.Package!.Patch,"latest stable version and full installer");
                    Check(await ReleaseFeed.Check(current,timeout.Token)==null,"live feed skips installed version");
                    log.WriteLine(actual.Private?"private feed":"anonymous feed");
                    {
                        string host=Path.Combine(root,"live");
                        string work=Directory.CreateDirectory(Path.Combine(host,".lumoway-"+Guid.NewGuid().ToString("N"))).FullName;
                        string appDir=Directory.CreateDirectory(Path.Combine(host,"App")).FullName;
                        Directory.CreateDirectory(Path.Combine(appDir,"Data"));
                        string prefs=Path.Combine(appDir,"Data","preferences.json");
                        File.WriteAllText(prefs,"personal");
                        File.WriteAllText(Path.Combine(appDir,"GuideRunner.dll"),"old");
                        await ReleaseFeed.Download(actual,Path.Combine(work,"download.zip"),new Progress<double>(),timeout.Token);
                        UpdateFiles.Stage(work,actual,true,timeout.Token);
                        Check(File.Exists(Path.Combine(work,"payload","App","GuideRunner.dll")),"real download verified and staged");
                        UpdateInstaller.Apply(host,work,()=>{
                            using var process=Process.Start(new ProcessStartInfo(Path.Combine(host,"伴途.exe"),"--self-check"){
                                WorkingDirectory=host,UseShellExecute=false
                            })!;
                            if(!process.WaitForExit(60000)||process.ExitCode!=0)throw new IOException("updated app self-check");
                        });
                        Check(File.ReadAllText(prefs)=="personal","live update, restart and preserve data");
                    }
                }
                log.WriteLine("done");main.Close();
            }catch(Exception e){log.WriteLine(e);app.Shutdown(1);}
        };
        return app.Run(main);
    }
}
#endif
