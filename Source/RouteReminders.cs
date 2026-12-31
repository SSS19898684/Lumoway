namespace GuideRunner;

// The recognizer emits revisions of an entire utterance. Rebuild its steps
// on each revision and retain only finalized steps across utterances.
internal sealed class RouteReminders {
    const string Direction=@"(?:[左右][上下]|[东西][南北]|[上下左右东西南北]|(?:十二|十一|十|[一两二三四五六七八九]|1[012]|[1-9])点(?:钟|半))";
    const string Action=@"(?:直走|直行|往前走|往前跑|向前走|回头|掉头|上楼梯?|下楼梯?|上电梯|坐电梯|过桥|进门|出门|开门|跳下去|爬上去|传送|接取任务|接任务|交付任务|提交任务|交任务|追踪任务|跟踪任务|领取奖励|对话|交谈|调查(?:线索)?|互动|交互|拾取|采集|收集|击败|打败|跟随|解谜|解锁|启动机关|开启机关|打开宝箱|开宝箱|拿宝箱|打开地图|打开背包|使用道具|提交道具)";
    static readonly Regex Steps=new(
        @"(?<negative>不要|别再|别去|别往|不用|不需要|不必|不能|不是|不往|别|无需|不走|没有|并非)|"+
        @"(?<join>然后|接着|随后|之后|接下来|再|最后|[，,、。；;])|"+
        @"(?<action>"+Action+@")|"+
        @"(?<move>(?:小?地图(?:的|往|向|朝|正|看|在){0,3}|往|向|朝|转到|走到|面朝|去(?=(?:[东西][南北]|[东西南北]边)(?:$|方向|走|跑|飞|然后|再|接着|[，,。；;]))|正))?"+
        @"(?<dir>"+Direction+@")(?<verb>转弯?|拐弯?|跳|爬|飞|走|跑|方向|边|方|面|角)?",
        RegexOptions.Compiled);
    static readonly Regex Correction=new(@"不对|说错了?|应该是|改成|我是说",RegexOptions.Compiled);
    static readonly Regex Explicit=new(@"(?<!不是)(?<!没有)(?<!并非)(?:连续任务|连环任务|系列任务|任务链|后续任务|连续方向)",RegexOptions.Compiled);
    readonly List<string> previous=new(4);
    string current="";
    double until,showAt;
    public string Visible(double now)=>now>=showAt&&now<until?current:"";
    public void Reset(){previous.Clear();current="";until=showAt=0;}

    public void Accept(string words,bool final,double now,double seconds){
        var text=Regex.Replace(words,@"\s+","").Replace("小地途","小地图").Replace("小地图片","小地图");
        var parts=Correction.Split(text);
        if(parts.Length>1)previous.Clear();
        text=parts[^1];
        if(now>=until||Regex.IsMatch(text,@"^(?:重新开始|下一条路线|下一个点位)"))previous.Clear();
        var steps=new List<string>(previous);
        bool negative=false,joined=false,unfinished=false;
        foreach(Match m in Steps.Matches(text)){
            if(m.Groups["negative"].Success){negative=true;continue;}
            if(m.Groups["join"].Success){negative=false;joined=true;continue;}
            if(negative)continue;
            var step=m.Groups["action"].Value;
            if(step.Length==0){
                string dir=m.Groups["dir"].Value,verb=m.Groups["verb"].Value;
                bool moving=m.Groups["move"].Success;
                int end=m.Index+m.Length;
                if(dir=="东"&&end<text.Length&&text[end]=='西'||dir=="西"&&m.Index>0&&text[m.Index-1]=='东')continue;
                if(end<text.Length&&((dir=="上"&&"有的次显示".Contains(text[end]))||
                    (dir=="下"&&"一个次期".Contains(text[end]))))continue;
                bool imperative=verb is "转" or "转弯" or "拐" or "拐弯" or "走" or "跑" or "飞" or "跳" or "爬";
                bool listStart=m.Index==0&&end<text.Length&&Regex.IsMatch(text[end..],@"^(然后|再|接着|随后|[，,、；;])");
                if(!moving&&!imperative&&!joined&&!listStart&&m.Value!=text&&!text[..m.Index].EndsWith("先"))continue;
                if(!moving&&!imperative&&verb==""&&end<text.Length&&!Regex.IsMatch(text[end..],@"^(然后|再|接着|随后|[，,、。；;])"))continue;
                if(!imperative&&end<text.Length&&text[end]=='有')continue;
                step=(verb is "跳" or "爬" or "走" or "跑" or "飞"?"往":"")+dir+(imperative?verb:"");
                unfinished=dir.Length==1&&verb==""&&end==text.Length;
            }
            if(steps.Count==0||steps[^1]!=step||joined||m.Index==0&&previous.Count>0)steps.Add(step);
            joined=false;
        }
        bool fresh=steps.Count>previous.Count;
        if(steps.Count>4)steps.RemoveRange(0,steps.Count-4);
        string label=Explicit.Match(text).Value;
        if(steps.Count>1)label=string.Join("  →  ",steps);
        if(label!=current||fresh&&final){
            current=label;
            showAt=now+(!final&&unfinished?.34:0);
            until=now+seconds;
        }
        if(final){
            showAt=now;
            if(fresh)until=now+seconds;
            previous.Clear();
            if(now<until)previous.AddRange(steps);
        }
    }
}
