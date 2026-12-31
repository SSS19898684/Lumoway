using static GuideRunner.UI;
using System.Windows.Media.Imaging;
namespace GuideRunner;
partial class Main {
    bool paper=>wind&&current>=-1;
    static BitmapImage Art(string asset,int width){
        using var file=typeof(Main).Assembly.GetManifestResourceStream($"GuideRunner.{asset}");
        var bmp=new BitmapImage();
        bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
        bmp.DecodePixelWidth=width;bmp.StreamSource=file;bmp.EndInit();bmp.Freeze();return bmp;
    }
    static readonly Lazy<BitmapImage> logo=new(()=>Art("wander.png",128));
    // Stable game order, independent of language and theme.
    static readonly string[] portraits=["Paimon","Sparxie","Remielle","Afu","Xiaoyu","Chen","Taco","Player"];
    static readonly Lazy<BitmapImage[]> icons=new(()=>portraits.Select(name=>Art("Portraits."+name+".png",128)).ToArray());
    static Border Portrait(int i,int size){
        var pic=new Border{Background=new ImageBrush(icons.Value[i]),CornerRadius=new(8),
            BorderThickness=new(1),BorderBrush=Br("#52FFEFC6"),Width=size,Height=size};
        RenderOptions.SetBitmapScalingMode(pic,BitmapScalingMode.HighQuality);return pic;
    }
    static StackPanel Brand(bool themed){
        var mark=new Image{Source=logo.Value,Width=48,Height=48};
        RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
        return H(mark,V(Txt("伴 途",22,themed?Ivory:White,true),Txt("lumoway",11,themed?Gold:Mint,true)).Space(10)).Space(19,16,0,15);
    }
    Brush Journal(){
        if(endfield)return fieldPaper.Value;
        if(themeId>=3)return Landscape();
        if(darkJourney)return railTheme?cosmos.Value:street.Value;
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            dc.DrawRectangle(Wash("#D0E4E0","#EFE4CE",82),null,new Rect(0,0,1000,800));
            dc.DrawRectangle(new ImageBrush(skin.Image){Opacity=.075,Viewbox=new Rect(0,.05,.51,.94),Stretch=Stretch.UniformToFill},null,new Rect(0,0,1000,800));
            dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection{
                new(Br("#5CFDF7E6").Color,0),new(Br("#BDF8F2E3").Color,.54),new(Br("#40F4EBDD").Color,1)
            },90),null,new Rect(0,0,1000,800));
        }
        var brush=new DrawingBrush(group);brush.Freeze();return brush;
    }
    Border PaperTile(UIElement child)=>new(){
        Child=child,CornerRadius=new(endfield?2:10),BorderThickness=new(1),BorderBrush=Br(skin.Line),
        Padding=new(15,11,15,11),Background=Wash(skin.Panel,skin.PanelEnd)
    };
    Button InkButton(object label,Action click){
        var b=Btn(label,click);b.Background=darkJourney?Wash(skin.ButtonStart,skin.ButtonEnd,70):lightVariant?Wash(skin.RailButton,skin.Rail,70):Wash("#385770","#293B57",70);
        b.Foreground=Br(darkJourney?Night:Ivory);b.Padding=new(17,9,17,9);if(endfield)FieldAction(b,true);return b;
    }
    Guide[] Recent()=>s.Guides.Where(g=>g.Game==s.Active&&!s.Library.Any(a=>a.HiddenFromHome&&a.Matches(g))).DistinctBy(g=>g.Bv).Take(3).ToArray();

    // Public example bundled with the app. Offline fallback for records saved before duration was tracked.
    static readonly Lazy<Dictionary<string,int[]>> bundled=new(()=>{
        using var file=typeof(Main).Assembly.GetManifestResourceStream("GuideRunner.BundledCatalog.json");
        return file==null?new():JsonSerializer.Deserialize<Dictionary<string,int[]>>(file)??new();
    });
    internal static double PartDuration(string bv,int part,int total,Guide? g,Series? series){
        if(g is {Duration:>0})return g.Duration;
        int seconds=series?.Durations.ElementAtOrDefault(part-1)??0;
        if(seconds>0)return seconds;
        var offline=bundled.Value.GetValueOrDefault(bv);
        return total==offline?.Length?offline.ElementAtOrDefault(part-1):0;
    }
    internal static (double duration,int total,int completed) ProgressOf(Guide g,Series? series){
        var offline=bundled.Value.GetValueOrDefault(g.Bv)??Array.Empty<int>();
        int total=series?.Parts.Count??0;
        if(total==0)total=g.PartTotal>0?g.PartTotal:offline.Length;
        double duration=PartDuration(g.Bv,g.Part,total,g,series);
        if(total<g.Part)total=0;
        int complete=series?.Done.Count(i=>i>0&&(total==0||i<=total))??0;
        return (duration,total,complete);
    }
    // A manual completion belongs to the series. The playback position can still be mid-rewatch.
    static (double? overall,double? playback) Ratios(Guide g,(double duration,int total,int completed) info){
        var (duration,total,completed)=info;
        return (total>0?(double)completed/total:null,
            duration>0?Math.Clamp(g.Time/duration,0,1):null);
    }
    StackPanel ProgressRows(Guide g,Series? series){
        var info=ProgressOf(g,series);
        var (duration,total,completed)=info;
        var (overall,playback)=Ratios(g,info);
        string muted=paper?FadedInk:Soft;
        FrameworkElement Meter(string label,double? ratio,string text,bool album,string tip){
            string accent=album?(lightVariant?Bronze:darkJourney?skin.Accent:paper?"#8D5C23":Gold):(paper?Teal:Mint);
            var track=new Grid{Height=endfield?8:7,VerticalAlignment=VerticalAlignment.Center,Background=Br(lightVariant?skin.Chip:darkJourney?skin.Line:paper?"#E4DED2":"#35465D")};
            if(ratio is double value){
                track.ColumnDefinitions.Add(new(){Width=new(value,GridUnitType.Star)});
                track.ColumnDefinitions.Add(new(){Width=new(1-value,GridUnitType.Star)});
                Brush fill=wind&&themeId!=0?Br(accent):album?Wash("#B5813D","#EABC70"):Wash("#258283","#65C7B2");
                if(endfield&&album)fill=Br("#FAD400");
                track.Children.Add(new Border{Background=fill,CornerRadius=new(endfield?0:4)});
                if(endfield&&album)track.Children.Add(new Border{Background=stripes});
            }else track.Opacity=.45;
            track.SizeChanged+=(_,_)=>track.Clip=new RectangleGeometry(new Rect(track.RenderSize),endfield?0:4,endfield?0:4);
            var percent=Txt(ratio.HasValue?$"{Math.Floor(ratio.Value*100+1e-9)}%":"—",12,ratio.HasValue?accent:muted,true);
            percent.Width=44;percent.TextAlignment=TextAlignment.Right;
            var caption=Txt(label,12,accent,true);caption.Width=54;
            var numbers=Txt(text,12,muted);numbers.Width=132;
            var line=new DockPanel{ToolTip=tip};
            DockPanel.SetDock(caption,Dock.Left);line.Children.Add(caption);
            DockPanel.SetDock(numbers,Dock.Left);line.Children.Add(numbers);
            DockPanel.SetDock(percent,Dock.Right);line.Children.Add(percent);
            line.Children.Add(track);
            return line.Space(0,6);
        }
        string count=total>0?$"{completed} / {total} P":$"已完成 {completed} P";
        string time=Clock(g.Time)+(duration>0?" / "+Clock(duration):" · 待续播");
        return V(Meter("已完成",overall,count,true,total>0?$"已完成 {completed} P，剩余 {total-completed} P。按看完或手动标记的分 P 统计。":"总 P 数未知，可在分 P 管理中刷新目录。"),
            Meter("P"+g.Part,playback,time,false,duration>0?$"第 {g.Part} P 的播放位置，回看不会取消完成标记。":"续播后获取本集时长。"));
    }
    StackPanel HomeActions(Guide g,Button resume){
        var a=s.SeriesFor(g);
        var actions=H(resume,Small("选择分 P",()=>Browse(a)).Space(6),Star(a).Space(6),RecordMenu(a).Space(6));
        if(endfield)foreach(Button button in actions.Children)button.Padding=new(6,6,6,6);
        return actions;
    }
    TextBlock HomeTitle(Guide g){
        var name=Txt(g.Title.Length>0?g.Title:g.Bv,14,endfield?Graphite:White,true);
        name.MaxWidth=endfield?220:290;name.ToolTip=name.Text;name.HorizontalAlignment=HorizontalAlignment.Left;return name;
    }
    Border Adventure(Guide g){
        var a=s.SeriesFor(g);
        string ink=paper?Pen:White;
        var name=Txt(a.Title.Length>0?a.Title:g.Bv,15,ink,true);name.ToolTip=name.Text;
        var (duration,total,done)=ProgressOf(g,a);
        int marks=Pending(a);
        var summary=Txt((a.Author==""?"":a.Author+"   ·   ")+$"已完成 {done}"+(total>0?$" / {total} P":" P"),12,paper?FadedInk:Soft);
        var sub=Txt(Chapter(a,g.Part,"上次探索"),13,paper?Teal:Mint,true);
        sub.ToolTip=sub.Text;
        var bar=new ProgressBar{Minimum=0,Maximum=Math.Max(1,duration),Value=g.Time,Height=5,Foreground=Br("#229C92"),Background=Br("#35495E66"),BorderThickness=new(0)};
        var time=Txt(Clock(g.Time)+(duration>0?" / "+Clock(duration)+$"   {Math.Clamp((int)(100*g.Time/duration),0,100)}%":""),12,paper?FadedInk:Soft);
        var actions=H();
        if(marks>0)actions.Children.Add(Small($"{marks} 处待补",()=>Browse(a,2)).Space(0,0,6));
        actions.Children.Add(Star(a));actions.Children.Add(RecordMenu(a).Space(5));
        var play=paper?InkButton("继续探索",()=>Play(a,g.Part)):Btn("继续探索",()=>Play(a,g.Part),true);
        play.HorizontalAlignment=HorizontalAlignment.Right;
        var item=Row(V(name,summary.Space(0,3),sub.Space(0,7),Row(bar,time.Space(12)).Space(0,5)).Space(0,0,18),V(actions,play.Space(0,12)));
        return (paper?PaperTile(item):Tile(item,15)).Space(0,0,0,8);
    }
    void CommonKeys(){
        Section("常用快捷键");
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
        foreach(int i in new[]{Shortcut.Back,Shortcut.Toggle,Shortcut.Forward,Shortcut.Next}){
            var label=Txt(Shortcut.Title(i,s.Step),13,paper?Pen:White,true);
            var key=Txt(s.Bindings[i].ToString(),13,paper?Teal:Mint,true);
            var b=Btn(V(label,key.Space(0,4)),()=>ShowPage(-4));
            b.Padding=new(8,9,8,9);b.ToolTip="更改快捷键";b.Background=Br(paper?skin.Panel:Card);
            if(endfield)b.Template=UI.FlatButton;
            grid.Children.Add(b.Space(0,0,5));
        }
        page.Children.Add(grid);
    }
}
