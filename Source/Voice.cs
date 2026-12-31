using SherpaOnnx;
using System.Threading.Channels;
namespace GuideRunner;
public class Decoder:IDisposable {
    readonly OnlineRecognizer engine;
    readonly KeywordSpotter spotter;
    OnlineStream spot;
    string recentKey="";
    int keyAge=100000;
    int quiet;
    public double QuietSeconds=>quiet/16000.0;
    OnlineStream stream;
    string prev="";
    public Decoder(){
        string root=Path.Combine(AppContext.BaseDirectory,"Models");
        string Model(string prefix)=>Directory.GetFiles(root,prefix+"*.onnx").Single();
        var config=new OnlineRecognizerConfig();
        config.FeatConfig.SampleRate=16000;
        config.FeatConfig.FeatureDim=80;
        config.ModelConfig.Transducer.Encoder=Model("encoder");
        config.ModelConfig.Transducer.Decoder=Model("decoder");
        config.ModelConfig.Transducer.Joiner=Model("joiner");
        config.ModelConfig.Tokens=Path.Combine(root,"tokens.txt");
        config.ModelConfig.NumThreads=1;
        config.ModelConfig.Provider="cpu";
        config.EnableEndpoint=1;
        config.Rule2MinTrailingSilence=1.1f;
        config.Rule3MinUtteranceLength=9;
        config.DecodingMethod="modified_beam_search";config.MaxActivePaths=6;
        config.HotwordsFile=Path.Combine(root,"directions.txt");
        config.HotwordsScore=1.1f;config.ModelConfig.ModelingUnit="cjkchar";
        engine=new(config);
        string sub=Path.Combine(root,"kws");
        var kw=new KeywordSpotterConfig();
        kw.FeatConfig.FeatureDim=80;kw.FeatConfig.SampleRate=16000;
        kw.ModelConfig.Transducer.Encoder=Directory.GetFiles(sub,"encoder*.onnx")[0];
        kw.ModelConfig.Transducer.Decoder=Directory.GetFiles(sub,"decoder*.onnx")[0];
        kw.ModelConfig.Transducer.Joiner=Directory.GetFiles(sub,"joiner*.onnx")[0];
        kw.ModelConfig.Tokens=Path.Combine(sub,"tokens.txt");
        kw.ModelConfig.Provider="cpu";kw.ModelConfig.NumThreads=1;
        kw.KeywordsFile=Path.Combine(sub,"words.txt");
        kw.KeywordsScore=1.45f;kw.KeywordsThreshold=.30f;kw.NumTrailingBlanks=1;kw.MaxActivePaths=6;
        spotter=new(kw);spot=spotter.CreateStream();
        stream=engine.CreateStream();stream.AcceptWaveform(16000,new float[2400]);
    }
    public void Reset(){quiet=0;keyAge=100000;recentKey="";spot.Dispose();spot=spotter.CreateStream();stream.Dispose();stream=engine.CreateStream();stream.AcceptWaveform(16000,new float[2400]);prev="";}
    public void Feed(byte[] pcm,Action<string,bool> notify){
        var a=new float[pcm.Length/2];
        for(int i=0;i<a.Length;i++)a[i]=BitConverter.ToInt16(pcm,i*2)/32768f;
        foreach(var x in a)quiet=Math.Abs(x)>.01f?0:Math.Min(16000,quiet+1);
        keyAge=Math.Min(100000,keyAge+a.Length);
        spot.AcceptWaveform(16000,a);
        while(spotter.IsReady(spot)){
            spotter.Decode(spot);
            var key=spotter.GetResult(spot).Keyword;
            if(!string.IsNullOrWhiteSpace(key)){recentKey=key;keyAge=0;spotter.Reset(spot);}
        }
        stream.AcceptWaveform(16000,a);
        while(engine.IsReady(stream)){
            engine.Decode(stream);
            var s=engine.GetResult(stream).Text.Trim();
            bool end=engine.IsEndpoint(stream);
            // Require agreement on a map reference before resolving the homophones 又 / 有.
            if(keyAge<19500&&recentKey.EndsWith("右")&&recentKey.Contains("图")&&!s.Contains("不要"))
                s=Regex.Replace(s,@"(地图(?:的|往)?)(?:有$|又)","${1}右");
            if(s.Length>0&&(prev!=s||end))notify(s,end);
            prev=s;
            if(end){recentKey="";engine.Reset(stream);prev="";}
        }
    }
    public void Dispose(){spot.Dispose();spotter.Dispose();stream.Dispose();engine.Dispose();}
}
public sealed class Voice : IDisposable {
    readonly Channel<(byte[] audio,double time,int tag)> queue=Channel.CreateBounded<(byte[],double,int)>(new BoundedChannelOptions(20){FullMode=BoundedChannelFullMode.DropOldest});
    int generation;
    public Voice(Action<string,bool,double,double> text,Action<string> status){
        var ui=Dispatcher.CurrentDispatcher;
        Task.Run(async ()=>{
            try{
                using var dec=new Decoder();
                _ = ui.BeginInvoke(()=>status("识别就绪"));
                int tag=0;
                await foreach(var item in queue.Reader.ReadAllAsync()){
                    if(item.tag!=generation)continue;
                    if(tag!=item.tag){dec.Reset();tag=item.tag;}
                    dec.Feed(item.audio,(s,end)=>{
                        double silence=dec.QuietSeconds;
                        ui.BeginInvoke(()=>{if(item.tag==generation)text(s,end,item.time,silence);});
                    });
                }
            }catch(Exception e){_ = ui.BeginInvoke(()=>status("识别失败 "+e.Message));}
        });
    }
    public void Feed(byte[] pcm,double time)=>queue.Writer.TryWrite((pcm,time,generation));
    public void Reset()=>Interlocked.Increment(ref generation);
    public void Dispose(){Reset();queue.Writer.TryComplete();}
}
