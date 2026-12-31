#if DEBUG
using OpenCvSharp;
namespace GuideRunner;

partial class Calibrate {
    public static void CheckScope(Action<bool,string> check){
        foreach(string label in new[]{"仅本 P","整套攻略","取消"}){
            var frame=new System.Windows.Media.Imaging.RenderTargetBitmap(960,540,96,96,PixelFormats.Pbgra32);
            var dialog=new Calibrate(frame){WindowStartupLocation=WindowStartupLocation.Manual,Topmost=false,ShowActivated=false,Left=-5000,Top=-5000};
            dialog.ContentRendered+=(_,_)=>{
                Canvas.SetLeft(dialog.box,dialog.ActualWidth*.1);Canvas.SetTop(dialog.box,dialog.ActualHeight*.15);
                dialog.box.Width=dialog.ActualWidth*.2;dialog.box.Height=dialog.ActualHeight*.35;
                dialog.FinishSelection(true);dialog.UpdateLayout();
                check(dialog.choices.IsVisible&&Canvas.GetTop(dialog.choices)>dialog.ActualHeight*.5,"scope controls below selection");
                var button=((StackPanel)dialog.choices.Child).Children.OfType<Button>().Single(b=>Equals(b.Content,label));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            check((dialog.ShowDialog()==true)==(label!="取消")&&dialog.EntireGuide==(label=="整套攻略")&&
                Math.Abs(dialog.Selection![2]-.2)<.001,"manual dialog "+label);
        }
    }
}
static class VideoMapChecks {
    public static void Run(Action<bool,string> check){
        Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        Calibrate.CheckScope(check);
        var settings=new Settings();
        Guide Part(int game,int number){
            string id="BV1234567890?p="+number;
            return new Guide{Game=game,Id=id,Crop=Guide.DefaultCrop(game,id)};
        }
        for(int game=0;game<Settings.Games.Length;game++){
            var a=Part(game,1);var b=Part(game,2);var c=Part(game,3);
            settings.Guides.AddRange([a,b,c]);
            var series=settings.SeriesFor(a);
            bool auto=game!=Profile.PlayerOnly;
            check(series.ShouldDetect(a)==auto&&series.MapCrop==null,$"game {game} isolated defaults");
            double[] detected=[.13,.09,.18,.32],shared=[.04,.08,.25,.44],custom=[.1,.09,.2,.36];
            series.DetectedCrop=detected;
            check(series.CropFor(b)==(auto?detected:b.Crop)&&!series.ShouldDetect(b),$"game {game} detection scope");
            if(game==Profile.Endfield){
                series.DetectedCrop=[.035,.066,.099,.176];
                check(series.ShouldDetect(b)&&series.CropFor(b)==series.DetectedCrop,"Endfield rechecks cached native map");
                series.CalibrateMap(b,custom,false);
                check(!series.ShouldDetect(b)&&series.ShouldDetect(c),"Endfield manual crop stops recheck for this part");
            }
            series.CalibrateMap(b,custom,false);series.CalibrateMap(a,shared,true);
            check(series.CropFor(a)==shared&&series.CropFor(b)==custom&&series.CropFor(c)==shared&&!series.ShouldDetect(c),$"game {game} per-part wins");
            series.CalibrateMap(b,shared,true);
            check(!b.HasPartCrop&&series.CropFor(b)==shared,$"game {game} replace own override");
            series.CalibrateMap(b,custom,false);
        }
        var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
        saved.Upgrade();
        check(saved.Library.Count==8&&saved.Guides.All(g=>saved.SeriesFor(g).CropFor(g)[0]==(g.Part==2?.1:.04)),"all scopes survive reload");
        var different=Part(0,1);different.Id="BV1111111111?p=1";
        check(saved.SeriesFor(different).ShouldDetect(different),"new BV starts fresh");
        static double[]? Probe(Mat frame,int game){
            using var small=new Mat();
            Cv2.Resize(frame,small,new OpenCvSharp.Size(800,(int)Math.Round(800d*frame.Height/frame.Width)));
            using var top=new Mat(small,new OpenCvSharp.Rect(0,0,800,(int)Math.Ceiling(small.Height*.68)));
            return VideoMapDetector.Detect(top.ToBytes(".jpg",[1,90]),small.Height,game);
        }
        static bool Fits(double[]? crop,int x,int y,int radius,int w,int h)=>crop!=null&&
            Math.Abs((crop[0]+crop[2]/2)*w-x)<radius*.09&&Math.Abs((crop[1]+crop[3]/2)*h-y)<radius*.09&&
            crop[2]*w>=radius*1.98&&crop[2]*w<radius*2.35&&Math.Abs(crop[2]*w-crop[3]*h)<2;
        for(int game=0;game<=Profile.PlayerOnly;game++){
            int x=game==Profile.Zen?652:122,y=96,r=67;
            using var frame=new Mat(450,800,MatType.CV_8UC3,new Scalar(64,46,52));
            Cv2.Circle(frame,x,y,r,new Scalar(205,191,179),3,LineTypes.AntiAlias);
            check(Probe(frame,game)==null,$"game {game} ignore circle without player");
            var marker=game==0?new Scalar(255,209,0):game==Profile.Zen?new Scalar(0,210,240):Scalar.White;
            Cv2.FillConvexPoly(frame,[new(x,y-7),new(x-6,y+5),new(x+6,y+5)],marker);
            var result=Probe(frame,game);
            check(game==Profile.PlayerOnly?result==null:Fits(result,x,y,r,800,450),$"game {game} shifted map");
        }
        foreach(var (name,game,x,y,r) in new[]{
            ("endfieldInset",Profile.Endfield,87,83,82),("reward",Profile.Endfield,87,83,82),
            ("zenInset",2,508,87,89),("railInset",1,82,80,82),("city",2,1640,288,102),("outdoor",2,1640,306,102),("silver",3,190,142,92),
            ("silverInset",3,62,62,58),("menu",2,0,0,0),("fight",2,0,0,0),("pair",0,80,76,77)
        }){
            string file="fixture/"+(name=="silverInset"?"silver":name)+".png";
            if(!File.Exists(file))continue;
            using var input=Cv2.ImRead(file);
            using var frame=new Mat(input,name switch{
                "endfieldInset" or "reward"=>new OpenCvSharp.Rect(3,608,588,331),
                "zenInset"=>new OpenCvSharp.Rect(3,616,599,338),
                "railInset"=>new OpenCvSharp.Rect(5,630,561,317),
                "pair"=>new OpenCvSharp.Rect(4,318,542,305),
                "silverInset"=>new OpenCvSharp.Rect(19,698,509,286),
                _=>new OpenCvSharp.Rect(0,0,input.Width,input.Height)
            });
            var result=Probe(frame,game);
            string debug=result==null?"none":string.Join(",",result.Select(d=>d.ToString("F3")));
            check(r==0?result==null:Fits(result,x,y,r,frame.Width,frame.Height),$"recorded {name} {debug}");
        }
    }
}
#endif
