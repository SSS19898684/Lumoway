using static GuideRunner.UI;
namespace GuideRunner;
partial class Player {
    readonly Button partsButton,moreButton,nextButton,cropButton;
    readonly MenuItem subtitleItem=new(),battleItem=new();
    readonly Border endingPanel=Tile(new Grid(),10);
    internal Series? ReturnRecord;
    internal bool ReturnMarks,ReturnHome;
    void BackHome(){ReturnHome=true;Close();}
    Guide? pendingJump;
    string? requested;
    bool holdPart,jumping;
    double jumpUntil;
    void GoNext(){
        if(PartCount()==0){Notice("分 P 目录未就绪，请稍后再试");return;}
        if(guide.Part>=PartCount()){Notice("已是最后一 P");return;}
        Jump(guide.Part+1);
    }
    async void Jump(int part,bool resume=false){
        if(jumping||closed||login||!ready||part<1||part>PartCount()||part==guide.Part)return;
        jumping=true;
        var old=guide;
        bool hold=paused&&!resume&&endedAt==0;
        var core=web.CoreWebView2;
        try{
            if(hold&&openingScript==null)
                openingScript=await core.AddScriptToExecuteOnDocumentCreatedAsync("if(self===top)window.__lumowayWait=true;");
            if(closed||guide!=old)return;
            if(!hold&&openingScript!=null){core.RemoveScriptToExecuteOnDocumentCreated(openingScript);openingScript=null;}
            var a=s.SeriesFor(guide);
            requested=a.Id(part);holdPart=hold;jumpUntil=Now+16;
            if(endedAt==0){
                if(started)old.Time=time;
                pendingJump=old;
            }
            if(!test)s.Save();
            Send(new{op="pause"});
            ShowSummary(false);
            core.Navigate(test?"https://guide.test/index.html?p="+part:"https://www.bilibili.com/video/"+requested);
        }catch(Exception ex)when(ex is InvalidOperationException or COMException){
            requested=null;pendingJump=null;Notice("切换失败，请返回网页重试");
        }finally{jumping=requested!=null;}
    }
    ListBox? partList;
    double nextCatalogRetry;
    sealed record PartOption(int Number,bool Done,string Progress,string Title){
        public string Label=>"P"+Number+(Done?" ✓":"");
        public string Tip=>$"P{Number}  {Title}\n已播放 / 总时长  {Progress}"+(Done?"  ·  已完成":"");
    }
    static readonly Lazy<DataTemplate> partTemplate=new(()=> (DataTemplate)System.Windows.Markup.XamlReader.Parse("""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Grid ToolTip="{Binding Tip}" Background="Transparent" Margin="3,2">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="Auto" SharedSizeGroup="PartNumber"/>
              <ColumnDefinition Width="Auto" SharedSizeGroup="PartTime"/>
              <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>
            <TextBlock Text="{Binding Label}" MinWidth="40" Margin="0,0,6,0"/>
            <TextBlock Grid.Column="1" Text="{Binding Progress}" FontFamily="Consolas" VerticalAlignment="Center" Margin="0,0,12,0"/>
            <TextBlock Grid.Column="2" Text="{Binding Title}" TextTrimming="CharacterEllipsis"/>
          </Grid>
        </DataTemplate>
        """));
    async void SelectPart(){
        int total=PartCount();
        if(total==0){Notice("尚未获取分 P 目录");return;}
        var list=new ListBox{MaxHeight=300,Width=Math.Min(Width-12,520),FontSize=14,Background=Br(Card),Foreground=Br(White),
            HorizontalContentAlignment=HorizontalAlignment.Stretch,ItemTemplate=partTemplate.Value};
        Grid.SetIsSharedSizeScope(list,true);
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        var a=s.SeriesFor(guide);
        bool updating=false,missing=false;
        void Fill(){
            if(closed||!a.Matches(guide))return;
            var rows=s.Guides.Where(a.Matches).ToDictionary(g=>g.Part);
            rows[guide.Part]=guide;
            updating=true;
            for(int p=1;p<=total;p++){
                rows.TryGetValue(p,out var g);
                double length=Main.PartDuration(a.Bv,p,total,g,a);
                if(length<=0)missing=true;
                string progress=Main.Clock(g?.Time??0)+" / "+(length>0?Main.Clock(length):"--:--");
                var item=new PartOption(p,a.Done.Contains(p),progress,a.Parts.ElementAtOrDefault(p-1)??"");
                if(list.Items.Count<p)list.Items.Add(item);
                else if(!item.Equals(list.Items[p-1]))list.Items[p-1]=item;
            }
            list.SelectedIndex=guide.Part-1;
            updating=false;
        }
        Fill();
        var popup=new System.Windows.Controls.Primitives.Popup{PlacementTarget=partsButton,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,StaysOpen=false,Child=list};
        list.SelectionChanged+=(_,_)=>{
            if(updating||list.SelectedItem is not PartOption item)return;
            popup.IsOpen=false;
            if(a.Matches(guide))Jump(item.Number);
        };
        list.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)popup.IsOpen=false;};
        partList=list;
        a.CatalogChanged+=Fill;
        popup.Closed+=(_,_)=>{a.CatalogChanged-=Fill;if(partList==list)partList=null;};
        popup.IsOpen=true;list.ScrollIntoView(list.SelectedItem);
        if(missing&&!test&&Now>=nextCatalogRetry){
            nextCatalogRetry=Now+30;
            if(await a.Refresh()&&!closed)s.Save();
        }
    }
    void MoreCommands(ContextMenu menu){
        AddMapCommands(menu);
        MenuItem ActionItem(string label,Action action){
            var item=new MenuItem{Header=label};item.Click+=(_,_)=>action();menu.Items.Add(item);return item;
        }
        menu.Items.Add(new Separator());
        var map=ActionItem("放大视频小地图",()=>Command(Shortcut.Map));
        var mode=ActionItem("",()=>{P.Fixed=!P.Fixed;ClearHints();SettingsChanged?.Invoke(s.Active);if(!test)s.Save();});
        subtitleItem.Header="攻略语音字幕";subtitleItem.Click+=(_,_)=>FlipCaptions();menu.Items.Add(subtitleItem);
        if(Supported){
            var smart=ActionItem("",()=>Command(Shortcut.SmartPause));
            battleItem.Header="战斗检测";battleItem.Click+=(_,_)=>{
                if(fight.Active)EndCombat(false);
                P.Combat=!P.Combat;ResetFight();UpdatePolling();if(!test)s.Save();
                SettingsChanged?.Invoke(s.Active);
            };
            menu.Items.Add(battleItem);
            var simulate=ActionItem("预演暂停和淡出 · 3 秒",PreviewCombat);
            menu.Opened+=(_,_)=>{
                smart.Header=smartPauseSuspended?"恢复智能暂停":"临时关闭智能暂停";
                smart.InputGestureText=s.Bindings[Shortcut.SmartPause].ToString();
                battleItem.IsEnabled=previewUntil==0;
                simulate.IsEnabled=!smartPauseSuspended&&!fight.Active&&ready&&!login;
            };
        }
        var pass=ActionItem("鼠标穿透",()=>Command(Shortcut.Through));
        ActionItem("保存参考图",()=>Command(Shortcut.Snapshot));
        ActionItem("添加待补标记",()=>Command(Shortcut.Mark));
        menu.Opened+=(_,_)=>{
            map.IsChecked=P.Map;pass.IsChecked=PassMouse;battleItem.IsChecked=P.Combat;
            subtitleItem.IsChecked=s.ShowCaptions;subtitleItem.IsEnabled=s.CenterPrompts;
            mode.Header=P.Fixed?"切换为上下左右":"切换为东南西北";
        };
    }
    void ShowSummary(bool show){
        if(show==(endingPanel.Visibility==Visibility.Visible))return;
        endingPanel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        web.Visibility=show?Visibility.Hidden:Visibility.Visible;
        if(!show)return;
        var a=s.SeriesFor(guide);int total=PartCount();
        int done=a.Done.Count(p=>p>0&&p<=total),marks=s.Guides.Where(a.Matches).Sum(g=>g.Marks.Count);
        int missing=Enumerable.Range(1,total).FirstOrDefault(p=>!a.Done.Contains(p));
        void Records(bool pending){ReturnRecord=a;ReturnMarks=pending;Close();}
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
        void Add(string text,Action fn,bool primary=false){
            var b=Btn(text,fn,primary);b.Padding=new(9,6,9,6);b.FontSize=13;actions.Children.Add(b.Space(3,3,3,3));
        }
        if(missing>0)Add("继续未完成部分",()=>Jump(missing,true),true);
        if(marks>0)Add("查看待补标记",()=>Records(true));
        if(missing>0)Add("查看探索记录",()=>Records(false));
        Add("重新播放",()=>Command(Shortcut.Toggle),missing==0);
        Add("返回旅程",BackHome);
        var stack=V(Txt(missing==0?"本次探索已完成":"已播放至最后一 P",18,Mint,true),
            Txt($"已完成 {done} / {total} P   ·   {marks} 处待补",13,Soft).Space(0,5,0,8),actions);
        foreach(FrameworkElement c in stack.Children)c.HorizontalAlignment=HorizontalAlignment.Center;
        stack.VerticalAlignment=VerticalAlignment.Center;endingPanel.Child=stack;
    }
}
