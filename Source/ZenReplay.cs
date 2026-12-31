#if DEBUG
using System.IO;
namespace GuideRunner;
internal sealed partial class SystemPages {
    // Local regression clip, decoded at 8 fps, 960x540, BGRA. Inputs are simulated.
    internal static void ReplayZen(string path){
        var p=new SystemPages();
        var run=new Fight();
        var idle=new Fight();
        var single=new Fight();
        using var file=File.OpenRead(path);
        using var log=new StreamWriter("replay.csv");
        byte[] frame=new byte[960*540*4];
        int starts=0,ends=0,changes=0,frames=0;
        for(int n=0;file.Position<file.Length;n++){
            file.ReadExactly(frame);frames++;
            if(!Desktop.TestReadPatches(960,540,frame,p.pixels,Width,Height,Profile.Zen))throw new Exception("patches");
            var view=p.DetectZen();
            double t=n/8d;
            bool hit=t>=50&&t<65&&n%2==0||t is 69 or 107.5 or 107.875 or 190;
            if(p.ZenEnergyChanged)changes++;
            int edge=run.ActionSample(view,t,3,hit,false,p.ZenEnergyChanged);
            int control=idle.ActionSample(view,t,3,false,false,p.ZenEnergyChanged);
            int one=single.ActionSample(view,t,3,t is 75 or 107.5 or 190,false,p.ZenEnergyChanged);
            if(one==1&&(t<=107.5||t>108.25)||t==108.25&&!single.Active)
                throw new Exception($"Single attack confirmation failed at {t} s");
            if(edge==1)starts++;
            if(edge==-1)ends++;
            log.WriteLine($"{n},{view},{p.ZenEnergyVisible},{p.ZenEnergyChanged},{hit},{edge}");
            if(control!=0||edge==1&&(t<107.5||t>108)||edge==-1&&(t<154||t>158))
                throw new Exception($"Unexpected playback transition at {t} s");
        }
        if(starts!=1||ends!=1||changes==0||run.Active)throw new Exception("Expected one fight and stable recovery");
        log.WriteLine($"PASS {frames} frames, {changes} energy changes, one simulated fight, no idle triggers");
    }
}
#endif