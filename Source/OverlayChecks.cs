#if DEBUG
using System.Windows.Media.Imaging;
namespace GuideRunner;

partial class Main {
    public async Task CheckPreview(){
        ShowPage(0);UpdateLayout();
        IEnumerable<Button> Buttons(DependencyObject parent){
            if(parent is Button button)yield return button;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
                foreach(var child in Buttons(VisualTreeHelper.GetChild(parent,i)))yield return child;
        }
        var button=Buttons(page).Single(b=>Equals(b.Content,"预览方向"));
        void Click()=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool Showing(string name)=>preview?.IsVisible==true&&preview.Panel.Children.OfType<CompassBadge>()
            .Any(b=>b.IsVisible&&b.ActualWidth>6&&b.Child is TextBlock t&&t.Text==name&&t.FontSize>30);
        Click();await Task.Delay(250);
        if(!Showing("西南"))throw new Exception("Missing first preview");
        Click();await Task.Delay(2600);
        if(!Showing("东"))throw new Exception("Missing second preview");
        await Task.Delay(2000);
        if(preview!=null||!IsVisible)throw new Exception("Preview did not close cleanly");
        MapRing.CheckEditor();
        MapPlacement.CheckEditor();
        File.WriteAllText("preview.log","PASS preview click, repeat, change direction, close preview only, ring editor");
        Close();
    }
}
internal sealed partial class MapRing {
    internal static void CheckEditor(){
        void Require(bool pass,string what){if(!pass)throw new Exception("Calibration "+what);}
        foreach(double scale in new[]{.667,1,1.25,1.5,2}){
            var size=new Size(1920/scale,1080/scale);
            var ring=MapCircle.FromRegion(Profile.DefaultMap(0),size);
            var fit=MapCircle.Fit(new(167/scale,18/scale),new(274/scale,125/scale),new(167/scale,232/scale),size);
            Require(fit.HasValue&&(fit.Value.Center-ring.Center).Length<.001&&Math.Abs(fit.Value.Radius-ring.Radius)<.001,"3 points");
            Require(ring.Region(size).Zip(Profile.DefaultMap(0)).All(p=>Math.Abs(p.First-p.Second)<.00001),"normalized roundtrip");
            Require(ring.Move(new(-1,4000),size).Center.X==ring.Radius&&ring.Resize(9999,size).Radius==ring.Center.Y,"limits");
            var panel=new Size(480,131);
            foreach(var position in new[]{new Point(0,0),new Point(size.Width,0),new Point(size.Width,size.Height),new Point(0,size.Height),new Point(size.Width/2,size.Height/2)}){
                var moved=ring.Move(position,size);
                Rect bounds=Rect.Transform(new Rect(panel),BarPlacement(moved,size,panel));
                Require(new Rect(size).Contains(bounds),"bar stays on screen");
                double x=Math.Clamp(moved.Center.X,bounds.Left,bounds.Right);
                double y=Math.Clamp(moved.Center.Y,bounds.Top,bounds.Bottom);
                Require(Math.Abs((moved.Center-new Point(x,y)).Length-moved.Radius-40)<.01,"bar follows circle with clearance");
            }
            Require(MapCircle.Fit(new(20,20),new(30,25),new(40,30),size)==null,"collinear");
        }
        var square=new MapRing(Profile.DefaultMap(Profile.PlayerOnly),Rect.Empty,Profile.PlayerOnly,true){Topmost=false,ShowActivated=false,Left=-5000,Top=-5000};
        square.ContentRendered+=(_,_)=>{
            Require(square.fit.Visibility==Visibility.Collapsed&&square.Distance(new Vector(-70,65))==70,"square edge");
            square.Set(new MapCircle(new Point(180,240),80));
            square.Commit();
        };
        Require(square.ShowDialog()==true&&MapCircle.FromRegion(square.Selection!,square.screen).Radius==80,"square save");
        MapRing Make()=>new(Profile.DefaultMap(0),Rect.Empty){Topmost=false,ShowActivated=false,Left=-5000,Top=-5000};
        var editor=Make();
        editor.ContentRendered+=(_,_)=>{
            var size=editor.screen;
            Require(editor.bar.ActualWidth>250&&editor.bar.ActualWidth<size.Width,"controls fit");
            var bmp=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
            bmp.Render((Visual)editor.Content);
            Rect BarBounds()=>editor.bar.TransformToAncestor((Visual)editor.Content).TransformBounds(new Rect(editor.bar.RenderSize));
            var bounds=BarBounds();
            var ring=editor.surface.Circle;
            Require(Math.Abs(bounds.Top-ring.Center.Y-ring.Radius-40)<1,"bar under initial ring");
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bmp,new Int32Rect(0,0,(int)Math.Ceiling(bounds.Right+12),(int)Math.Ceiling(bounds.Bottom+12)))));
            using(var output=File.Create("ring.png"))png.Save(output);
            editor.Set(ring.Move(new Point(size.Width-10,size.Height-10),size));editor.UpdateLayout();
            Require(BarBounds().Bottom<=editor.surface.Circle.Center.Y-ring.Radius-39,"bar flips above near bottom");
            editor.Mode(true);
            editor.Begin(new(190,35));editor.Begin(new(290,135));editor.Begin(new(190,235));
            Require(!editor.three&&editor.surface.Circle==new MapCircle(new(190,135),100),"fit editor");
            editor.UpdateLayout();
            Require(Math.Abs(BarBounds().Top-275)<1,"bar follows three-point fit");
            editor.Resize(1);editor.UpdateLayout();
            Require(Math.Abs(BarBounds().Top-275-editor.pixel)<.01,"bar follows radius adjustment");
            Require(Math.Abs(editor.surface.Circle.Radius-100-editor.pixel)<.001,"one pixel");
            editor.Commit();
        };
        Require(editor.ShowDialog()==true&&Math.Abs(editor.Selection![0]*editor.Width-190)<.001,"save");
        var silver=new MapRing(Profile.DefaultMap(Profile.Silver),new Rect(0,0,1280,720),Profile.Silver){
            Topmost=false,ShowActivated=false,Left=-5000,Top=-5000
        };
        silver.ContentRendered+=(_,_)=>{
            Require(Math.Abs(silver.surface.Circle.Radius/silver.pixel-92*2d/3)<.01,"silver scaled preset");
            silver.Commit();
        };
        Require(silver.ShowDialog()==true&&silver.Selection!.SequenceEqual(Profile.DefaultMap(Profile.Silver)),"silver save preset");
        var rail=new MapRing(Profile.DefaultMap(Profile.Rail),new Rect(30,40,1280,720),Profile.Rail){
            Topmost=false,ShowActivated=false,Left=-5000,Top=-5000
        };
        rail.ContentRendered+=(_,_)=>{
            var c=rail.surface.Circle;
            Require(Math.Abs(c.Radius/rail.pixel-62)<.01&&Math.Abs(c.Center.X/rail.pixel-124)<.01,"rail offset scaled circle");
            rail.Commit();
        };
        Require(rail.ShowDialog()==true&&rail.Selection!.SequenceEqual(Profile.DefaultMap(Profile.Rail)),"rail save preset");
        var canceled=Make();
        canceled.ContentRendered+=(_,_)=>{canceled.Resize(-1);canceled.Close();};
        Require(canceled.ShowDialog()!=true&&canceled.Selection==null,"cancel");
    }
}
internal sealed partial class MapPlacement {
    internal static void CheckEditor(){
        var settings=new Settings();
        foreach(int game in new[]{0,Profile.Rail,Profile.Silver,Profile.Zen,Profile.PlayerOnly}){
            settings.Profiles[game].RoundInset=game==Profile.PlayerOnly;
            var editor=new MapPlacement(settings,game,Rect.Empty,null){Topmost=false,ShowActivated=false,Left=-5000,Top=-5000};
            editor.ContentRendered+=(_,_)=>{
                var start=editor.bounds;
                if((editor.frame.Clip is EllipseGeometry)!=(game==Profile.PlayerOnly))throw new Exception("Map preview shape");
                if((game==Profile.Zen?start.Right>editor.circle.Center.X-editor.circle.Radius:start.Left<editor.circle.Center.X+editor.circle.Radius)||editor.bar.ActualHeight<40)
                    throw new Exception("Initial placement or toolbar");
                editor.MoveTo(new Point(-20,4000));editor.ResizeBy(400);
                editor.MoveTo(new Point(4000,-5));
                if(editor.bounds.Right!=editor.screen.Width||editor.bounds.Top!=0||editor.bounds.Width!=340)
                    throw new Exception("Map clamping");
                editor.Reset();
                if(editor.bounds!=start||editor.customSize!=null||editor.position!=null)throw new Exception("Map reset");
                editor.MoveTo(new Point(140,250));editor.ResizeBy(8);
                var p=settings.Profiles[game];
                if(p.MapPosition!=null||p.MapSize!=null)throw new Exception("Unsaved placement leaked");
                editor.DialogResult=true;
            };
            if(editor.ShowDialog()!=true||editor.customSize!=180)throw new Exception("Map size");
            var restored=MapLayout.Bounds(game,editor.circle,editor.screen,editor.position,180);
            if(Math.Abs(restored.X-136)>.01||Math.Abs(restored.Y-246)>.01)throw new Exception("Map restore");
        }
    }
}
static class OverlayChecks {
    internal static void Run(){
        File.WriteAllText("hud.log","");
        void Check(bool ok,string name){
            if(!ok)throw new Exception("FAIL "+name);
            File.AppendAllText("hud.log","PASS "+name+Environment.NewLine);
        }
        VideoMapChecks.Run(Check);
        bool MouseDefaults(Settings value)=>value.Profiles.Select((p,i)=>p.Through==(i==Profile.Silver)&&!p.ForegroundOnly).All(x=>x);
        Check(MouseDefaults(new Settings()),"only Silver starts with passthrough");
        var bindings=new Settings{UpdatedMaps31=true,ZenDefaultsApplied=true,RailDefaultsApplied=true,SilverDefaultsApplied=true};
        foreach(var item in bindings.Profiles)item.Process="";
        bindings.Upgrade();
        Check(bindings.Profiles.Select(p=>p.Process).SequenceEqual(new[]{
            "YuanShen|GenshinImpact","StarRail","ZenlessZoneZero","SilverPalaceClient-Win64-Shipping|SilverPalaceClient",
            "AzurPromilia","Endfield","Lumin",""}),"legacy game bindings filled, generic unrestricted");
        Check(!Profile.Supported(Profile.Lumin)&&!bindings.Profiles[Profile.Lumin].Combat&&
            !bindings.Profiles[Profile.Lumin].Compass&&!bindings.Profiles[Profile.Lumin].Map,"Lumin binding without smart detection");
        bindings.Profiles[Profile.Lumin].Process="";
        bindings=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(bindings))!;
        bindings.Upgrade();
        Check(bindings.Profiles[Profile.Lumin].Process=="","explicit Lumin unbind persists");
        foreach(bool globalThrough in new[]{false,true}){
            var json=JsonSerializer.Serialize(new{Through=globalThrough,GuardGameMouse=globalThrough,Profiles=Settings.Games.Select(_=>new {Process="fixture"})});
            var upgraded=JsonSerializer.Deserialize<Settings>(json)!;
            upgraded.Upgrade();
            Check(MouseDefaults(upgraded)&&upgraded.Profiles.All(p=>p.Process=="fixture"),"legacy global ignored "+globalThrough);
            upgraded.Profiles[Profile.Silver].Through=false;
            upgraded.Profiles[Profile.PlayerOnly].Through=true;
            upgraded=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(upgraded))!;
            upgraded.Upgrade();
            Check(upgraded.Profiles.Select((p,i)=>p.Through==(i==Profile.PlayerOnly)).All(x=>x),"preserve Silver opt-out and player-only opt-in "+globalThrough);
        }
        var route=new RouteReminders();
        string Hear(string text,double now=1,bool end=true){
            route.Accept(text,end,now,4);
            return route.Visible(now);
        }
        Check(Hear("先往左走",1,false)==""&&Hear("先往左走再往右",1.2,false)==""&&
            Hear("先往左走再往右上角",1.3,false)=="往左走  →  右上"&&
            Hear("先往左走再往右上角",1.8)=="往左走  →  右上","stream revisions and diagonal merge");
        Check(Hear("然后坐电梯",2.6)=="往左走  →  右上  →  坐电梯","chain across sentences");
        Check(Hear("开门再对话",3)=="右上  →  坐电梯  →  开门  →  对话","last four steps");
        Check(route.Visible(7.1)==""&&Hear("接取任务",8)==""&&Hear("然后调查线索",9)=="接取任务  →  调查线索","expire and chain tasks");
        Check(Hear("说错了先去传送然后拿宝箱",10)=="传送  →  拿宝箱","discard corrected steps");
        route.Reset();
        Check(Hear("不要往左走，先往右走")==""&&Hear("不对不要进门也不要对话",2)=="","negation");
        route.Reset();
        Check(Hear("小地图上有一个东西，左边有宝箱，右边有一个人")==""&&Hear("这个是连续任务",2)=="连续任务","ignore scenery and keep explicit quest cue");
        route.Reset();
        Check(Hear("往左转再左转")=="左转  →  左转","preserve repeated instructions");
        route.Reset();
        Check(Hear("左、右、上")=="左  →  右  →  上","listed directions");
        var tiny=new CompassBadge();
        foreach(int n in new[]{0,1,2,4,6,32,0}){
            tiny.Measure(new Size(n,n));tiny.Arrange(new Rect(0,0,n,n));
        }
        Check(true,"badge tolerates zero and tiny layouts");
        var settings=new Settings();
        var oldCrop=new Guide{Game=0,Id="BV1Ah41117hc?p=21"};
        var calibrated=new Guide{Game=0,Id="BV1Ah41117hc?p=22",Crop=[.05,.2,.15,.2]};
        var ordinary=new Guide{Game=0,Id="BV1234567890?p=1"};
        var migration=new Settings{Guides=[oldCrop,calibrated,ordinary]};
        migration.Upgrade();migration.Upgrade();
        Check(oldCrop.AutoMap&&oldCrop.Crop[0]==0&&oldCrop.Crop[2]==.30&&oldCrop.Crop[3]>.53&&
            Guide.DefaultCrop(0,"BV1Ah41117hc?p=1").SequenceEqual(oldCrop.Crop),"full Genshin series inset and existing P21");
        Check(!calibrated.AutoMap&&calibrated.Crop[0]==.05&&ordinary.AutoMap&&ordinary.Crop[1]==18d/1080,
            "custom video crop kept, native map includes north rim");
        var zzz=new Settings();
        zzz.Profiles[Profile.Zen]=new Profile();
        zzz.Guides=[new Guide{Game=Profile.Zen},new Guide{Game=Profile.Zen,Crop=[.4,.2,.1,.1]}];
        zzz.Upgrade();
        var z=zzz.Profiles[Profile.Zen];
        var screenZen=new Size(2560,1080);
        var city=MapLayout.Circle(Profile.Zen,z,screenZen,new Rect(0,0,1920,1080),1);
        var wild=MapLayout.Circle(Profile.Zen,z,screenZen,new Rect(10,20,2480,1080),1,true);
        Check(city.Center==new Point(1640,288)&&city.Radius==104&&wild.Center==new Point(2210,326),"zen right anchor and outdoor shift");
        Check(z.Process=="ZenlessZoneZero"&&z.Map&&z.Compass&&!z.Combat&&zzz.Guides[0].Crop[0]>.75&&zzz.Guides[1].Crop[0]==.4,"zen migration and custom crop");
        z.Map=false;z.Region=[.8,.25,.1];zzz.Upgrade();
        Check(!z.Map&&MapLayout.Circle(Profile.Zen,z,screenZen,Rect.Empty,1,true).Center.Y==270,"zen manual calibration wins");
        var hsr=new Settings();
        hsr.Profiles[Profile.Rail]=new Profile();
        hsr.Guides=[new Guide{Game=Profile.Rail},new Guide{Game=Profile.Rail,Crop=[.2,.1,.3,.4]}];
        hsr.Upgrade();
        var rail=hsr.Profiles[Profile.Rail];
        var preset=MapCircle.Stock(rail.Region,new Rect(0,0,1920,1080),1);
        Check(rail.Process=="StarRail"&&rail.Map&&rail.Compass&&!rail.Fixed&&!rail.Combat&&preset.Center==new Point(141,152)&&
            preset.Radius==93&&hsr.Guides[0].Crop[2]*1920==198&&hsr.Guides[1].Crop[0]==.2,"rail upgrade, compass and inset");
        rail.Map=false;rail.Compass=false;hsr.Upgrade();
        Check(!rail.Map&&!rail.Compass,"rail opt out persists");
        foreach(int id in new[]{Profile.Promilia,Profile.Endfield}){
            var upgrade=new Settings();
            var field=upgrade.Profiles[id]=new Profile();
            var part=new Guide{Game=id,Id="BV1234567890?p=1"};
            upgrade.Guides.Add(part);
            var album=upgrade.SeriesFor(part);
            album.DetectedCrop=[0,0,.1,.18];album.MapCrop=[0,0,.25,.44];
            upgrade.Upgrade();
            Check(field.Process==Profile.GameProcesses(id)&&field.Map&&field.Compass&&!field.Combat&&
                field.Region.SequenceEqual(Profile.DefaultMap(id))&&part.AutoMap&&album.DetectedCrop==null&&
                album.CropFor(part)[2]==.25,"new field defaults, preserve manual override "+id);
            field.Map=false;field.Process="custom";field.Region=[.1,.12,.15];
            upgrade.Upgrade();
            Check(!field.Map&&field.Process=="custom"&&field.Region[0]==.1,"preserve field changes "+id);
        }
        var alignment=new Settings();
        var az=alignment.Profiles[Profile.Promilia];
        az.Region=[146d/1920,151.5/1080,280d/1920];alignment.Upgrade();
        var aligned=MapLayout.Circle(Profile.Promilia,az,new Size(1920,1080),new Rect(0,0,1920,1080),1);
        Check((aligned.Center-new Point(145,123)).Length<.01&&aligned.Radius==90,"Promilia compass centered on game minimap");
        az.Region=[146d/1920,151.5/1080,280d/1920];alignment.Upgrade();
        Check(az.Region[2]==280d/1920,"Promilia subsequent manual calibration retained");
        var azFight=new Fight();
        int SampleAz(GameView v,double t,bool hit=false)=>azFight.PromiliaSample(v,t,1,hit,false);
        SampleAz(GameView.Exploration,0,true);SampleAz(GameView.Combat,1);SampleAz(GameView.Combat,1.07);
        Check(!azFight.Active,"Promilia stale input cannot pause");
        SampleAz(GameView.Exploration,2,true);azFight.LoseFocus();SampleAz(GameView.Combat,2.1);SampleAz(GameView.Combat,2.2);
        Check(!azFight.Active,"Promilia focus change clears attack");
        SampleAz(GameView.Exploration,3,true);SampleAz(GameView.Combat,3.3);
        Check(!azFight.Active&&SampleAz(GameView.Combat,3.365)==1,"Promilia early hit and confirmed combo");
        SampleAz(GameView.Exploration,4);SampleAz(GameView.Combat,4.5);SampleAz(GameView.Exploration,4.6);
        SampleAz(GameView.Unknown,4.85);SampleAz(GameView.Exploration,4.95);
        Check(SampleAz(GameView.Exploration,5.05)==0&&SampleAz(GameView.Exploration,5.25)==-1,
            "Promilia flicker excludes gaps without restarting exit delay");
        azFight.BeginPreview(6);
        SampleAz(GameView.Exploration,6);SampleAz(GameView.Combat,6.7);SampleAz(GameView.Combat,6.8);
        Check(SampleAz(GameView.Exploration,7.3)==0&&azFight.Active,"Promilia sustained combat interrupts exit");
        SampleAz(GameView.Unknown,7.9);SampleAz(GameView.Unknown,8);
        Check(SampleAz(GameView.Exploration,10)==0&&azFight.Active,"Promilia loading cannot finish exit");
        SampleAz(GameView.Combat,10.9,true);
        Check(SampleAz(GameView.Exploration,11.1)==0&&azFight.Active,"Promilia new attack cancels exit");
        SampleAz(GameView.SystemPage,11.9);
        Check(SampleAz(GameView.Exploration,12.2)==0&&SampleAz(GameView.Exploration,13.3)==-1,
            "Promilia stable field required after menu");
        var previous=new Settings{SilverDefaultsApplied=true};
        previous.Profiles[Profile.Silver].Region=[139d/1920,149d/1080,200d/1920];
        var old=new Guide{Game=Profile.Silver,Id="BV1pTCQzrEb8?p=26",Time=17,Crop=[.015,.036,.115,.20444]};
        var hand=new Guide{Game=Profile.Silver,Id="BV1pTCQzrEb8?p=27",Crop=[.01,.02,.3,.5]};
        previous.Guides=[old,hand];previous.Upgrade();
        Check(previous.Profiles[Profile.Silver].Region.SequenceEqual(Profile.DefaultMap(Profile.Silver))&&
            old.Crop.SequenceEqual(Guide.SilverCrop(true))&&old.Time==17&&hand.Crop[2]==.3,"fix 0.7.12 preset only");
        Check(Math.Abs(old.Crop[2]*440-110)<.01&&Math.Abs(old.Crop[3]*248-110)<1,"P26 includes entire enlarged compass");
        var legacy=new Settings();
        legacy.Profiles[Profile.Silver]=new Profile();
        legacy.Upgrade();
        var sp=legacy.Profiles[Profile.Silver];
        Check(sp.Compass&&sp.Map&&!sp.Fixed&&!sp.Combat&&sp.Process.Contains("SilverPalaceClient-Win64-Shipping")&&
            sp.Region.SequenceEqual(Profile.DefaultMap(Profile.Silver)),"silver upgrades old stock defaults");
        sp.Process="";sp.Compass=false;sp.Map=false;sp.Region=[.081,.139,.119];
        legacy.Upgrade();
        Check(sp.Process==""&&!sp.Compass&&!sp.Map,"silver explicit opt-out survives reload");
        var custom=new Settings();
        custom.Profiles[Profile.Silver]=new Profile{Region=[.09,.15,.1],Process="Custom"};
        custom.Upgrade();
        Check(custom.Profiles[Profile.Silver].Region[0]==.09&&custom.Profiles[Profile.Silver].Process=="Custom","silver preserves custom settings");
        var p=settings.Profiles[0];
        p.Region=[.081,.139,.119];settings.Upgrade();
        Check(p.Region.SequenceEqual(Profile.DefaultMap(0)),"v0.3 migration");
        p.Region=[.088,.112,.120];settings.Upgrade();
        Check(p.Region[0]==.088,"keep user calibration");
        p.Region=Profile.DefaultMap(0);
        var overlay=new Overlay{Width=1920,Height=1080};
        var panel=overlay.Panel;
        panel.Background=UI.Br("#5185A5");
        var size=new Size(1920,1080);
        void Paint(string words){
            overlay.Draw(settings,Directions.Parse(words),words,true,false);
            panel.Measure(size);panel.Arrange(new Rect(size));panel.UpdateLayout();
        }
        Paint("看小地图左下角");
        var bmp=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
        bmp.Render(panel);
        void Save(string name,Int32Rect bounds){
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bmp,bounds)));
            using var stream=File.Create(name+".png");png.Save(stream);
        }
        Save("compass",new(0,0,340,270));
        Save("hint",new(700,720,520,180));
        overlay.Draw(settings,Directions.Parse("往右转"),"先往左走，再往右转，进门对话",true,false,steps:"往左走  →  右转  →  进门  →  对话");
        panel.Measure(size);panel.Arrange(new Rect(size));panel.UpdateLayout();bmp.Render(panel);
        Save("route",new(540,620,840,280));
        Paint("小地图右边");bmp.Render(panel);Save("compass-east",new(0,0,340,270));
        var badges=panel.Children.OfType<CompassBadge>().ToArray();
        foreach(int i in Enumerable.Range(0,8)){
            Paint("小地图"+Directions.Names[i]);
            var b=badges[i];
            double cx=Canvas.GetLeft(b)+b.ActualWidth/2,cy=Canvas.GetTop(b)+b.ActualHeight/2;
            Check(b.Visibility==Visibility.Visible&&((TextBlock)b.Child).FontSize>32&&
                Math.Abs(cx-167-(i%2==0?89.88:101.65)*Math.Sin(i*Math.PI/4))<=1&&Math.Abs(cy-125+(i%2==0?89.88:101.65)*Math.Cos(i*Math.PI/4))<=1,"highlight "+Directions.Names[i]);
        }
        foreach(int game in Enumerable.Range(0,Profile.PlayerOnly)){
            settings.Active=game;
            var profile=settings.Profiles[game];
            profile.Compass=profile.Map=true;
            var ring=MapLayout.Circle(game,profile,size,Rect.Empty,1);
            overlay.Draw(settings,null,"",true,false);
            Check(badges.Count(b=>b.Visibility==Visibility.Visible)==4&&
                ((TextBlock)badges[0].Child).Text==(profile.Fixed?"北":"上")&&
                Math.Abs(Canvas.GetLeft(badges[0])+badges[0].DesiredSize.Width/2-ring.Center.X)<2&&
                overlay.Map.Visibility==Visibility.Visible,"four directions and guide inset "+game);
            overlay.Draw(settings,Directions.Parse("往小地图右上角",profile.Fixed),"",true,false);
            Check(badges[1].Visibility==Visibility.Visible&&badges[1].Highlight,"diagonal direction "+game);
        }
        settings.Active=Profile.PlayerOnly;
        var generic=settings.Profiles[Profile.PlayerOnly];
        generic.Compass=generic.Map=generic.RoundInset=generic.SquareCompass=true;
        generic.Region=[.5,.5,.125];generic.MapSize=200;
        overlay.Draw(settings,Directions.Parse("小地图右上方",false),"",true,false);
        var topBadge=badges[0];var diagonalBadge=badges[1];
        Check(overlay.Map.Clip is EllipseGeometry {RadiusX:100}&&overlay.Map.Visibility==Visibility.Visible&&
            ((TextBlock)topBadge.Child).Text=="上"&&diagonalBadge.Visibility==Visibility.Visible&&
            Canvas.GetLeft(diagonalBadge)+diagonalBadge.DesiredSize.Width/2>1058,"generic round inset, square directions");
        generic.RoundInset=false;generic.Fixed=true;
        overlay.Draw(settings,null,"",true,false);
        Check(overlay.Map.Clip==null&&((TextBlock)topBadge.Child).Text=="北","generic square inset, north");
        overlay.Draw(settings,null,"",false,false);
        Check(overlay.Map.Visibility==Visibility.Hidden&&topBadge.Visibility==Visibility.Collapsed,"generic foreground binding");
        settings.Active=Profile.Silver;
        var silver=settings.Profiles[Profile.Silver];
        silver.MapPosition=[1,.5];silver.MapSize=220;
        overlay.Draw(settings,null,"",true,false);
        Check(Canvas.GetLeft(overlay.Map)==1700&&Canvas.GetTop(overlay.Map)==430&&overlay.Map.Width==220,"saved silver inset");
        settings.Active=0;overlay.Draw(settings,null,"",true,false);
        Check(overlay.Map.Width==172&&Canvas.GetLeft(overlay.Map)==322,"Genshin inset independent");
        settings.Active=Profile.Silver;
        silver.MapPosition=null;silver.MapSize=null;
        overlay.Draw(settings,null,"",true,false);
        Check(Canvas.GetLeft(overlay.Map)==382&&Canvas.GetTop(overlay.Map)==56,"Silver inset clears shortcuts");
        foreach(bool north in new[]{false,true}){
            silver.Fixed=north;
            for(int i=0;i<8;i++){
                var hint=Directions.Parse("小地图"+Directions.Relative[i]+"方",north);
                overlay.Draw(settings,hint,"",true,false);
                panel.Measure(size);panel.Arrange(new Rect(size));panel.UpdateLayout();
                var badge=badges[i];
                var label=(TextBlock)badge.Child;
                double distance=92*(i%2==0?.84:.95);
                Check(hint?.Index==i&&badge.Visibility==Visibility.Visible&&label.Text==(north?Directions.Names[i]:Directions.Relative[i])&&
                    label.FontSize>=29&&Math.Abs(Canvas.GetLeft(badge)+badge.ActualWidth/2-190-distance*Math.Sin(i*Math.PI/4))<1&&
                    Math.Abs(Canvas.GetTop(badge)+badge.ActualHeight/2-142+distance*Math.Cos(i*Math.PI/4))<1,"silver highlight "+label.Text);
                if(i==5){bmp.Render(panel);Save(north?"silver-north":"silver-relative",new(0,0,320,280));}
            }
        }
        overlay.Draw(settings,null,"",false,false);
        Check(panel.Children.OfType<CompassBadge>().All(b=>b.Visibility!=Visibility.Visible),"silver inactive");
        overlay.Draw(settings,null,"测试",true,true);
        Check(panel.Children.Cast<UIElement>().All(el=>el.Visibility!=Visibility.Visible),"hide HUD while faded");
        overlay.Close();
        var f=new Fight();
        for(int i=0;i<3;i++)f.Tick(i*.2,true,true,false,3,exploring:false);
        Check(f.Active&&f.Tick(10,false,false,true,3,exploring:false)==0&&f.Active,"silver no resume from movement or missing bar");
        Check(f.Tick(11,false,true,false,3,exploring:true)==-1&&!f.Active,"silver stable world can resume even with enemy in sight");
        Check(f.Tick(0,false,true,true,3)==0&&f.Tick(1,true,true,true,3)==0&&f.Tick(1.5,false,true,true,3)==0,"walk past enemy and single skill");
        f.Clear();
        Check(f.Tick(2,true,true,false,3,true)==0&&f.Tick(3,false,true,false,3,true)==1&&f.Tick(6,false,true,false,3,true)==0&&f.Tick(9.1,false,false,false,3)==-1,"held left button and release");
        f.Clear();
        Check(Enumerable.Range(0,6).All(n=>f.Tick(n*.1,true,false,false,3)==0),"no bar no pause");
        f.LoseFocus();
        Check(f.Tick(.9,true,true,false,3)==0,"no stale input after focus change");
        byte[] frame=new byte[480*232*4];
        var input=Environment.GetCommandLineArgs().Skip(2).FirstOrDefault();
        if(input!=null){
            var image=new BitmapImage(new Uri(input));
            var pixels=new byte[image.PixelWidth*image.PixelHeight*4];
            new FormatConvertedBitmap(image,PixelFormats.Bgr32,null,0).CopyPixels(pixels,image.PixelWidth*4,0);
            for(int j=0;j<232;j++)for(int i=0;i<480;i++){
                int x=(int)(image.PixelWidth*(.16+.68*i/480)),y=(int)(image.PixelHeight*(.075+.645*j/232));
                Array.Copy(pixels,4*(y*image.PixelWidth+x),frame,4*(480*j+i),4);
            }
            Check(!Desktop.HasBar(frame,new Rect(0,132,78,100)),"no bar on end-of-challenge image");
            Array.Clear(frame);
        }
        for(int x=125;x<166;x++)for(int c=0;c<3;c++)frame[(480*40+x)*4+c]=220;
        Check(Desktop.HasSilverBar(frame,Rect.Empty)&&!Desktop.HasBar(frame,Rect.Empty)&&
            !Desktop.HasSilverBar(frame,new Rect(120,20,90,70)),"silver pale bar independent of red detector, PiP masked");
        Array.Clear(frame);
        for(int x=125;x<149;x++)frame[(480*40+x)*4+2]=245;
        Check(Desktop.HasBar(frame,Rect.Empty)&&!Desktop.HasBar(frame,new Rect(120,20,90,70)),"thin bar, exclude PiP");
    }
}
#endif
