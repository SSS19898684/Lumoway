using static GuideRunner.UI;
namespace GuideRunner;
partial class Main {
    Series? expanded,undoStar;
    int partFilter;
    Guide? Last(Series a)=>s.Guides.FirstOrDefault(a.Matches);
    int Total(Series a)=>Math.Max(a.Parts.Count,s.Guides.Where(a.Matches).Select(g=>ProgressOf(g,a).total).DefaultIfEmpty().Max());
    int Pending(Series a)=>s.Guides.Where(a.Matches).Sum(g=>g.Marks.Count);
    static Button Small(string name,Action call,bool primary=false){
        var b=Btn(name,call,primary);b.Padding=new(10,6,10,6);b.FontSize=13;return b;
    }
    static Button More(params (string title,Action run)[] actions){
        var menu=new ContextMenu();
        foreach(var action in actions){
            var item=new MenuItem{Header=action.title};
            item.Click+=(_,_)=>action.run();menu.Items.Add(item);
        }
        var b=Small("⋯",()=>menu.IsOpen=true);b.ToolTip="更多操作";b.ContextMenu=menu;menu.PlacementTarget=b;
        menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;return b;
    }
    void Redraw(){
        double y=scroll.VerticalOffset;ShowPage(current);scroll.ScrollToVerticalOffset(y);
    }
    void ChangeStar(Series a){
        a.Star=!a.Star;a.Touch();undoStar=a.Star?null:a;
        if(!a.Star&&selected==a)selected=null;
        if(a.Star)completedTab=a.Complete;
        s.Save();Redraw();
        if(undoStar!=null)scroll.ScrollToTop();
        if(a.Star&&a.Parts.Count==0)_=Reload(a);
    }
    Button Star(Series a){
        var b=Small(a.Star?"★":"☆",()=>ChangeStar(a));
        b.ToolTip=a.Star?"取消收藏":"收藏整套";b.FontSize=16;b.Foreground=Br(a.Star?"#FFCC69":White);
        return b;
    }
    void UndoRow(){
        if(undoStar is not {} a)return;
        page.Children.Insert(0,Row(Txt("已取消收藏  ·  "+a.Title,13,paper?Pen:White),Small("撤销",()=>ChangeStar(a))).Space(0,0,0,10));
    }
    void RemoveRecent(Series a){a.HiddenFromHome=true;s.Save();ShowPage(-1);}
    void Forget(Series a){
        if(player?.Playing(a)==true){
            MessageBox.Show(this,"请先结束当前探索，再删除这套视频的记录。","伴途 · 删除探索记录");return;
        }
        if(!ConfirmChange("删除探索记录","删除「"+a.Title+"」的全部分 P 进度、完成状态和待补标记？收藏和地图校准会保留。"))return;
        s.ClearRecord(a);s.Save();expanded=null;Redraw();
    }
    void Browse(Series a,int filter=0){
        expanded=a;partFilter=filter;partPage=((Last(a)?.Part??a.StartPart)-1)/PageSize;ShowPage(-2);
    }
    static string Chapter(Series a,int p,string fallback){
        var title=a.Parts.ElementAtOrDefault(p-1)??fallback;
        title=Regex.Replace(title,$@"^\s*[Pp]0*{p}(?!\d)\s*[-·：:]?\s*","");
        return ($"P{p}   "+title).Trim();
    }
    Button RecordMenu(Series a)=>More(("查看全部分 P",()=>Browse(a)),("查看待补标记",()=>Browse(a,2)),
        ("从最近冒险移除",()=>RemoveRecent(a)),("删除探索记录",()=>Forget(a)));
    void History(){
        Head("探索记录","按游戏和视频归档，展开查看每一 P。");
        var albums=s.Guides.DistinctBy(g=>(g.Game,g.Bv)).Select(s.SeriesFor).ToList();
        if(albums.Count==0)Item("这里还没有记录","开始探索后，播放位置和待补标记会保存在这里。",Btn("回到我的旅程",()=>ShowPage(-1)));
        foreach(var a in albums){
            var g=Last(a)!;int n=Total(a),marks=Pending(a);bool open=a==expanded;
            var title=Txt(a.Title.Length>0?a.Title:g.Title,15,White,true);title.ToolTip=title.Text;
            var label=Settings.Games[a.Game]+"   ·   已完成 "+(n>0?$"{a.Done.Count(p=>p<=n)} / {n} P":$"{a.Done.Count} P")+(marks>0?$"   ·   {marks} 处待补":"");
            var toggle=Small(open?"收起 ▴":"展开 ▾",()=>{if(open){expanded=null;Redraw();}else Browse(a);});
            var heading=V(title,Txt(label,12,Mint).Space(0,7),Txt($"上次探索   P{g.Part}   ·   {Clock(g.Time)}",12,Soft).Space(0,5));
            heading.Cursor=Cursors.Hand;heading.MouseLeftButtonUp+=(_,_)=>toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var controls=H(Star(a),toggle.Space(6),Small("继续探索",()=>Play(a,g.Part),true).Space(6),More(("查看待补标记",()=>Browse(a,2)),("删除探索记录",()=>Forget(a))).Space(6));
            controls.VerticalAlignment=VerticalAlignment.Center;
            var card=Tile(Row(heading.Space(0,0,12),controls),15);
            page.Children.Add(card.Space(0,0,0,8));
            if(open){card.Loaded+=(_,_)=>{if(card.IsVisible)card.BringIntoView();};Parts(a,true);}
        }
    }
    void Marks(Guide g){
        page.Children.Clear();Head("待补标记",$"P{g.Part}   ·   "+g.Title,Btn("返回",()=>ShowPage(current)));
        if(g.Marks.Count==0)page.Children.Add(Txt("暂无标记",14,paper?FadedInk:Soft));
        foreach(var m in g.Marks.ToArray())Item(Clock(m.Time),m.Text,H(Btn("回看",()=>Start(g.Id,Math.Max(0,m.Time-2),g.Game)),Btn("标记完成",()=>{g.Marks.Remove(m);Save();Marks(g);}).Space(8)));
    }
    void Parts(Series a,bool history){
        var last=Last(a);
        var records=s.Guides.Where(a.Matches).ToDictionary(g=>g.Part);
        int n=Total(a),focus=last?.Part??a.StartPart;
        int[] list=Enumerable.Range(1,n).Concat(records.Keys).Concat(a.Done.Where(p=>p<=n||n==0)).Append(focus).Distinct().Order().Where(p=>partFilter switch{
            1=>!a.Done.Contains(p),2=>records.GetValueOrDefault(p)?.Marks.Count>0,3=>records.GetValueOrDefault(p)?.SkippedPercent!=null,_=>true
        }).ToArray();
        int pages=Math.Max(1,(list.Length+PageSize-1)/PageSize);
        partPage=Math.Clamp(partPage,0,pages-1);
        var filters=H();
        foreach(var (name,id) in new[]{("全部",0),("未完成",1),("有标记",2),("手动跳过",3)})
            filters.Children.Add(Small(name,()=>{partFilter=id;partPage=0;ShowPage(current);},partFilter==id).Space(0,0,4));
        void SaveParts(){s.Save();Redraw();}
        void Fill(int end){a.CompleteThrough(end);SaveParts();}
        var menu=More(("刷新目录",()=>_=Reload(a)),("全部完成",()=>Fill(n)),("撤销批量完成",()=>{a.Restore();SaveParts();}));
        ((MenuItem)menu.ContextMenu.Items[1]).IsEnabled=n>0&&Enumerable.Range(1,n).Any(p=>!a.Done.Contains(p));
        ((MenuItem)menu.ContextMenu.Items[2]).IsEnabled=a.BeforeAll!=null;
        var prev=Small("‹",()=>{partPage--;ShowPage(current);});prev.IsEnabled=partPage>0;prev.ToolTip="上一页";
        var next=Small("›",()=>{partPage++;ShowPage(current);});next.IsEnabled=partPage+1<pages;next.ToolTip="下一页";
        page.Children.Add(Row(filters,H(prev,Txt($"{partPage+1}/{pages}",12).Space(6,0,6),next,menu.Space(6))).Space(0,6,0,10));
        if(list.Length==0)page.Children.Add(Txt("没有符合条件的分 P",13,Soft).Space(6,8,0,16));
        foreach(int p in list.Skip(partPage*PageSize).Take(PageSize)){
            var g=records.GetValueOrDefault(p);bool done=a.Done.Contains(p),jump=g?.SkippedPercent!=null;
            var title=Txt(Chapter(a,p,g?.Title??"未获取章节名"),14,White,true);
            title.ToolTip=title.Text;
            string time=g==null?"未播放":Clock(g.Time)+(g.Duration>0?" / "+Clock(g.Duration):"");
            var details=V(title,Txt(time,12,Soft).Space(0,4));
            if(jump)details.Children.Add(Txt($"在 {g!.SkippedPercent}% 处手动跳转至"+(g.JumpTarget==p+1?"下一 P":" P"+g.JumpTarget),12,"#FFC170").Space(0,4));
            var state=Txt(done?"✓ 已完成":jump?"↗ 未完成":g==null?"未开始":"探索中",13,done?Mint:jump?"#FFC170":g==null?Soft:"#85CDFF",true);
            var toggle=Toggle(done,value=>{a.SetDone(p,value);SaveParts();});toggle.ToolTip=$"切换 P{p} 完成状态";
            var controls=H(state,toggle.Space(6));controls.VerticalAlignment=VerticalAlignment.Center;
            if(g?.Marks.Count>0)controls.Children.Add(Small($"{g.Marks.Count} 处待补",()=>Marks(g)).Space(6));
            controls.Children.Add(Small(done?"回看":g==null?"开始":"继续",()=>Play(a,p,done)).Space(6));
            if(p>1)controls.Children.Add(More(($"将 P1 至 P{p-1} 标为完成",()=>Fill(p-1))).Space(5));
            var row=Tile(Row(details.Space(0,0,10),controls),12,p==focus?"#233B4C":PanelColor);
            page.Children.Add(row.Space(history?12:0,0,0,6));
            if(p==focus&&partFilter==0&&p>partPage*PageSize+3)row.Loaded+=(_,_)=>{if(row.IsVisible)row.BringIntoView();};
        }
    }
}
