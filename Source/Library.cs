using System.Net.Http;
using static GuideRunner.UI;
namespace GuideRunner;

public sealed class Series {
    public string Bv {get;set;}="";
    public int Game {get;set;}
    public string Author {get;set;}="";
    public bool HiddenFromHome {get;set;}
    public bool Star {get;set;}
    public double[]? MapCrop {get;set;}
    public double[]? DetectedCrop {get;set;}
    public void CalibrateMap(Guide part,double[] crop,bool entire){
        if(!Matches(part))throw new ArgumentException("Part belongs to another guide");
        part.SetPartCrop(entire?null:crop);
        if(entire)MapCrop=crop;
    }
    public double[] CropFor(Guide part)=>part.HasPartCrop||!Matches(part)?part.Crop:
        MapCrop??(part.AutoMap?DetectedCrop:null)??part.Crop;
    // An Endfield guide may start with the native HUD, then cut to a larger
    // compass. Keep its small automatic crop until the enlarged inset is confirmed.
    public bool ShouldDetect(Guide part)=>part.AutoMap&&Matches(part)&&MapCrop==null&&
        (DetectedCrop==null||Game==Profile.Endfield&&DetectedCrop is {Length:4}&&DetectedCrop[2]<.14);
    public string Title {get;set;}="";
    public List<int> Durations {get;set;}=[];
    public List<string> Parts {get;set;}=[];
    internal event Action? CatalogChanged;
    internal bool SetCatalog(JsonElement pages){
        if(pages.ValueKind!=JsonValueKind.Array||pages.GetArrayLength() is <1 or >5000)return false;
        var titles=new List<string>(pages.GetArrayLength());
        var seconds=new List<int>(pages.GetArrayLength());
        foreach(var page in pages.EnumerateArray()){
            if(page.ValueKind!=JsonValueKind.Object||!page.TryGetProperty("part",out var part)||part.ValueKind!=JsonValueKind.String)return false;
            string title=part.GetString()??"";
            int length=page.TryGetProperty("duration",out var d)&&d.ValueKind==JsonValueKind.Number&&d.TryGetInt32(out int n)?n:0;
            int i=titles.Count;
            if(length<=0&&Parts.ElementAtOrDefault(i)==title)length=Durations.ElementAtOrDefault(i);
            titles.Add(title);
            seconds.Add(Math.Max(0,length));
        }
        if(titles.Count!=Parts.Count)BeforeAll=null;
        Parts=titles;Durations=seconds;
        CatalogChanged?.Invoke();
        return true;
    }
    public int StartPart {get;set;}=1;
    public HashSet<int> Done {get;set;}=[];
    public HashSet<int>? BeforeAll {get;set;}
    public long Updated {get;set;}
    public int Count=>Done.Count(i=>i>0&&i<=Parts.Count);
    public bool Complete=>Parts.Count>0&&Count==Parts.Count;
    public string Id(int p)=>Bv+"?p="+p;
    public bool Matches(Guide g)=>g.Game==Game&&g.Id.StartsWith(Bv+"?p=",StringComparison.Ordinal);
    public void Touch()=>Updated=DateTime.UtcNow.Ticks;
    public void SetDone(int p,bool value){
        if(p<1||p>99999||Done.Contains(p)==value)return;
        BeforeAll=null;
        if(value)Done.Add(p);else Done.Remove(p);
        Touch();
    }
    public Dictionary<int,double[]> SavedCrops {get;set;}=[];
    public void CompleteThrough(int end){
        if(end<1||end>99999)return;
        BeforeAll=[..Done];Done.UnionWith(Enumerable.Range(1,end));Touch();
    }
    public void FinishAll(){
        if(Complete||Parts.Count==0)return;
        BeforeAll=[..Done];Done.UnionWith(Enumerable.Range(1,Parts.Count));Touch();
    }
    public void Restore(){
        if(BeforeAll!=null)Done=BeforeAll;
        else if(Complete)Done.Remove(Parts.Count);
        BeforeAll=null;Touch();
    }
    public int Next(List<Guide> history){
        var last=history.FirstOrDefault(Matches);
        int p=last?.Part??StartPart;
        int n=Parts.Count;
        if(n==0)return p;
        if(p>n)p=1;
        for(int offset=0;offset<n;offset++){
            int candidate=(p-1+offset)%n+1;
            if(!Done.Contains(candidate))return candidate;
        }
        return p;
    }
    static readonly HttpClient client=new(){Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=6_000_000};
    static readonly HttpClient links=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(6)};
    internal static async Task<string?> ResolveShare(string link){
        if(!Regex.IsMatch(link,@"^https?://b23\.tv/[a-zA-Z0-9]+$"))return null;
        try{
            using var reply=await links.GetAsync(link.Replace("http://","https://"),HttpCompletionOption.ResponseHeadersRead);
            return Guide.Parse(reply.Headers.Location?.ToString()??"");
        }catch(Exception e)when(e is HttpRequestException or TaskCanceledException){return null;}
    }
    bool loading;
    public async Task<bool> Refresh(){
        if(loading||!Regex.IsMatch(Bv,"^BV[a-zA-Z0-9]{10}$"))return false;
        loading=true;
        try{
            using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.bilibili.com/x/web-interface/view?bvid="+Bv);
            req.Headers.Referrer=new Uri("https://www.bilibili.com/");
            req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/132.0.0.0 Safari/537.36");
            using var response=await client.SendAsync(req);
            response.EnsureSuccessStatusCode();
            using var doc=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
            var root=doc.RootElement;
            if(root.GetProperty("code").GetInt32()!=0)return false;
            var data=root.GetProperty("data");
            if(!SetCatalog(data.GetProperty("pages")))return false;
            if(data.TryGetProperty("owner",out var owner)&&owner.TryGetProperty("name",out var author))Author=author.GetString()??"";
            Title=data.GetProperty("title").GetString()??Bv;
            return true;
        }catch(Exception e)when(e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException){return false;}
        finally{loading=false;}
    }
}
partial class Main {
    bool completedTab;
    int gameFilter=-1;
    Series? selected;
    int partPage;
    const int PageSize=30;
    void OpenShelf(Series? series=null,int? target=null){
        selected=series;partFilter=0;partPage=Math.Max(0,((target??series?.Next(s.Guides)??1)-1)/PageSize);
        ShowPage(-5);
    }
    void Favorite(Guide g){
        var item=s.SeriesFor(g);
        if(!item.Star){item.Star=true;item.StartPart=g.Part;item.Touch();s.Save();}
        completedTab=item.Complete;gameFilter=-1;OpenShelf(item,g.Part);
        if(item.Parts.Count==0)_=Reload(item);
    }
    async Task Reload(Series item){
        status.Text="正在获取分 P 目录…";
        var ok=await item.Refresh();
        if(!IsLoaded)return;
        if(ok)s.Save();
        if(current==-2&&expanded==item){Redraw();if(!ok)status.Text="暂时未获取到目录，已有进度保留。";return;}
        if(current!=-5||selected!=null&&selected!=item)return;
        if(ok){completedTab=item.Complete;ShowPage(-5);}
        else status.Text="暂时未获取到目录，可稍后刷新。已有进度仍保留在本机。";
    }
    void Library(){
        if(selected!=null){Detail(selected);return;}
        var all=s.Library.Where(a=>a.Star&&(gameFilter<0||a.Game==gameFilter)).OrderByDescending(a=>a.Updated).ToList();
        var menu=new System.Windows.Controls.Primitives.Popup{StaysOpen=false,AllowsTransparency=true,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        var filter=Btn((gameFilter<0?"全部游戏":Settings.Games[gameFilter])+"     ▾",()=>menu.IsOpen=!menu.IsOpen);
        filter.VerticalAlignment=VerticalAlignment.Center;filter.MinWidth=142;
        menu.PlacementTarget=filter;
        var options=V();
        for(int i=-1;i<Settings.Games.Length;i++){
            int id=i;
            var option=Btn(i<0?"全部游戏":Settings.Games[i],()=>{menu.IsOpen=false;gameFilter=id;OpenShelf();},gameFilter==i);
            option.HorizontalContentAlignment=HorizontalAlignment.Left;
            options.Children.Add(option.Space(0,1));
        }
        menu.Child=Tile(options,6);menu.VerticalOffset=4;
        Head("视频收藏","每个游戏都有自己的进度，点「继续」就能回到上次停下的地方。",filter);
        var game=gameFilter<0?s.Active:gameFilter;
        var link=Field("");link.ToolTip="输入完整 B 站视频链接或 BV 号";
        var placeholder=Txt("粘贴 B 站视频链接或 BV 号",13,Soft).Space(12);placeholder.IsHitTestVisible=false;
        var grid=new Grid();grid.Children.Add(link);grid.Children.Add(placeholder);
        link.TextChanged+=(_,_)=>placeholder.Visibility=link.Text.Length>0?Visibility.Hidden:Visibility.Visible;
        async void Add(){
            var share=link.Text;
            var id=Guide.FromShare(share);
            if(id==null&&Regex.Match(share,@"https?://b23\.tv/[a-zA-Z0-9]+") is {Success:true} match){
                status.Text="正在识别分享链接…";
                id=await Series.ResolveShare(match.Value);
                if(!link.IsLoaded||link.Text!=share)return;
            }
            if(id==null){status.Text=placeholder.Text="请使用完整视频地址或 BV 号";link.BorderBrush=Br("#F49682");link.ToolTip=placeholder.Text;return;}
            Favorite(s.Guides.FirstOrDefault(g=>g.Game==game&&g.Id==id)??new Guide{Id=id,Game=game});
        }
        link.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Add();};
        page.Children.Add(Row(grid.Space(0,0,9),Btn("收藏到「"+Settings.Games[game]+"」",Add,true)));
        page.Children.Add(H(Btn("探索中   "+all.Count(a=>!a.Complete),()=>{completedTab=false;OpenShelf();},!completedTab),
            Btn("已完成   "+all.Count(a=>a.Complete),()=>{completedTab=true;OpenShelf();},completedTab).Space(8)).Space(0,20,0,14));
        var items=all.Where(a=>a.Complete==completedTab).ToList();
        if(items.Count==0){
            Item(completedTab?"这里会收好你走完的路线":"这里还没有收藏",completedTab?"分 P 全部完成或手动点「全部完成」后，攻略会移到这里。":"可以在这里粘贴链接，也可以从探索记录或播放器收藏。",Btn("探索记录",()=>ShowPage(-2)));return;
        }
        foreach(var a in items){
            int n=a.Parts.Count,p=a.Next(s.Guides);
            var last=s.Guides.FirstOrDefault(a.Matches);
            var title=Txt(a.Title.Length>0?a.Title:a.Bv,16,White,true).Space(0,5,8,6);title.TextWrapping=TextWrapping.Wrap;title.MaxHeight=52;
            title.ToolTip=title.Text;
            var label=Txt(Settings.Games[a.Game]+"    ·    "+(n>0?$"剩余 {n-a.Count} P":"目录待刷新"),13,Mint,true);
            var progress=ProgressRows(last??new Guide{Id=a.Id(p),Game=a.Game},a);
            string text=last==null?"尚未开始":$"上次播放 P{last.Part}";
            int missed=s.Guides.Where(a.Matches).Sum(g=>g.Marks.Count);
            if(missed>0)text+=$"   ·   {missed} 处待补";
            var row=Row(Txt(text,13,Soft),H(Btn("分 P 管理",()=>OpenShelf(a)),Btn(a.Complete?"回看":$"继续 P{p}",()=>Play(a,p,a.Complete),true).Space(8)));
            page.Children.Add(Tile(V(Row(label,H(Star(a),More(("刷新目录",()=>_=Reload(a)),("取消收藏",()=>ChangeStar(a))).Space(6))),title,progress.Space(0,5,0,14),row)).Space(0,0,0,12));
        }
    }
    void Play(Series a,int p,bool replay=false){
        Start(a.Id(p),replay?0:null,a.Game);
    }
    void Detail(Series a){
        int n=a.Parts.Count, next=a.Next(s.Guides);
        Head("分 P 管理",Settings.Games[a.Game]+"    /    "+a.Bv,Btn("‹   返回收藏",()=>{completedTab=a.Complete;OpenShelf();}));
        var name=Txt(a.Title.Length>0?a.Title:a.Bv,16,White,true);name.TextWrapping=TextWrapping.Wrap;
        var meta=ProgressRows(s.Guides.FirstOrDefault(a.Matches)??new Guide{Id=a.Id(next),Game=a.Game},a);
        page.Children.Add(Tile(V(Row(name,Star(a)),meta.Space(0,10,0,14),
            Btn(a.Complete?"回看":$"继续 P{next}",()=>Play(a,next,a.Complete),true).Space(0,10))));
        if(n==0){
            var countBox=Field("");countBox.Width=90;
            Item("手动填写总 P 数","获取目录失败时可填写，之后仍可刷新标题。",H(countBox,Btn("保存",()=>{
                if(!int.TryParse(countBox.Text,out int count)||count<Math.Max(next,a.Done.DefaultIfEmpty().Max())||count>5000){
                    status.Text="请填入有效的总 P 数，不能小于已有进度。";return;
                }
                a.Parts=Enumerable.Range(1,count).Select(i=>"第 "+i+" 集").ToList();
                s.Save();OpenShelf(a);
            }).Space(8)));
        }
        Parts(a,false);
    }
}
