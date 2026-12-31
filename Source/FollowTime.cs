using static GuideRunner.UI;
namespace GuideRunner;

public sealed class FollowTime {
    public long TotalMs {get;set;}
    public DateOnly Day {get;set;}
    public long TodayMs {get;set;}
    long? previous;
    internal long Today(DateOnly day)=>day==Day?TodayMs:0;

    // Only the gaps between playback heartbeats count. Never persist a running clock.
    internal void Sample(bool playing,long now,DateTime local){
        long elapsed=now-(previous??now);
        previous=playing?now:null;
        // The WebView normally reports every 250 ms. Discard sleep and lost connections.
        if(elapsed is <=0 or >2500)return;
        var day=DateOnly.FromDateTime(local);
        TotalMs+=elapsed;
        TodayMs=Today(day)+Math.Min(elapsed,local.TimeOfDay.Ticks/TimeSpan.TicksPerMillisecond);
        Day=day;
    }
    internal void Track(bool playing)=>Sample(playing,Environment.TickCount64,DateTime.Now);
    internal static string Format(long ms){
        long seconds=ms/1000;
        return $"{seconds/3600}小时{seconds/60%60:00}分{seconds%60:00}秒";
    }
}

partial class Main {
    Border WelcomeCard(FrameworkElement banner){
        var time=s.TimeFor(s.Active);
        string accent=wind?skin.Accent:Mint;
        var total=Txt("",14,accent,true);
        var today=Txt("",14,accent,true);
        void Update(){
            total.Text=FollowTime.Format(time.TotalMs);
            today.Text=FollowTime.Format(time.Today(DateOnly.FromDateTime(DateTime.Now)));
        }
        var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        clock.Tick+=(_,_)=>Update();
        banner.Loaded+=(_,_)=>{Update();clock.Start();};
        banner.Unloaded+=(_,_)=>clock.Stop();
        Update();
        var line=H(Icon("\uE823",accent,14),Txt("累计探索",13).Space(8),total.Space(10),
            new Border{Background=Br("#50FFFFFF"),Width=1,Height=14}.Space(22,0,22),
            Txt("今日探索",13),today.Space(10));
        var bar=new Border{Child=line,Padding=new(wind?30:25,8,12,9),
            ToolTip="按攻略实际播放时间统计，暂停和缓冲不计时。今日探索在本地零点重新开始。"};
        var card=V(banner,bar);
        var box=new Border{Child=card,Background=wind?Wash(skin.Rail,skin.RailEnd):Br("#1D354A")};
        if(!endfield)box.SizeChanged+=(_,_)=>box.Clip=new RectangleGeometry(new Rect(box.RenderSize),15,15);
        return box;
    }
}
