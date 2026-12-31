namespace GuideRunner;

public readonly record struct Shortcut(Key Code,ModifierKeys Mods=ModifierKeys.Alt) {
    // Keep the original command numbers stable for existing profiles.
    public const int Toggle=0,Back=1,Repeat=2,Mark=3,Map=4,Pip=5,Through=6,Snapshot=7,Forward=8,Next=9,SmartPause=10;
    public static Shortcut[] Defaults()=>[new(Key.C),new(Key.X),new(Key.F),new(Key.F9),new(Key.F10),
        new(Key.F11),new(Key.F12),new(Key.F5),new(Key.V),new(Key.B),new(Key.Oem3)];
    public static readonly int[] Frequent=[Back,Toggle,Forward,Next,Repeat];
    public static string Title(int cmd,int step)=>cmd switch {
        Toggle=>"播放 / 暂停", Back=>$"快退 {step} 秒", Forward=>$"快进 {step} 秒",
        Next=>"下一 P",Repeat=>"重听上一句",Mark=>"添加待补标记",Map=>"放大视频小地图",Pip=>"切换画中画",
        Through=>"鼠标穿透",Snapshot=>"保存参考图",SmartPause=>"临时开关智能暂停", _=>"关闭"
    };
    public override string ToString(){
        string name=Code==Key.Oem3?"·":Code is >=Key.D0 and <=Key.D9?Code.ToString()[1..]:Code.ToString();
        return (Mods.HasFlag(ModifierKeys.Control)?"Ctrl + ":"")+(Mods.HasFlag(ModifierKeys.Alt)?"Alt + ":"")+
            (Mods.HasFlag(ModifierKeys.Shift)?"Shift + ":"")+name;
    }
    public bool Supported(){
        if((Mods&~(ModifierKeys.Alt|ModifierKeys.Control|ModifierKeys.Shift))!=0)return false;
        if(Code is >=Key.F1 and <=Key.F12)return !(Code==Key.F4&&Mods.HasFlag(ModifierKeys.Alt));
        return (Mods&(ModifierKeys.Control|ModifierKeys.Alt))!=0 &&
            Code is Key.Oem3 or >=Key.A and <=Key.Z or >=Key.D0 and <=Key.D9 or >=Key.NumPad0 and <=Key.NumPad9;
    }
    public bool Register(nint h,int id)=>Supported()&&Desktop.RegisterHotKey(h,id,0x4000u|(uint)Mods,(uint)KeyInterop.VirtualKeyFromKey(Code));
    public bool CanRegister(nint h){
        if(!Register(h,810))return false;
        Desktop.UnregisterHotKey(h,810);return true;
    }
    public static Shortcut[] Upgrade(Key[]? old){
        var result=Defaults();
        Key[] legacy=[Key.F6,Key.F7,Key.F8,Key.F9,Key.F10,Key.F11,Key.F12,Key.F5];
        if(old?.Length is 7 or 8){
            for(int i=0;i<old.Length;i++)if(old[i]!=legacy[i])result[i]=new(old[i]);
        }
        return result;
    }
    public static bool Valid(Shortcut[]? set)=>set!=null&&set.Length==Defaults().Length&&
        set.All(k=>k.Supported())&&set.Distinct().Count()==set.Length;
}
public sealed class SideButtons {
    int held=-1;
    public void Poll(bool active,int buttons,int first,int second,Action<int> run){
        if(!active){held=-1;return;}
        int pressed=buttons&~held;
        held=buttons;
        if((pressed&1)!=0&&first>=0)run(first);
        if((pressed&2)!=0&&second>=0)run(second);
    }
}
