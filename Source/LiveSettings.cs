namespace GuideRunner;

partial class Player {
    internal bool IsCurrent(string id,int game)=>guide.Id==id&&guide.Game==game;
    internal bool Playing(Series series)=>series.Matches(guide);
    internal void BringBack(){
        if(pip)SwitchPip();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
    }

    // Most overlay settings are read on every frame. These also own native
    // resources or playback state, so only reapply the values that changed.
    readonly record struct LiveOptions(double X,double Y,double Width,bool Through,bool Foreground,
        bool Map,bool Fixed,bool Speech,double Rate,int Step,string Process,bool Pause);
    LiveOptions ReadSettings()=>new(P.Pip[0],P.Pip[1],P.Pip[2],P.Through==true,P.ForegroundOnly,
        P.Map,P.Fixed,s.Speech,s.Rate,s.Step,P.Process,P.Pause);
    LiveOptions applied;
    Shortcut[] registered;
    readonly List<(Button button,int id)> commandButtons=[];
    void RefreshKeys(){
        if(!registered.SequenceEqual(s.Bindings)){
            if(!test&&hwnd!=0){
                for(int i=0;i<keys.Length;i++)if(keys[i])Desktop.UnregisterHotKey(hwnd,600+i);
                for(int i=0;i<keys.Length;i++)keys[i]=s.Bindings[i].Register(hwnd,600+i);
                if(keys.Any(k=>!k))Notice("快捷键冲突 "+Conflicts(),6);
                if(!keys[Shortcut.Through]||!keys[Shortcut.Pip])through=false;
            }
            registered=[..s.Bindings];
        }
        foreach(var (button,id) in commandButtons){
            button.ToolTip=Shortcut.Title(id,s.Step)+"    "+s.Bindings[id];
            if(id is Shortcut.Back or Shortcut.Forward){
                bool back=id==Shortcut.Back;
                button.Content=topbar.Children.Contains(button)?(back?"退 ":"进 ")+s.Step+" 秒":(back?"−":"+")+s.Step;
            }
        }
        mini.ToolTip="拖动定位 · 滚轮缩放 · "+s.Bindings[Shortcut.Through]+" 切换鼠标穿透";
    }
    internal void ApplySettings(){
        if(closed)return;
        var old=applied;
        var next=applied=ReadSettings();
        if(old.Step!=next.Step||!registered.SequenceEqual(s.Bindings))RefreshKeys();
        ApplyCaptionLabel();
        if(old.Speech!=next.Speech){
            if(s.Speech)voice??=new Voice(Text,status=>speech=status);
            else{voice?.Dispose();voice=null;ClearHints();}
        }
        if(old.Fixed!=next.Fixed)ClearHints();
        if(slow&&!s.Slow){slow=false;Send(new{op="rate",rate=restoreRate});}
        if(old.Rate!=next.Rate){
            if(slow)restoreRate=s.Rate;
            else if(ready)Send(new{op="rate",rate=s.Rate});
        }
        if(old.Map!=next.Map)InvalidateCrop();
        if(old.Map!=next.Map||old.Speech!=next.Speech)Configure();
        if(!pip)return;
        if((old.X,old.Y,old.Width)!=(next.X,next.Y,next.Width))PlacePip();
        if(old.Through!=next.Through||old.Foreground!=next.Foreground){
            through=next.Through&&!next.Foreground&&keys[Shortcut.Through]&&keys[Shortcut.Pip];
            allowControls=false;guardUntil=0;GuardMouse(gameInFront,Now);
        }
        bool rebound=old.Process!=next.Process;
        if(!P.FollowMenus||!s.Speech||!P.PauseMenus)follow.Reset();
        if(rebound||pages.Hidden&&(hiddenView==GameView.Dialogue?!P.PauseDialogue:!P.PauseMenus)){
            bool resume=pagePaused&&!byUs;
            ResetPages();Configure();
            if(resume&&ready&&!login)Send(new{op="play"});
        }
        if(rebound||!P.Combat){
            if(byUs&&ready&&!login){
                if(pages.Hidden)pagePaused=true;
                else Send(new{op="play"});
            }
            ResetFight();
        }else if(!old.Pause&&P.Pause&&fight.Active&&!pages.Hidden){
            EnterCombat();
        }else if(byUs&&!P.Pause){
            byUs=false;
            if(pages.Hidden)pagePaused=true;
            else if(ready&&!login)Send(new{op="play"});
        }
        UpdatePolling();Layer();
    }
}
