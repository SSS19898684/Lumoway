namespace GuideRunner;

// Consume one spoken request on a menu visit, not on each screen within it.
// The recognizer sends cumulative revisions, including the final transcript.
internal sealed class GuideFollow {
    static readonly Regex Request=new(
        @"传送(?:到|至|去|过来|过去|一下|回|前往)|(?:打开|使用|点击)(?:一下)?传送|(?:点|选|使用|激活|解锁|去|前往|来到|(?<!看)到|回)[^，。！？,;；]{0,16}?(?:传送点|传送锚点|空间锚点|锚点|界域定锚|定锚|传送门)|"+
        @"(?:调(?:整|节|一下|下)?|改(?:变|一下)?|设置|切换|快进)(?:一下|下|游戏|游戏内|一下游戏)?(?:的)?时间|(?:时间|时钟)(?:往[前后]|快进|调|改|设置)|调到(?:早上|上午|中午|下午|晚上|夜晚|凌晨|明天|第二天|次日|黄昏|天亮|[零一两二三四五六七八九十\d]+点)|"+
        @"(?:换个?|切换|调整|更换|配置|编辑|组建)(?:一下|下)?(?:队伍|队友|阵容|编队)|(?:进入|打开|点开|切到|进|开|调出|呼出|点击|点进|查看|展开|切换到)(?:一下|下|这个|一个|我们的|游戏内|游戏的|游戏|左上角的?|右上角的?){0,3}"+
        @"(?:[大小]?地图|街区地图|区域地图|相机|照相机|拍照模式|功能菜单|快捷轮盘|绳网|绳匠手册|代理人界面|仓库|星轨航图|导航|手机|编组|编队|队伍配置|任务面板|任务页|生存索引|星际和平指南|时间|时钟|配队|队伍|队内|组队|搭档|系统(?:菜单|界面|设置)?|主菜单|菜单|派蒙|设置|背包|任务(?:栏|菜单|界面|列表)?|角色(?:界面|菜单|页面)|委托界面|活动界面)|"+
        @"(?:拍(?:一张|个|一下|张)?照|拍摄照片|合影留念)|(?:按|点)(?:一下|下|住)?(?:esc|逃脱键|[ml]键?(?![a-z]))|进入配队|配队界面|队伍配置|切换队员|切换角色阵容",
        RegexOptions.Compiled|RegexOptions.IgnoreCase);
    static readonly Regex Negative=new(@"不(?:要|用|必|需要|能|是|去|点|开|传送|建议|可以|让)|无需|别|禁止|没必要|取消|跳过",RegexOptions.Compiled);
    static readonly Regex Correction=new(@"说错了?|不对|应该是|我是说",RegexOptions.Compiled);
    const double Window=15;
    double pendingUntil,lastActivity,safeUntil;
    int fieldFrames;
    bool inMenu;
    string segment="";
    public bool Active {get;private set;}

    public void Reset(){
        ClearRequest();fieldFrames=0;safeUntil=0;inMenu=Active=false;
    }
    public void ClearRequest(){pendingUntil=0;segment="";}
    public void Hear(string words,bool final,double now){
        var text=Regex.Replace(words,@"\s+","");
        var corrected=Correction.Split(text);
        var phrase=corrected[^1];
        string cue="";
        foreach(var clause in Regex.Split(phrase,@"然后|接着|但是|而是|[，。！？,;；]")){
            if(Negative.IsMatch(clause))continue;
            foreach(Match m in Request.Matches(clause))cue=m.Value;
        }
        if(cue!=segment){
            if(cue.Length>0&&!inMenu)pendingUntil=now+Window;
            else if(segment.Length>0)pendingUntil=0;
        }
        if(cue.Length==0&&(corrected.Length>1||Negative.IsMatch(phrase)&&Request.IsMatch(phrase)))pendingUntil=0;
        segment=final?"":cue;
    }
    public GameView Observe(GameView view,double now){
        // The gold close icon can outlast the dial or keycap highlights during animation.
        if(view==GameView.Safe)safeUntil=now+1.2;
        else if(view==GameView.SystemPage&&now<safeUntil)return GameView.Safe;
        else if(view is GameView.Dialogue or GameView.Combat or GameView.Stealth)safeUntil=0;
        if(view is GameView.Dialogue or GameView.Combat or GameView.WorldMap){
            pendingUntil=0;fieldFrames=0;Active=inMenu=false;
            return view;
        }
        if(view==GameView.Exploration){
            if(Active&&++fieldFrames>=3){Active=inMenu=false;fieldFrames=0;safeUntil=0;}
            return view;
        }
        fieldFrames=0;
        // Never suppress combat indefinitely if the HUD disappears or changes layout.
        if(view==GameView.Unknown&&now-lastActivity>8)Active=inMenu=false;
        if(view is GameView.Safe or GameView.Stealth){
            lastActivity=now;Active=true;inMenu=false;
        }else if(view==GameView.SystemPage&&(inMenu||now<pendingUntil)){
            lastActivity=now;Active=inMenu=true;pendingUntil=0;
            return GameView.GuidedMenu;
        }else if(view==GameView.SystemPage)Active=false;
        return view;
    }
}