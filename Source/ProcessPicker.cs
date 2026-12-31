using System.Text;
using static GuideRunner.UI;
namespace GuideRunner;

static partial class Desktop {
    delegate bool WindowVisitor(nint handle,nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor,nint data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint handle);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint handle,StringBuilder text,int capacity);

    // The foreground check matches executable names, not transient window handles or PIDs.
    internal static List<(string Name,string Title)> RunningApps(){
        var titles=new Dictionary<int,string>();
        var buffer=new StringBuilder(512);
        EnumWindows((h,_)=>{
            if(!IsWindowVisible(h))return true;
            GetWindowThreadProcessId(h,out int id);
            if(id!=Environment.ProcessId&&!titles.ContainsKey(id)&&GetWindowText(h,buffer,buffer.Capacity)>0)
                titles[id]=buffer.ToString().Trim();
            return true;
        },0);
        var apps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        using var self=Process.GetCurrentProcess();
        string ownName=self.ProcessName;
        int session=self.SessionId;
        foreach(var process in Process.GetProcesses()){
            using(process){
                try{
                    if(process.Id<=4||process.SessionId!=session)continue;
                    string name=process.ProcessName;
                    if(name.Length==0||name.Equals(ownName,StringComparison.OrdinalIgnoreCase))continue;
                    string title=titles.GetValueOrDefault(process.Id,"");
                    if(title.Length>0||!apps.ContainsKey(name))apps[name]=title;
                }catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){
                    // A process may have exited or may not be accessible.
                }
            }
        }
        return apps.OrderBy(x=>x.Value.Length==0).ThenBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)
            .Select(x=>(x.Key,x.Value)).ToList();
    }
}

sealed class ProcessPicker:Window {
    internal string Selection {get;private set;}="";
    public ProcessPicker(){
        Title="伴途 · 选择游戏窗口";Background=Br(Ink);FontFamily=new FontFamily("Microsoft YaHei UI");
        Width=Math.Min(540,SystemParameters.WorkArea.Width);Height=Math.Min(560,SystemParameters.WorkArea.Height);
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;ResizeMode=ResizeMode.NoResize;
        var search=Field("");
        var all=new CheckBox{Content="包含无窗口进程",Foreground=Br(White),VerticalAlignment=VerticalAlignment.Center};
        var rows=V();
        var scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var apps=Desktop.RunningApps();
        void Filter(){
            rows.Children.Clear();
            var query=search.Text.Trim();
            foreach(var (name,title) in apps){
                if(title.Length==0&&all.IsChecked!=true)continue;
                var exe=name+".exe";
                if(!exe.Contains(query,StringComparison.OrdinalIgnoreCase)&&!title.Contains(query,StringComparison.OrdinalIgnoreCase))continue;
                var detail=Txt(title.Length>0?exe:"无窗口",12,Soft);
                detail.MaxWidth=220;
                var row=Btn(Row(Txt(title.Length>0?title:exe,14,White,true),detail.Space(12)),
                    ()=>{Selection=name;DialogResult=true;});
                row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                row.ToolTip=title.Length>0?title+"\n"+exe:exe;
                rows.Children.Add(row.Space(0,0,5,5));
            }
            if(rows.Children.Count==0)rows.Children.Add(Txt("没有匹配的进程。请先启动游戏，再点刷新。",13,Soft).Space(0,16));
            scroll.ScrollToTop();
        }
        var refresh=Btn("刷新",()=>{apps=Desktop.RunningApps();Filter();});
        search.TextChanged+=(_,_)=>Filter();all.Click+=(_,_)=>Filter();
        var header=V(Txt("选择游戏窗口",20,White,true),
            Txt("按窗口标题或进程名搜索，点击一行即可绑定。",13,Soft).Space(0,6,0,12),
            Row(search,refresh.Space(8))).Space(0,0,0,14);
        var cancel=Btn("取消",Close);cancel.IsCancel=true;
        var footer=Row(all,cancel).Space(0,12);
        var panel=new DockPanel().Space(22,20,22,18);
        DockPanel.SetDock(header,Dock.Top);DockPanel.SetDock(footer,Dock.Bottom);
        panel.Children.Add(header);panel.Children.Add(footer);panel.Children.Add(scroll);
        Content=panel;Loaded+=(_,_)=>search.Focus();Filter();
    }
}
