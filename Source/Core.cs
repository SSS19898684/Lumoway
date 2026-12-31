global using System.IO;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Windows;
global using System.Windows.Media;
global using System.Windows.Controls;
global using System.Windows.Input;
global using System.Windows.Threading;
global using System.Runtime.InteropServices;
global using System.Diagnostics;
namespace GuideRunner;

public record Mark(double Time,string Text);
public class Guide {
    public string Id {get;set;}="";
    public string Title {get;set;}="";
    public double Time {get;set;}
    public double Duration {get;set;}
    public int? SkippedPercent {get;set;}
    public int? JumpTarget {get;set;}
    public void RecordJump(int target){
        if(target==Part||Duration<=0)return;
        SkippedPercent=(int)Math.Clamp(Math.Floor(Time*100/Duration),0,100);
        JumpTarget=target;
    }
    public int PartTotal {get;set;}
    public int Game {get;set;}
    public double[] Crop {get;set;}=[.018,.025,.135,.24];
    public static double[] SilverCrop(bool enlarged)=>enlarged?[0,0,.25,4d/9]:[.045,.035,.108,.192];
    public static double[] GenshinCrop(bool enlarged)=>enlarged?[0,0,.30,.30*16/9]:[60d/1920,18d/1080,214d/1920,214d/1080];
    public bool ManualCrop {get;set;}
    // Older versions didn't set ManualCrop when a user picked a preset.
    internal bool HasPartCrop=>ManualCrop||!Crop.SequenceEqual(DefaultCrop(Game,Id));
    internal bool AutoMap=>Game!=Profile.PlayerOnly&&!HasPartCrop;
    internal void SetPartCrop(double[]? crop){
        ManualCrop=crop!=null;
        Crop=crop??DefaultCrop(Game,Id);
    }
    internal bool LegacyCrop=>Crop.SequenceEqual(new double[]{.018,.025,.135,.24});
    public static double[] DefaultCrop(int game,string id){
        if(game==Profile.Promilia)return [47d/1920,25d/1080,196d/1920,196d/1080];
        if(game==Profile.Endfield)return [64d/1920,68d/1080,196d/1920,196d/1080];
        if(game==Profile.Zen)return [1524d/1920,181d/1080,232d/1920,232d/1080];
        if(game==Profile.Rail)return [42d/1920,53d/1080,198d/1920,198d/1080];
        if(game==Profile.Silver)
            return SilverCrop(id.Split('?')[0]=="BV1pTCQzrEb8");
        if(game==0)return GenshinCrop(id.Split('?')[0] is "BV1Ah41117hc" or "BV1PyxQ6sEbH");
        return [.018,.025,.135,.24];
    }
    public List<Mark> Marks {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore] public string Bv=>Id.Split('?')[0];
    [System.Text.Json.Serialization.JsonIgnore] public int Part=>int.TryParse(Id.Split("?p=").Last(),out var p)?p:1;
    public string Link => "https://www.bilibili.com/video/"+Id;
    // Sharing text is accepted only from user input, never for WebView URL validation.
    public static string? FromShare(string input){
        var m=Regex.Match(input,@"(?<![a-zA-Z0-9])BV[a-zA-Z0-9]{10}(?![a-zA-Z0-9])/?(?:\?[a-zA-Z0-9_%&=.+~-]*)?",RegexOptions.IgnoreCase);
        return m.Success?Parse(m.Value):null;
    }
    public static string? Parse(string input){
        var m=Regex.Match(input.Trim(),@"^(?:https?://(?:www\.)?bilibili\.com/video/)?(BV[a-zA-Z0-9]{10})/?(?:[?#].*)?$",RegexOptions.IgnoreCase);
        if(!m.Success)return null;
        var p=Regex.Match(input,@"[?&]p=(\d{1,5})(?:[&#]|$)");
        return "BV"+m.Groups[1].Value[2..]+"?p="+(p.Success?Math.Max(1,int.Parse(p.Groups[1].Value)):1);
    }
}
public class Profile {
    public bool Map {get;set;}
    public bool Compass {get;set;}
    public bool Fixed {get;set;}
    public bool Combat {get;set;}
    public bool FollowMenus {get;set;}=true;
    public bool PauseMenus {get;set;}=true;
    public bool PauseDialogue {get;set;}=true;
    public bool Pause {get;set;}=true;
    public bool Fade {get;set;}=true;
    public bool Resume {get;set;}=true;
    public double Delay {get;set;}=3;
    public double Rewind {get;set;}=3;
    public double Alpha {get;set;}=.2;
    public double DirectionSize {get;set;}=26;
    public const int Rail=1;
    public const int Zen=2;
    public const int Silver=3;
    public const int Promilia=4,Endfield=5,Lumin=6;
    public const int PlayerOnly=7;
    // Null identifies profiles saved before passthrough was configured per game.
    public bool? Through {get;set;}
    public bool ForegroundOnly {get;set;}
    public bool SquareCompass {get;set;}
    public bool RoundInset {get;set;}
    public static string GameProcesses(int game)=>game switch{
        0=>"YuanShen|GenshinImpact",
        Rail=>"StarRail",
        Zen=>"ZenlessZoneZero",
        Promilia=>"AzurPromilia",
        Endfield=>"Endfield",
        Lumin=>"Lumin",
        Silver=>"SilverPalaceClient-Win64-Shipping|SilverPalaceClient",
        _=>""
    };
    // Foreground binding alone does not provide game-specific screen detection.
    public static bool Supported(int game)=>game is 0 or Rail or Zen or Silver or Promilia or Endfield;
    public static double[] DefaultMap(int game)=>game switch{
        0=>[167d/1920,125d/1080,214d/1920],
        Zen=>[1640d/1920,288d/1080,208d/1920],
        Promilia=>[145d/1920,123d/1080,180d/1920],
        Endfield=>[162d/1920,166d/1080,176d/1920],
        Rail=>[141d/1920,152d/1080,186d/1920],
        Silver=>[190d/1920,142d/1080,184d/1920],
        _=>[.081,.139,.119]
    };
    public static Profile Defaults(int game)=>new(){
        Through=game==Silver,Region=DefaultMap(game),Fixed=game==0,Compass=Supported(game),Map=Supported(game),
        Process=GameProcesses(game),Pip=(game is Zen or Rail or Promilia or Endfield)?[.04,.49,440]:game==Silver?[.04,.54,440]:[.735,.04,440]
    };
    public double[] Region {get;set;}=[.081,.139,.119];
    public double[]? MapPosition {get;set;}
    public double? MapSize {get;set;}
    public double[] Pip {get;set;}=[.735,.04,440];
    public string Process {get;set;}="";
}
public class Settings {
    public static readonly string[] Games=["原神","崩坏：星穹铁道","绝区零","白银之城","蓝色星原：旅谣","明日方舟：终末地","绿梦：时空之声","百搭小窗"];
#if DEBUG
    // Archive checks intentionally complete every part. Never reuse that progress.
    public static string Root {get;}=Environment.GetCommandLineArgs().Any(a=>a is "--update-test" or "--library-test" or "--controls-test" or "--theme-test" or "--preview-test")
        ?Path.Combine(AppContext.BaseDirectory,"TestRuns",Guid.NewGuid().ToString("N"))
        :Path.Combine(AppContext.BaseDirectory,"Data");
#else
    public static string Root => Path.Combine(AppContext.BaseDirectory,"Data");
#endif
    public int Active {get;set;}
    public bool GameThemes {get;set;}=true;
    public Profile[] Profiles {get;set;}=Games.Select((_,i)=>Profile.Defaults(i)).ToArray();
    public bool UpdatedMaps31 {get;set;}
    public bool PromiliaMapAligned {get;set;}
    public bool ZenDefaultsApplied {get;set;}
    public bool RailDefaultsApplied {get;set;}
    public bool SilverMapUpdated {get;set;}
    public bool SilverDefaultsApplied {get;set;}
    public bool ProcessDefaultsApplied {get;set;}
    public bool Speech {get;set;}=true;
    public bool CenterPrompts {get;set;}=true;
    public bool? Steps {get;set;}
    public bool EndingNotice {get;set;}=true;
    [System.Text.Json.Serialization.JsonIgnore] public bool ShowSteps=>CenterPrompts&&(Steps??Hints);
    public bool Hints {get;set;}=true;
    [System.Text.Json.Serialization.JsonIgnore] public bool ShowHints=>CenterPrompts&&Hints;
    [System.Text.Json.Serialization.JsonIgnore] public bool ShowCaptions=>CenterPrompts&&Captions;
    public double CaptionSize {get;set;}=22;
    public bool Captions {get;set;}=true;
    public bool Slow {get;set;}
    public bool PauseOnOpen {get;set;}=true;
    public double Rate {get;set;}=1;
    public double Opacity {get;set;}=1;
    public double Size {get;set;}=172;
    public double Seconds {get;set;}=4;
    public List<Series> Library {get;set;}=[];
    public Dictionary<int,FollowTime> FollowTimes {get;set;}=[];
    internal FollowTime TimeFor(int game){
        if(!FollowTimes.TryGetValue(game,out var value))FollowTimes[game]=value=new();
        return value;
    }
    public Series SeriesFor(Guide g){
        var a=Library.FirstOrDefault(item=>item.Matches(g));
        if(a==null){a=new Series{Bv=g.Bv,Game=g.Game,Title=g.Title,StartPart=g.Part};Library.Add(a);}
        return a;
    }
    public void ClearRecord(Series a){
        foreach(var g in Guides.Where(a.Matches))if(g.HasPartCrop)a.SavedCrops[g.Part]=g.Crop;
        Guides.RemoveAll(a.Matches);a.Done.Clear();a.BeforeAll=null;a.StartPart=1;
    }
    public List<Guide> Guides {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Key[]? Keys {get;set;}
    public Shortcut[] Bindings {get;set;}=Shortcut.Defaults();
    public int Step {get;set;}=5;
    public int MouseBack {get;set;}=-1;
    public int MouseForward {get;set;}=-1;
    public void NormalizeShortcuts(){
        if(Keys!=null){Bindings=Shortcut.Upgrade(Keys);Keys=null;}
        if(Bindings is {Length:Shortcut.Next}&&Bindings.All(k=>k.Supported())&&Bindings.Distinct().Count()==Bindings.Length){
            var next=Enumerable.Range(0,26).Select(n=>new Shortcut((Key)((int)Key.A+(n+1)%26))).First(k=>!Bindings.Contains(k));
            Bindings=[..Bindings,next];
        }
        if(Bindings is {Length:Shortcut.SmartPause})
            Bindings=[..Bindings,Shortcut.Defaults()[Shortcut.SmartPause]];
        if(!Shortcut.Valid(Bindings))Bindings=Shortcut.Defaults();
        Step=Math.Clamp(Step,1,15);
        if(!Shortcut.Frequent.Contains(MouseBack))MouseBack=-1;
        if(!Shortcut.Frequent.Contains(MouseForward))MouseForward=-1;
    }
    public static string FileName=>Path.Combine(Root,"preferences.json");
    internal void Upgrade(){
        NormalizeShortcuts();
        if(!PromiliaMapAligned){
            // Only replace the oversized circle from the reported 1080p layout.
            var p=Profiles[Profile.Promilia];
            if(p.Region.SequenceEqual(new[]{146d/1920,151.5/1080,280d/1920}))
                p.Region=Profile.DefaultMap(Profile.Promilia);
            PromiliaMapAligned=true;
        }
        Steps??=Hints;
        foreach(var g in Guides)SeriesFor(g);
        for(int i=0;i<Profiles.Length;i++)Profiles[i].Through??=i==Profile.Silver;
        if(Profiles[0].Region.SequenceEqual(new double[]{.081,.139,.119}))
            Profiles[0].Region=Profile.DefaultMap(0);
        foreach(var g in Guides.Where(g=>g.Game==0&&!g.ManualCrop&&g.LegacyCrop))
            g.Crop=Guide.DefaultCrop(0,g.Id);
        if(!UpdatedMaps31){
            foreach(int game in new[]{Profile.Promilia,Profile.Endfield}){
                var p=Profiles[game];
                if(p.Process=="")p.Process=Profile.GameProcesses(game);
                if(p.Pip.SequenceEqual(new double[]{.735,.04,440}))p.Pip=Profile.Defaults(game).Pip;
                if(p.Region.SequenceEqual(new double[]{.081,.139,.119})){
                    p.Region=Profile.DefaultMap(game);
                    if(!p.Compass&&!p.Map&&!p.Fixed)p.Compass=p.Map=true;
                }
                foreach(var g in Guides.Where(g=>g.Game==game&&!g.ManualCrop&&g.LegacyCrop))
                    g.Crop=Guide.DefaultCrop(game,g.Id);
            }
            // Recheck only machine-learned crops. Manual overrides stay in place.
            foreach(var series in Library)series.DetectedCrop=null;
            UpdatedMaps31=true;
        }
        if(!ZenDefaultsApplied){
            var zen=Profiles[Profile.Zen];
            var stock=Profile.Defaults(Profile.Zen);
            if(zen.Process=="")zen.Process=stock.Process;
            if(zen.Region.SequenceEqual(new double[]{.081,.139,.119})){
                zen.Region=stock.Region;
                if(!zen.Compass&&!zen.Map&&!zen.Fixed)zen.Compass=zen.Map=true;
            }
            if(zen.Pip.SequenceEqual(new double[]{.735,.04,440}))zen.Pip=stock.Pip;
            foreach(var g in Guides.Where(g=>g.Game==Profile.Zen&&!g.ManualCrop&&g.LegacyCrop))
                g.Crop=Guide.DefaultCrop(g.Game,g.Id);
            ZenDefaultsApplied=true;
        }
        if(!RailDefaultsApplied){
            var rail=Profiles[Profile.Rail];
            var stock=Profile.Defaults(Profile.Rail);
            if(rail.Process=="")rail.Process=stock.Process;
            if(rail.Region.SequenceEqual(new double[]{.081,.139,.119})){
                rail.Region=stock.Region;
                if(!rail.Compass&&!rail.Map&&!rail.Fixed)rail.Compass=rail.Map=true;
            }
            if(rail.Pip.SequenceEqual(new double[]{.735,.04,440}))rail.Pip=stock.Pip;
            foreach(var g in Guides.Where(g=>g.Game==Profile.Rail&&!g.ManualCrop&&g.LegacyCrop))
                g.Crop=Guide.DefaultCrop(g.Game,g.Id);
            RailDefaultsApplied=true;
        }
        var silver=Profiles[Profile.Silver];
        if(!SilverDefaultsApplied&&silver.Process==""&&silver.Region.SequenceEqual(new double[]{.081,.139,.119})){
            var stock=Profile.Defaults(Profile.Silver);
            silver.Process=stock.Process;
            silver.Region=stock.Region;
            if(!silver.Fixed&&!silver.Compass&&!silver.Map) silver.Compass=silver.Map=true;
            if(silver.Pip.SequenceEqual(new double[]{.735,.04,440}))silver.Pip=stock.Pip;
        }
        SilverDefaultsApplied=true;
        // Fill old blank bindings once. A later manual clear must stay cleared.
        if(!ProcessDefaultsApplied){
            for(int i=0;i<Profile.PlayerOnly;i++)
                if(string.IsNullOrWhiteSpace(Profiles[i].Process))Profiles[i].Process=Profile.GameProcesses(i);
            ProcessDefaultsApplied=true;
        }
        if(!SilverMapUpdated){
            if(silver.Region.SequenceEqual(new double[]{139d/1920,149d/1080,200d/1920}))
                silver.Region=Profile.DefaultMap(Profile.Silver);
            foreach(var g in Guides.Where(g=>g.Game==Profile.Silver&&!g.ManualCrop&&g.Crop.SequenceEqual(new double[]{.015,.036,.115,.20444})))
                g.Crop=Guide.DefaultCrop(g.Game,g.Id);
            SilverMapUpdated=true;
        }
    }
    public static Settings Load(){
        Directory.CreateDirectory(Root);
        try{
            if(File.Exists(FileName)){
                var state=JsonSerializer.Deserialize<Settings>(File.ReadAllText(FileName))??new();
                if(state.Profiles.Length!=Games.Length||state.Active<0||state.Active>=Games.Length)
                    throw new JsonException();
                state.Upgrade();
                return state;
            }
        }catch(JsonException){
            File.Copy(FileName,FileName+".bad",true);
            if(File.Exists(FileName+".bak")){
                try{
                    var backup=JsonSerializer.Deserialize<Settings>(File.ReadAllText(FileName+".bak"));
                    if(backup!=null&&backup.Profiles.Length==Games.Length&&backup.Active>=0&&backup.Active<Games.Length){
                        backup.Upgrade();File.Copy(FileName+".bak",FileName,true);return backup;
                    }
                }catch(JsonException){}
            }
        }
        return new(){Steps=true};
    }
    public void Save(){
        UpdatedMaps31=ZenDefaultsApplied=RailDefaultsApplied=SilverDefaultsApplied=SilverMapUpdated=ProcessDefaultsApplied=true;
        File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
        if(File.Exists(FileName))File.Replace(FileName+".tmp",FileName,FileName+".bak");
        else File.Move(FileName+".tmp",FileName);
    }
}

public sealed class HintFilter {
    Hint? last,candidate;
    double due;
    public void Reset(){last=candidate=null;}
    public void Accept(string words,bool final,bool north,double now,double silence=0){
        var h=Directions.Parse(words,north);
        if(h!=last){
            candidate=h;
            bool unfinished=h!=null&&h.Source.Length==1&&words.EndsWith(h.Source);
            due=now+(unfinished?Math.Clamp(.34-silence,0,.34):0);
        }
        if(final||h!=null&&!words.EndsWith(h.Source))due=now;
        last=final?null:h;
    }
    public Hint? Poll(double now){
        if(now<due)return null;
        var h=candidate;candidate=null;return h;
    }
}
public record Hint(int Index,string Label,string Source);
public static class Directions {
    public static string[] Names=["北","东北","东","东南","南","西南","西","西北"];
    public static string[] Arrows=["↑","↗","→","↘","↓","↙","←","↖"];
    internal static readonly string[] Relative=["上","右上","右","右下","下","左下","左","左上"];
    static readonly Regex Pattern=new(@"(?:十二|十一|十|一|两|二|三|四|五|六|七|八|九|\d{1,2})点(?:钟|半)|东[北南]|西[北南]|[左右][上下]|[东西南北左右上下]",RegexOptions.Compiled);
    public static Hint? Parse(string input,bool fixedNorth=true) {
        var text=Regex.Replace(input,@"[\s，。、！,.!？?]","").Replace("小地图片","小地图").Replace("小地途","小地图");
        text=Regex.Replace(text,@"([东西南北左右上下])\1+","$1");
        text=Regex.Replace(text,@"(地图(?:的|往)?)佐","${1}左");

        text=Regex.Replace(text,@"(地图(?:的|往)?)又(?=[上下](?:角|方|脚|边|$))","${1}右");
        text=Regex.Split(text,"不对|说错了|应该是|改成|我是说")[^1];
        Hint? result=null;
        foreach(Match m in Pattern.Matches(text)){
            var s=m.Value;var before=text[..m.Index];var after=text[(m.Index+m.Length)..];
            var prefix=before.Length>10?before[^10..]:before;
            if(Regex.IsMatch(prefix,"不要|别往|别去|不能|不是|不往|千万别|不用|不要去|不走")){result=null;continue;}
            bool map=Regex.IsMatch(prefix,@"地图(?:的|往|再|向|看|在|朝|走|转|最|正|这|边|我|们|上|面|方|里|往|到){0,6}$");
            bool move=Regex.IsMatch(prefix,@"(?:向|朝|往|看|转到|走到|面朝|转|正|是)$");
            bool suffix=Regex.IsMatch(after,@"^(边|侧|方|方向|角|手边|走|去|飞|转|面|看|跑)");
            if(s.Contains('点')){
                var n=s.Split('点')[0].Replace("两","二");
                int hour=int.TryParse(n,out var x)?x:Array.IndexOf(new[]{"","一","二","三","四","五","六","七","八","九","十","十一","十二"},n);
                if(hour is <1 or >12||(!map&&!move&&!after.StartsWith("方向")))continue;
                double a=(hour%12+(s.EndsWith("半")?.5:0))*30;
                result=new((int)Math.Round(a/45)%8,s,s);continue;
            }
            if(s=="东"&&after.StartsWith("西")||s=="西"&&before.EndsWith("东")&&!after.StartsWith("南")||s=="上"&&after.StartsWith("次")||s=="下"&&before.EndsWith("一"))continue;
            int index=Array.IndexOf(Names,s);
            if(index>=0) {
                if(s.Length>1||map||suffix||move||text==s) result=new(fixedNorth?index:-1,s,s);
                continue;
            }
            int rel=Array.IndexOf(Relative,s);
            if(rel<0)continue;
            if(map&&s=="上"&&Regex.IsMatch(after,"^(有|的|出现|显示|标|能|可以|找|会)"))continue;
            if(map||text==s||text==s+"边"||text==s+"角"||text==s+"方"){
                result=new(rel,fixedNorth?Names[rel]+" · "+s:s,s);continue;
            }
            if(!move)continue;
            if(after.StartsWith("跳")||after.StartsWith("爬")||after.StartsWith("落"))result=new(-1,"往"+s+after[0],s);
            else if(suffix||after.Length==0)result=new(-1,"向"+s,s);
        }
        return result;
    }
}

public class Fight {
    public bool Active {get;private set;}
    public bool Ignore {get;private set;}
    public double Started {get;private set;}
    readonly Queue<double> attacks=new();
    double last=-100,bar=-100,heldSince=-1;
    int turnFrames;
    double fieldSince=-1,firstTurn;
    // Action animations and loading screens are not evidence of leaving battle.
    internal int TurnSample(GameView view,double time,double delay){
        if(view!=GameView.Exploration)fieldSince=-1;
        if(view==GameView.Combat){
            if(turnFrames==0)firstTurn=time;
            turnFrames=Math.Min(2,turnFrames+1);
            if(turnFrames==2&&!Active&&!Ignore){
                Active=true;Started=firstTurn;return 1;
            }
        }else turnFrames=0;
        if(view==GameView.Exploration&&(Active||Ignore)){
            if(fieldSince<0)fieldSince=time;
            if(time-fieldSince>=delay){
                bool wasActive=Active;
                Clear();return wasActive?-1:0;
            }
        }
        return 0;
    }
    // In Promilia the COMBO panel follows the hit. Retain one recent input
    // across that short delay, but never across a menu or focus change.
    double promiliaAttack=-100,promiliaGap=-1;
    internal int PromiliaSample(GameView view,double time,double delay,bool hit,bool held){
        // One uncertain frame shouldn't restart the entire exit delay. Never
        // count the gap as exploration or bridge sustained combat/loading.
        if(promiliaGap>=0){
            if(view==GameView.Exploration&&time-promiliaGap<=.25)
                fieldSince+=time-promiliaGap;
            else fieldSince=-1;
            promiliaGap=-1;
        }
        if(fieldSince>=0&&view is GameView.Unknown or GameView.Combat&&
            !hit&&!held&&time-promiliaAttack>.8){
            promiliaGap=time;
            return 0;
        }
        if(view is GameView.Exploration or GameView.Combat){
            if(hit||held)promiliaAttack=time;
        }else promiliaAttack=-100;
        if(view==GameView.Combat&&!Active&&!Ignore&&time-promiliaAttack>.8)
            view=GameView.Unknown;
        return TurnSample(view,time,delay);
    }
    // Aggro alone replaces the field HUD. Do not carry air attacks across that transition.
    internal int ActionSample(GameView view,double time,double delay,bool hit,bool held,bool energyChanged,bool allowHeldStart=false){
        if(view is GameView.SystemPage or GameView.Dialogue or GameView.GuidedMenu or GameView.WorldMap or GameView.Camera){
            LoseFocus();return 0;
        }
        if(Active||Ignore)return TurnSample(view,time,delay);
        if(view!=GameView.Combat){
            // A continuous press can cross into combat. Start its timer only in combat.
            bool carry=view==GameView.Exploration&&held&&(hit||heldSince>=0);
            LoseFocus();
            if(carry)heldSince=time;
            return 0;
        }
        if(turnFrames==0&&heldSince>=0)heldSince=time;
        turnFrames=Math.Min(2,turnFrames+1);
        while(attacks.Count>0&&time-attacks.Peek()>1.25)attacks.Dequeue();
        // A change must follow an attack in the same encounter, never precede it.
        bool confirmed=energyChanged&&attacks.Count>0&&time-attacks.Peek()<=.8;
        if(hit)attacks.Enqueue(time);
        if(!held)heldSince=-1;
        // Endfield may reveal the challenge HUD after the attack button went
        // down. Only count the hold from the first confirmed combat frame.
        else if(heldSince<0&&(hit||allowHeldStart))heldSince=time;
        if(turnFrames==2&&(confirmed||attacks.Count>=2||heldSince>=0&&time-heldSince>=.45)){
            Started=attacks.Count>0?attacks.Peek():heldSince;
            Active=true;return 1;
        }
        return 0;
    }
    public void BeginPreview(double time){Clear();Started=time;Active=true;}
    public void LoseFocus(){
        attacks.Clear();heldSince=-1;bar=promiliaAttack=-100;turnFrames=0;fieldSince=promiliaGap=-1;
    }
    public void ReturnToWorld(double time){
        LoseFocus();
        if(Active)last=time; // Time spent in menus is not a combat timeout.
    }
    public void Override(){Ignore=true;Active=false;attacks.Clear();}
    public void Clear(){Ignore=Active=false;LoseFocus();last=-100;}
    public int Tick(double time,bool hit,bool enemy,bool moving,double delay,bool held=false,bool? exploring=null){
        if(enemy)bar=time;
        if(hit){attacks.Enqueue(time);last=time;}
        if(!held)heldSince=-1;
        else if(heldSince<0&&hit)heldSince=time;
        bool charged=heldSince>=0&&time-heldSince>=.85&&!moving;
        if(heldSince>=0&&held)last=time;
        while(attacks.Count>0&&time-attacks.Peek()>2.4)attacks.Dequeue();
        if(Ignore){if(time-last>delay+2) Clear();return 0;}
        if(!Active && (charged||attacks.Count>=3) && time-bar<1.2){
            Started=attacks.Count>0?attacks.Peek():heldSince;Active=true;return 1;
        }
        // Silver requires a positive field HUD. Only Genshin uses the movement/bar timeout.
        if(Active&&time-last>=delay&&(exploring??(moving||time-bar>1.4||time-last>=delay+5))){
            Clear();return -1;
        }
        return 0;
    }
}
