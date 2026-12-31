using static GuideRunner.UI;
namespace GuideRunner;

partial class Main {
    CancellationTokenSource? checking;
    bool manualCheck;
    Button? checkButton;
    internal Func<Version,CancellationToken,Task<AppRelease?>> fetchRelease=ReleaseFeed.Check;
    Button UpdateActions(){
        checkButton=Btn("检查更新",()=>CheckUpdates(true),true);
        return checkButton;
    }
    internal void EnableUpdates(){
        Closed+=(_,_)=>checking?.Cancel();
        ContentRendered+=FirstRender;
        void FirstRender(object? sender,EventArgs args){
            ContentRendered-=FirstRender;
            CheckUpdates(false);
        }
    }
    async void CheckUpdates(bool manual){
        manualCheck|=manual;
        if(manual&&checkButton!=null){checkButton.Content="检查中…";checkButton.IsEnabled=false;}
        if(checking!=null)return;
        using var lifetime=new CancellationTokenSource();
        checking=lifetime;
        try{
            AppRelease? next;
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                next=await fetchRelease(ReleaseFeed.Current,timeout.Token);
            }
            if(next==null){
                if(manualCheck&&IsVisible)MessageBox.Show(this,$"当前已是最新版本 v{AppVersion}。","伴途 · 检查更新");
                return;
            }
            // If the player or an editor opened during the request, wait for the journey window.
            while(!IsVisible||!IsEnabled||player!=null)await Task.Delay(350,lifetime.Token);
            lifetime.Token.ThrowIfCancellationRequested();
            var dialog=new UpdateWindow(next,OpenReleases){Owner=this};
            if(dialog.ShowDialog()==true)Close();
        }catch(Exception ex){
            if(!manualCheck||lifetime.IsCancellationRequested||!IsVisible)return;
            string why=ex switch{
                OperationCanceledException=>"检查超时，请稍后再试。",
                InvalidOperationException or InvalidDataException=>ex.Message,
                _=>"暂时无法获取版本信息，请检查网络或打开发布页。"
            };
            MessageBox.Show(this,why,"伴途 · 检查更新",MessageBoxButton.OK,MessageBoxImage.Information);
        }finally{
            if(checkButton!=null){checkButton.Content="检查更新";checkButton.IsEnabled=true;}
            checking=null;manualCheck=false;
        }
    }
}

internal sealed class UpdateWindow:Window {
    readonly TextBlock state=Txt("",13,Soft);
    readonly ProgressBar bar=new(){Minimum=0,Maximum=1,Height=6,Foreground=Br(Mint),Background=Br(Card),Visibility=Visibility.Collapsed};
    readonly Button accept,later;
    internal Func<AppRelease,IProgress<double>,CancellationToken,Task> prepare=UpdateFiles.Prepare;
    CancellationTokenSource? download;
    internal UpdateWindow(AppRelease release,Action openPage){
        Title="伴途 · 发现新版本";Background=Br(Ink);FontFamily=new FontFamily("Microsoft YaHei UI");
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;SizeToContent=SizeToContent.Height;Width=Math.Min(490,SystemParameters.WorkArea.Width);
        var title=Txt($"发现新版本  v{ReleaseFeed.DisplayVersion(release.Version)}",23,White,true);
        var detail=Txt($"当前版本  v{ReleaseFeed.Current}",13,Soft);
        var notes=Txt(release.Notes.Length>0?release.Notes:"发布者暂未提供更新说明。",14);
        notes.TextWrapping=TextWrapping.Wrap;notes.TextTrimming=TextTrimming.None;
        var scroll=new ScrollViewer{Content=notes,MaxHeight=Math.Min(200,SystemParameters.WorkArea.Height*.32),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        state.TextWrapping=TextWrapping.Wrap;
        state.Text=release.Package is {} p
            ?$"{(p.Patch?"增量更新":"完整更新")}  ·  {p.Bytes/1048576d:0.#} MB\n更新后自动重启，保留设置、收藏和探索记录。"
            :"没有可自动安装的匹配包。可以打开发布页查看详情。";
        void Visit(){openPage();Close();}
        later=Btn("稍后再说",Close);
        accept=release.Package==null?Btn("打开发布页",Visit,true):Btn("立即更新",()=>Install(release),true);
        var buttons=H(later,accept.Space(10));buttons.HorizontalAlignment=HorizontalAlignment.Right;
        Content=V(title,detail.Space(0,5),Tile(scroll,14).Space(0,16,0,14),state,bar.Space(0,10),buttons.Space(0,18)).Space(24,22,24,22);
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        Closing+=(_,e)=>{
            if(download==null)return;
            e.Cancel=true;later.IsEnabled=false;download.Cancel();state.Text="正在取消…";
        };
    }

    async void Install(AppRelease release){
        if(download!=null)return;
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(30));
        download=stop;
        accept.IsEnabled=false;later.Content="取消下载";bar.Visibility=Visibility.Visible;
        state.Text="正在下载更新…";
        var progress=new Progress<double>(v=>{
            if(download!=stop||stop.IsCancellationRequested)return;
            bar.Value=v;state.Text=v<1?$"正在下载更新  {v:P0}":"正在校验并准备安装…";
        });
        try{
            await prepare(release,progress,stop.Token);
            download=null;DialogResult=true;
        }catch(Exception error){
            download=null;
            if(!later.IsEnabled){Close();return;}
            state.Text=error switch{
                InvalidDataException or InvalidOperationException=>error.Message,
                UnauthorizedAccessException=>"当前目录不可写，请将伴途移到可写目录再试。",
                OperationCanceledException=>"下载超时，请稍后重试。",
                IOException=>"无法写入更新文件，请检查可用空间和目录权限。",
                _=>"下载失败，请检查网络后再试。"
            };
            bar.Visibility=Visibility.Collapsed;bar.Value=0;
            accept.Content="重试";accept.IsEnabled=true;later.Content="稍后再说";
        }
    }
}