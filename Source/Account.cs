using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using static GuideRunner.UI;
namespace GuideRunner;

static class BiliSession {
    // Keep the previous profile path. No app-managed copies of tokens or cookies.
    static readonly string bundled=Path.Combine(AppContext.BaseDirectory,"WebView2");
    static readonly Lazy<Task> prepared=new(()=>Task.Run(PrepareRuntime));

    static void PrepareRuntime(){
        // Unpackaged fixed runtimes on Windows 10 need renderer read/execute
        // access. Grant it only on this runtime tree, never on Data or App.
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return;
        var folder=new DirectoryInfo(bundled);
        if(folder.Attributes.HasFlag(FileAttributes.ReparsePoint))return;
        var acl=folder.GetAccessControl();
        const System.Security.AccessControl.InheritanceFlags children=
            System.Security.AccessControl.InheritanceFlags.ContainerInherit|System.Security.AccessControl.InheritanceFlags.ObjectInherit;
        bool changed=false;
        foreach(string id in new[]{"S-1-15-2-2","S-1-15-2-1"}){
            var sid=new System.Security.Principal.SecurityIdentifier(id);
            var rights=System.Security.AccessControl.FileSystemRights.ReadAndExecute;
            var allow=System.Security.AccessControl.AccessControlType.Allow;
            if(acl.GetAccessRules(true,true,sid.GetType()).Cast<System.Security.AccessControl.FileSystemAccessRule>()
               .Any(rule=>rule.IdentityReference.Equals(sid)&&rule.AccessControlType==allow&&
                  rule.InheritanceFlags==children&&(rule.FileSystemRights&rights)==rights))continue;
            acl.AddAccessRule(new(sid,rights,children,System.Security.AccessControl.PropagationFlags.None,allow));
            changed=true;
        }
        if(changed)folder.SetAccessControl(acl);
    }
    public static async Task<CoreWebView2Environment> EnvironmentFor(bool test=false,bool requireBundle=false){
        string profile=Path.Combine(Settings.Root,test?"TestBrowser":"Browser");
        var exe=Path.Combine(bundled,"msedgewebview2.exe");
        if(File.Exists(exe)){
            // Prefer an updated Evergreen install. Always exercise the shipped
            // engine in tests, even on machines that already have WebView2.
            if(!test&&!requireBundle){
                try{
                    string system=CoreWebView2Environment.GetAvailableBrowserVersionString();
                    if(CoreWebView2Environment.CompareBrowserVersions(system,FileVersionInfo.GetVersionInfo(exe).FileVersion!)>0)
                        return await CoreWebView2Environment.CreateAsync(null,profile);
                }catch(Exception e) when(e is WebView2RuntimeNotFoundException or COMException or ArgumentException or InvalidOperationException){}
            }
            try{
                await prepared.Value;
                return await CoreWebView2Environment.CreateAsync(bundled,profile);
            }catch(Exception) when(!requireBundle&&!test){ /* Retry using Evergreen. */ }
        }
        if(requireBundle)throw new FileNotFoundException("缺少便携版 WebView2",exe);
        return await CoreWebView2Environment.CreateAsync(null,profile);
    }
    public static bool IsSite(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)
        &&u.Scheme==Uri.UriSchemeHttps&&u.IsDefaultPort&&string.IsNullOrEmpty(u.UserInfo)
        &&u.Host is "passport.bilibili.com" or "www.bilibili.com";
    public static bool? SignedIn {get;private set;}
    public static void Update(bool? signedIn)=>SignedIn=signedIn;
    public static string Label=>SignedIn switch {
        true=>"B 站 · 已登录",
        null=>"B 站账号",
        _=>"B 站扫码登录"
    };
    // No background WebView is started merely to update the badge.
    internal const string StatusScript="""
        (()=>{
            if(window.__guideStatusPending)return;
            window.__guideStatusPending=true;
            fetch('https://api.bilibili.com/x/web-interface/nav',{credentials:'include',cache:'no-store',signal:AbortSignal.timeout(5000)})
              .then(r=>r.json()).then(j=>{
                const s=j.data?.isLogin;
                chrome.webview.postMessage({type:"bili-account",state:s===true?"in":s===false||j.code===-101?"out":"unknown"});
              }).catch(()=>chrome.webview.postMessage({type:"bili-account",state:"unknown"}))
              .finally(()=>{window.__guideStatusPending=false});
        })()
        """;
}

sealed class AccountWindow:Window {
    internal const string LoginUrl="https://passport.bilibili.com/login?gourl=https%3A%2F%2Fwww.bilibili.com%2F";
    readonly WebView2 page=new();
    readonly TextBlock status=Txt("正在连接 B 站…",13,Mint,true);
    readonly TextBlock origin=Txt("passport.bilibili.com",12,Soft);
    readonly Button retry,check,signOut;
    readonly Border success;
    readonly TextBlock pending=Txt("正在检查伴途的 B 站登录状态…",17,White,true);
    readonly DispatcherTimer poll=new(){Interval=TimeSpan.FromSeconds(10)};
    readonly bool testing;
    bool closed,checking;
    int revision;
    public bool Changed {get;private set;}
    public AccountWindow(bool test=false){
        testing=test;
        Title="伴途  ·  B 站账号";Background=Br(Ink);Foreground=Br(White);FontFamily=new FontFamily("Microsoft YaHei UI");
        Width=Math.Min(1080,SystemParameters.WorkArea.Width*.95);Height=Math.Min(748,SystemParameters.WorkArea.Height*.94);
        MinWidth=650;MinHeight=490;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var dock=new DockPanel();
        var head=Row(V(Txt("B 站账号",20,White,true),Txt("优先沿用伴途内的登录状态。需要登录时，请用哔哩哔哩 App 扫码。",13,Soft).Space(0,6)),origin).Space(22,16,22,16);
        DockPanel.SetDock(head,Dock.Top);dock.Children.Add(head);
        check=Btn("检查登录状态",()=>_=Check());
        retry=Btn("重新连接",()=>{
            if(page.Visibility==Visibility.Hidden&&check.IsEnabled)ShowLogin();
            else Reload();
        });
        signOut=Btn("清除本机登录",Forget);signOut.Visibility=Visibility.Collapsed;
        var foot=Row(status,H(retry,check.Space(8),signOut,Btn("返回伴途",Close,true).Space(8))).Space(20,12,20,12);
        DockPanel.SetDock(foot,Dock.Bottom);dock.Children.Add(foot);
        retry.IsEnabled=check.IsEnabled=false;
        success=Tile(V(Icon("\uE73E",Mint,36),Txt("B 站已登录",24,White,true).Space(0,18),Txt("现在可以返回伴途打开攻略。下次使用时会沿用本机登录状态。",14,Soft).Space(0,12)),38);
        success.VerticalAlignment=VerticalAlignment.Center;success.HorizontalAlignment=HorizontalAlignment.Center;success.Visibility=Visibility.Collapsed;
        pending.HorizontalAlignment=HorizontalAlignment.Center;
        page.Visibility=Visibility.Hidden;
        var area=new Grid();area.Children.Add(page);area.Children.Add(pending);area.Children.Add(success);dock.Children.Add(area);Content=dock;
        Loaded+=async(_,_)=>await Init();
        Closed+=(_,_)=>{closed=true;poll.Stop();page.Dispose();};
        poll.Tick+=async(_,_)=>await Check();
    }
    async Task Init(){
        try{
            var env=await BiliSession.EnvironmentFor(testing);
            if(closed)return;
            await page.EnsureCoreWebView2Async(env);
            if(closed)return;
            var core=page.CoreWebView2;
            core.IsMuted=true;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting+=(_,e)=>e.Cancel=true;
            core.NewWindowRequested+=(_,e)=>e.Handled=true;
            core.NavigationStarting+=(_,e)=>{
                if(!BiliSession.IsSite(e.Uri)){e.Cancel=true;return;}
                revision++;poll.Stop();check.IsEnabled=false;
                origin.Text=new Uri(e.Uri).Host;
            };
            core.NavigationCompleted+=async(_,e)=>{
                if(closed)return;
                retry.IsEnabled=true;
                if(!e.IsSuccess){
                    if(e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled){
                        pending.Text=status.Text="页面未能加载，请检查网络后重试。";
                        retry.Content="重新连接";
                    }
                    return;
                }
                check.IsEnabled=true;
                if(success.Visibility==Visibility.Visible)return;
                if(page.Visibility==Visibility.Hidden){retry.Content="打开登录页";status.Text="正在确认登录状态…";}
                poll.Start();
                await Check();
            };
            core.WebMessageReceived+=(_,e)=>{
                if(closed||!BiliSession.IsSite(e.Source)||e.Source!=core.Source||success.Visibility==Visibility.Visible)return;
                using var doc=JsonDocument.Parse(e.WebMessageAsJson);
                var message=doc.RootElement;
                if(message.ValueKind!=JsonValueKind.Object||!message.TryGetProperty("type",out var type)||
                    type.ValueKind!=JsonValueKind.String||!type.ValueEquals("bili-account")||!message.TryGetProperty("state",out var result)||result.ValueKind!=JsonValueKind.String)return;
                var state=result.GetString();
                ApplyStatus(state);
            };
            Reload();
        }catch(Exception){if(!closed){status.Text="无法启动内置浏览器，请检查 WebView2。";retry.IsEnabled=true;}}
    }
    void ApplyStatus(string? state){
        if(state=="in"){ShowSignedIn();return;}
        if(state=="out"){BiliSession.Update(false);ShowLogin();return;}
        pending.Text="暂时无法确认登录状态，可重试或打开官方登录页。";
        status.Text="未能确认登录状态，请检查网络。";
    }
    void ShowLogin(){
        pending.Visibility=Visibility.Collapsed;
        page.Visibility=Visibility.Visible;
        retry.Content="刷新二维码";
        status.Text="等待扫码 · 二维码失效后可刷新";
    }
    void Reload(){
        if(closed)return;
        if(page.CoreWebView2==null){retry.IsEnabled=false;_=Init();return;}
        poll.Stop();
        success.Visibility=Visibility.Collapsed;page.Visibility=Visibility.Hidden;
        pending.Visibility=Visibility.Visible;
        pending.Text="正在检查伴途的 B 站登录状态…";
        retry.Content="重新连接";retry.IsEnabled=check.IsEnabled=false;
        retry.Visibility=check.Visibility=Visibility.Visible;signOut.Visibility=Visibility.Collapsed;
        status.Text="正在加载官方登录页…";
        page.CoreWebView2.Navigate(LoginUrl);
    }
    async Task Check(){
        if(closed||checking||!check.IsEnabled||!BiliSession.IsSite(page.CoreWebView2.Source))return;
        int current=revision;
        checking=true;
        try{
            // The browser sends the existing session. Only the login flag crosses into WPF.
            await page.CoreWebView2.ExecuteScriptAsync(BiliSession.StatusScript);
        }catch(Exception){if(!closed&&revision==current)status.Text="状态检查未完成，请重试。";}
        finally{checking=false;}
    }
    void ShowSignedIn(){
        Changed|=BiliSession.SignedIn!=true;
        BiliSession.Update(true);poll.Stop();
        pending.Visibility=Visibility.Collapsed;
        page.Visibility=Visibility.Hidden;
        success.Visibility=Visibility.Visible;
        retry.Visibility=check.Visibility=Visibility.Collapsed;signOut.Visibility=Visibility.Visible;
        status.Text="已登录 · 会话由内置浏览器保存";
    }
    async void Forget(){
        if(MessageBox.Show(this,"清除伴途内置浏览器的登录状态？本地收藏和进度将保留。","清除本机登录",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{
            signOut.IsEnabled=false;
            await page.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.Cookies);
            BiliSession.Update(false);Changed=true;
            Reload();
        }catch(Exception){if(!closed)status.Text="清除失败，请重试。";}
        finally{if(!closed)signOut.IsEnabled=true;}
    }
#if DEBUG
    public async Task Probe(){
        bool sawScan=false;
        for(int i=0;i<46&&!closed;i++){
            await Task.Delay(500);
            if(closed||page.CoreWebView2==null)continue;
            var result=await page.CoreWebView2.ExecuteScriptAsync("""
            (()=>{
              const rect=n=>[n.tagName,n.offsetWidth,n.offsetHeight,n.getBoundingClientRect().top,n.getBoundingClientRect().left];
              const qr=[...document.querySelectorAll('canvas,img,svg')].filter(n=>(n.tagName!=="IMG"||n.naturalWidth>0)&&n.offsetWidth>85&&n.offsetHeight>85&&Math.abs(n.offsetHeight-n.offsetWidth)<8).map(rect);
              return {host:location.host,path:location.pathname,qr,scan:document.body.innerText.includes('扫码'),size:[innerWidth,innerHeight]};
            })()
            """);
            File.AppendAllText("account-test.log",status.Text+" "+result+System.Environment.NewLine);
            if(result.Contains("\"scan\":true")&&result.Contains("\"qr\":[[")&&BiliSession.SignedIn==false&&page.IsVisible){sawScan=true;break;}
        }
        if(!closed&&testing&&page.CoreWebView2!=null){
            File.AppendAllText("account-test.log","QR displayed for signed-out profile: "+sawScan+Environment.NewLine);
            page.Visibility=Visibility.Hidden;pending.Visibility=Visibility.Visible;
            ApplyStatus("unknown");
            if(page.IsVisible||!pending.IsVisible)throw new Exception("Unknown status exposed login");
            ApplyStatus("in");
            if(page.IsVisible||pending.IsVisible||!success.IsVisible)throw new Exception("Signed in view");
            File.AppendAllText("account-test.log","PASS simulated unknown and signed-in views"+Environment.NewLine);
            // Persist a harmless marker for a reserved test domain, never a Bilibili login cookie.
            var manager=page.CoreWebView2.CookieManager;
            var marker=manager.CreateCookie("guide_profile_probe","ok","guide.test","/");
            marker.Expires=DateTime.UtcNow.AddMinutes(15);
            manager.AddOrUpdateCookie(marker);
            await Task.Delay(750);
        }
        if(!closed)Close();
    }
#endif
}
