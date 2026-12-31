#if DEBUG
using System.Windows.Media.Imaging;
namespace GuideRunner;

static class PageChecks {
    public static void Run(string[] samples){
        using var report=new StreamWriter("pages.log"){AutoFlush=true};
        var probe=new SystemPages();
        int failures=0;
        void CheckSilver(BitmapSource image,GameView expected,string name){
            foreach(int height in new[]{720,900,1080,1440,2160}){
                var actual=probe.FromImage(image,height/1080d,silver:true);
                bool pass=actual==expected;
                if(!pass)failures++;
                report.WriteLine($"{(pass?"PASS":"FAIL")} silver {name} {height} {actual}");
            }
        }
        // A bright gauge or zoom slider against a dark transition cannot resume playback.
        var slider=new DrawingVisual();
        using(var dc=slider.RenderOpen())dc.DrawRectangle(Brushes.White,null,new Rect(730,964,200,8));
        var blank=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
        blank.Render(slider);
        CheckSilver(blank,GameView.Unknown,"slider-only");
        foreach(string sample in samples){
            if(Directory.Exists(sample)){
                // A continuous Genshin map visit, sampled at 8 Hz from the field
                // through panning, teleport selection and changing regions.
                var mapGuard=new MapTransition();
                var state=new PageTracker();
                int frameIndex=0,mapFrames=0;
                foreach(string path in Directory.EnumerateFiles(sample,"g????.png").Where(f=>Regex.IsMatch(Path.GetFileName(f),@"^g\d{4}\.png$")).Order()){
                    var raw=probe.FromImage(new BitmapImage(new Uri(path)));
                    if(raw==GameView.WorldMap)mapFrames++;
                    var view=mapGuard.Filter(raw,frameIndex++/8d);
                    state.Update(view);
                    bool pass=!state.Hidden&&!state.Pending&&view!=GameView.Combat;
                    if(!pass)failures++;
                    report.WriteLine($"{(pass?"PASS":"FAIL")} pan {frameIndex} {raw} {view}");
                }
                if(frameIndex>0&&mapFrames==0)throw new Exception("Map replay never detected a map");
                foreach(string prefix in new[]{"az","ef","zip"}){
                    int id=prefix=="az"?Profile.Promilia:Profile.Endfield;
                    foreach(string path in Directory.EnumerateFiles(sample,prefix+"???.jpg").Where(f=>Regex.IsMatch(Path.GetFileName(f),@"^\w{2,3}\d{3}\.jpg$")).Order()){
                        var image=new BitmapImage(new Uri(path));
                        var view=probe.FromImage(image,profile:id);
                        if(prefix=="zip"){
                            bool pass=view is GameView.Exploration or GameView.Unknown;
                            if(!pass)failures++;
                            report.WriteLine($"{(pass?"PASS":"FAIL")} zipline {Path.GetFileName(path)} {view}");
                            continue;
                        }
                        using var source=OpenCvSharp.Cv2.ImRead(path);
                        using var small=source.Resize(new OpenCvSharp.Size(800,450));
                        using var top=new OpenCvSharp.Mat(small,new OpenCvSharp.Rect(0,0,800,306));
                        var crop=VideoMapDetector.Detect(top.ToBytes(".jpg",[1,90]),450,id);
                        report.WriteLine($"{Path.GetFileNameWithoutExtension(path)} {view} {(crop==null?"-":string.Join(",",crop.Select(c=>c.ToString("F3"))))}");
                    }
                }
                continue;
            }
            var fields=sample.Split('|');
            var expected=Enum.Parse<GameView>(fields[0]);
            var frame=new BitmapImage(new Uri(fields[1]));
            if(fields.Length==4&&int.TryParse(fields[3],out int game)){
                if(game==Profile.Promilia&&fields[2]=="promiliaWheat"){
                    // Pan the wheat behind the combo area, keeping the field HUD fixed.
                    foreach(var (x,y) in new[]{(192,400),(222,480),(312,500),(312,520)}){
                        var field=new DrawingVisual();
                        using(var dc=field.RenderOpen()){
                            dc.DrawImage(frame,new Rect(0,0,1920,1080));
                            dc.DrawImage(new CroppedBitmap(frame,new Int32Rect(x,y,168,104)),new Rect(420,320,168,104));
                        }
                        var scene=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                        scene.Render(field);
                        foreach(int h in new[]{720,900,1080,1440,2160}){
                            var result=probe.FromImage(scene,h/1080d,profile:game);
                            if(result!=GameView.Exploration)failures++;
                            report.WriteLine($"{(result==GameView.Exploration?"PASS":"FAIL")} wheat {x},{y} {h} {result}");
                        }
                    }
                }
                if(game==Profile.Promilia&&expected==GameView.ChallengeCombat){
                    // Moving PiP can hide one arena anchor. With the hit panel
                    // absent the remaining challenge UI must not pause playback.
                    foreach(var (mask,fill,want) in new[]{
                        (new Rect(0,0,420,270),Brushes.Black,expected),
                        (new Rect(740,0,440,250),Brushes.Black,expected),
                        (new Rect(0,270,320,225),Brushes.Black,expected),
                        (new Rect(360,260,370,200),Brushes.Black,GameView.Exploration),
                        (new Rect(360,260,370,200),Brushes.Gold,GameView.Exploration)}){
                        var visual=new DrawingVisual();
                        using(var dc=visual.RenderOpen()){
                            dc.DrawImage(frame,new Rect(0,0,1920,1080));
                            dc.DrawRectangle(fill,null,mask);
                        }
                        var covered=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                        covered.Render(visual);
                        var result=probe.FromImage(covered,profile:game);
                        if(result!=want)failures++;
                        report.WriteLine($"{(result==want?"PASS":"FAIL")} promilia covered {mask} {result} expected {want}");
                    }
                }
                bool challenge=expected==GameView.Combat&&fields[2]=="dungeon";
                bool defense=expected==GameView.Defense;
                if(game==Profile.Endfield&&(expected==GameView.Dialogue||challenge||defense)){
                    // Cover one HUD area at a time as a user moving PiP would.
                    Rect[] masks=defense?[new(40,260,52,48),new(246,362,40,40),new(96,370,120,24)]
                        :challenge?[new(0,0,500,300),new(1450,760,470,320)]
                        :[new(0,0,500,300),new(1830,0,90,96)];
                    foreach(var mask in masks){
                        var visual=new DrawingVisual();
                        using(var dc=visual.RenderOpen()){
                            dc.DrawImage(frame,new Rect(0,0,1920,1080));
                            dc.DrawRectangle(Brushes.Black,null,mask);
                        }
                        var covered=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                        covered.Render(visual);
                        var view=probe.FromImage(covered,profile:game);
                        // A partial defense prompt must not initiate an automatic pause.
                        bool pass=defense?view is GameView.Unknown or GameView.Exploration:view==expected;
                        if(!pass)failures++;
                        report.WriteLine($"{(pass?"PASS":"FAIL")} {fields[2]} covered {mask.X} {view}");
                    }
                }
                foreach(int h in new[]{720,900,1080,1440,2160}){
                    var actual=probe.FromImage(frame,h/(double)frame.PixelHeight,profile:game);
                    if(actual!=expected)failures++;
                    report.WriteLine($"{(actual==expected?"PASS":"FAIL")} {fields[2]} {h} {actual} expected {expected}");
                }
                continue;
            }
            if(fields.Length==4&&fields[3]=="zen"){
                foreach(int height in new[]{720,900,1080,1440,2160}){
                    var seen=probe.FromImage(frame,height/1080d,profile:Profile.Zen);
                    bool pass=seen==expected&&(expected!=GameView.Combat||probe.ZenEnergyVisible)&&
                        (expected!=GameView.Exploration||probe.ZenOutdoor==(fields[2]=="308adde6"));
                    if(!pass)failures++;
                    report.WriteLine($"{(pass?"PASS":"FAIL")} zen {fields[2]} {height} {seen} expected {expected} energy={probe.ZenEnergyVisible} outdoor={probe.ZenOutdoor}");
                }
                if(expected is GameView.Exploration or GameView.Combat){
                    var maskZen=new DrawingVisual();
                    using(var dc=maskZen.RenderOpen()){
                        dc.DrawImage(frame,new Rect(0,0,1920,1080));
                        dc.DrawRectangle(Brushes.Black,null,expected==GameView.Combat?
                            new Rect(190,148,252,64):new Rect(1200,0,720,490));
                    }
                    var dst=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                    dst.Render(maskZen);
                    bool pass=probe.FromImage(dst,profile:Profile.Zen)==expected&&!probe.ZenEnergyVisible;
                    if(!pass)failures++;
                    report.WriteLine($"{(pass?"PASS":"FAIL")} zen {fields[2]} masked");
                }
                continue;
            }
            if(fields.Length==4&&fields[3]=="rail"){
                foreach(int height in new[]{720,900,1080,1440,2160}){
                    var resultRail=probe.FromImage(frame,height/1080d,profile:Profile.Rail);
                    bool pass=resultRail==expected;
                    if(!pass)failures++;
                    report.WriteLine($"{(pass?"PASS":"FAIL")} rail {fields[2]} {height} {resultRail} expected {expected}");
                }
                if(expected is GameView.Exploration or GameView.Dialogue or GameView.Combat){
                    // Leave only the opposite corner visible, as when a PiP covers controls.
                    foreach(var mask in new[]{new Rect(0,0,500,300),new Rect(1300,0,620,300)}){
                        var visualRail=new DrawingVisual();
                        using(var dc=visualRail.RenderOpen()){
                            dc.DrawImage(frame,new Rect(0,0,1920,1080));
                            dc.DrawRectangle(Brushes.Black,null,mask);
                        }
                        var covered=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                        covered.Render(visualRail);
                        var seen=probe.FromImage(covered,profile:Profile.Rail);
                        bool pass=seen==expected;
                        if(!pass)failures++;
                        report.WriteLine($"{(pass?"PASS":"FAIL")} rail {fields[2]} covered {mask.X} {seen} expected {expected}");
                    }
                }
                continue;
            }
            if(fields.Length==5){
                // Place partial HUD captures at their original coordinates. No other world cues.
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())dc.DrawImage(frame,new Rect(int.Parse(fields[3]),int.Parse(fields[4]),frame.PixelWidth,frame.PixelHeight));
                var screen=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                screen.Render(visual);
                CheckSilver(screen,expected,fields[2]);
                if(expected==GameView.Safe){
                    var mask=new DrawingVisual();
                    using(var dc=mask.RenderOpen())dc.DrawRectangle(Brushes.Black,null,new Rect(1676,923,96,46));
                    screen.Render(mask);
                    CheckSilver(screen,expected,"safe-one-row-covered");
                }
                if(frame.PixelWidth==1920&&expected==GameView.Exploration){
                    var mask=new DrawingVisual();
                    using(var dc=mask.RenderOpen())dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,500,1080));
                    screen.Render(mask);
                    CheckSilver(screen,expected,fields[2]+"-left-covered");
                }
                continue;
            }
            if(fields.Length==4){
                foreach(int height in new[]{720,1080,1440}){
                    double scale=height/(double)frame.PixelHeight;
                    var actual=probe.FromImage(frame,scale,silver:true);
                    var scaled=new TransformedBitmap(frame,new ScaleTransform(scale,scale));
                    int w=scaled.PixelWidth,h=scaled.PixelHeight;
                    var data=new byte[w*h*4];
                    new FormatConvertedBitmap(scaled,PixelFormats.Bgr32,null,0).CopyPixels(data,w*4,0);
                    var area=Desktop.ScanArea(new Rect(0,0,w,h),true);
                    var pixels=new byte[480*232*4];
                    for(int y=0;y<232;y++)for(int x=0;x<480;x++){
                        int xx=(int)area.X+x*(int)area.Width/480,yy=(int)area.Y+y*(int)area.Height/232;
                        Array.Copy(data,4*(yy*w+xx),pixels,4*(y*480+x),4);
                    }
                    bool bar=Desktop.HasSilverBar(pixels,Rect.Empty);
                    bool pass=(actual==expected||expected==GameView.Unknown&&actual==GameView.Exploration)&&bar==bool.Parse(fields[3]);
                    if(!pass)failures++;
                    report.WriteLine($"{(pass?"PASS":"FAIL")} silver {fields[2]} {height} {actual} bar={bar}");
                }
                continue;
            }
            if(expected==GameView.WorldMap){
                // PiP can obscure either end of the zoom slider, or the entire left edge.
                foreach(var mask in new Rect[]{new(0,590,540,304),new(0,182,540,304),new(0,378,560,315)}){
                    var visual=new DrawingVisual();
                    using(var dc=visual.RenderOpen()){
                        dc.DrawImage(frame,new Rect(0,0,1920,1080));
                        dc.DrawRectangle(Brushes.Black,null,mask);
                    }
                    var covered=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
                    covered.Render(visual);
                    foreach(int h in new[]{720,900,1080,1440,2160}){
                        var actual=probe.FromImage(covered,h/1080d);
                        if(actual!=expected)failures++;
                        report.WriteLine($"{(actual==expected?"PASS":"FAIL")} {fields[2]} covered {mask.Y} {h} {actual}");
                    }
                }
            }
            foreach(int h in new[]{1080,720,900,1440,2160}){
                if(expected==GameView.Dialogue&&probe.FromImage(frame,h/1080d,true)!=expected){
                    report.WriteLine($"FAIL dialogue with sound icon obscured at {h}");failures++;
                }
                var result=probe.FromImage(frame,h/1080d);
                bool good=result==expected;
                if(!good)failures++;
                report.WriteLine($"{(good?"PASS":"FAIL")} {fields[2]} {h} {result}");
            }
        }
        if(failures>0)throw new Exception($"{failures} page samples failed");
        var tracker=new PageTracker();
        void Check(bool pass,string name){
            if(!pass)throw new Exception(name);report.WriteLine("PASS "+name);
        }
        const GameView menu=GameView.SystemPage,world=GameView.Exploration,unknown=GameView.Unknown;
        var follow=new GuideFollow();
        const GameView guided=GameView.GuidedMenu;
        foreach(bool keyboard in new[]{true,false}){
            var opening=new MapTransition();
            opening.Poll(keyboard,!keyboard,!keyboard,1);
            Check(opening.Filter(world,1.1)==world&&opening.Filter(menu,1.3)==unknown&&opening.Filter(menu,1.7)==unknown,
                $"map animation before controls keyboard={keyboard}");
            Check(opening.Filter(GameView.WorldMap,1.8)==GameView.WorldMap&&opening.Filter(menu,2.1)==unknown&&
                opening.Filter(world,2.15)==world&&opening.Filter(menu,2.2)==menu,"map exit then regular menu");
            opening.Reset();opening.Poll(keyboard,!keyboard,!keyboard,3);opening.Poll(keyboard,!keyboard,!keyboard,3.9);
            Check(opening.Filter(menu,4.1)==menu,"unconfirmed map or held key expires");
            opening.Reset();opening.Poll(false,true,false,5);
            Check(opening.Filter(menu,5.1)==menu,"unrelated click does not suppress menus");
        }
        var mapVisit=new PageTracker();
        follow.Hear("打开地图",true,1);
        for(int i=0;i<6;i++)mapVisit.Update(follow.Observe(GameView.WorldMap,2+i));
        Check(!mapVisit.Hidden&&!mapVisit.Pending&&!mapVisit.Exploring&&!follow.Active,"map stays visible without a combat transition");
        mapVisit.Update(follow.Observe(menu,8));
        Check(mapVisit.Update(follow.Observe(menu,9))&&mapVisit.Hidden,"next menu still pauses");
        for(int i=0;i<3;i++)mapVisit.Update(GameView.WorldMap);
        Check(!mapVisit.Hidden,"menu to map restores the player");
        Check(probe.FromImage(blank,profile:Profile.Rail)==unknown,"rail transition");
        var battle=new Fight();
        const GameView combat=GameView.Combat;
        Check(probe.FromImage(blank,profile:Profile.Zen)==unknown,"zen transition");
        var z=new Fight();
        int Z(double time,bool hit=false,bool held=false,bool changed=false,GameView view=combat)=>z.ActionSample(view,time,1,hit,held,changed);
        Check(Z(0,changed:true)==0&&Z(1,changed:true)==0&&Z(5,changed:true)==0&&!z.Active,"zen no attack on aggro, even when energy changes");
        Check(Z(6,true)==0&&Z(8)==0&&!z.Active,"zen no isolated skill");
        Check(Z(9,true,view:world)==0&&Z(9.2,true,view:world)==0&&!z.Active,"zen attacks in field keep playing");
        Check(Z(9.3)==0&&Z(9.5,changed:true)==0&&!z.Active,"zen discard field swings on aggro");
        Check(Z(9.7,true)==0&&Z(10.6,changed:true)==0&&!z.Active,"zen late or passive energy change");
        Check(Z(11,true,true)==0&&Z(11.2,held:true)==0&&Z(11.55,held:true)==1,"zen held attack");
        Check(Z(12,view:world)==0&&Z(12.8,view:unknown)==0&&Z(17,view:world)==0&&Z(18.2,view:world)==-1,"zen confirm stable return");
        Check(Z(20,true,changed:true)==0&&Z(20.15)==0&&Z(20.3,changed:true)==1,"zen energy change after attack only");
        z.Override();
        Check(Z(21,true,changed:true)==0&&Z(22,true,changed:true)==0&&z.Ignore,"zen ignore until stable field");
        Z(23,view:world);Z(24.1,view:world);
        Z(25,true);z.LoseFocus();Z(25.1);
        Check(!z.Ignore&&Z(25.2,true)==0&&Z(25.4,true)==1,"zen rearm without background clicks");
        z.Clear();
        Check(Z(30,true,true,view:world)==0&&Z(31,held:true)==0&&Z(31.2,held:true)==0&&Z(31.5,held:true)==1,
            "zen continuous hold must persist in combat");
        Check(battle.TurnSample(combat,1,1)==0&&battle.TurnSample(unknown,1.1,1)==0&&
            battle.TurnSample(combat,2,1)==0&&battle.TurnSample(combat,2.2,1)==1,"two consistent battle samples");
        Check(battle.TurnSample(unknown,30,1)==0&&battle.TurnSample(world,31,1)==0&&
            battle.TurnSample(menu,32,1)==0&&battle.TurnSample(world,35,1)==0&&battle.Active,"animation and menu keep battle");
        battle.LoseFocus();
        Check(battle.TurnSample(world,50,1)==0&&battle.TurnSample(world,51.1,1)==-1,"reconfirm field on refocus");
        battle.Override();
        Check(battle.TurnSample(combat,53,1)==0&&battle.TurnSample(combat,63,1)==0&&battle.Ignore,"manual override lasts until field");
        battle.TurnSample(world,70,1);battle.TurnSample(world,72,1);
        Check(!battle.Ignore&&!battle.Active,"battle rearmed after returning");
        follow.Hear("打开手机",true,1);
        Check(follow.Observe(menu,2)==guided&&follow.Observe(combat,3)==combat&&!follow.Active&&follow.Observe(menu,4)==menu,"battle cancels guided menu");
        foreach(var phrase in new[]{"打开相机","按L键","拍一张照","打开绳网","打开系统","打开手机菜单","进入编队","按M","打开导航","点开星轨航图","前往界域定锚","打开任务","我们先传送到蒙德城","到下一个传送点","去这个传送锚点","打开小地图","打开大地图","按一下M键",
                "进入系统菜单","点开派蒙","把时间调到明天","调整一下游戏时间","把时间改成晚上","调到晚上","换队伍","进入队伍画面","打开搭档","按一下ESC","打开背包"}){
            follow.Reset();follow.Hear(phrase,true,1);
            Check(follow.Observe(menu,15)==guided&&follow.Active,phrase);
        }
        foreach(var phrase in new[]{"不要拍照","不用打开相机","看小地图左上角","不用传送到这里","这个传送点旁边","看到传送点旁边有宝箱","不要打开菜单","这里不是传送点","先别调整时间","这个队伍不错","不要换队伍","打开地图不对直接走过去"}){
            follow.Reset();follow.Hear(phrase,true,1);
            Check(follow.Observe(menu,2)==menu&&!follow.Active,"ignore "+phrase);
        }
        follow.Reset();follow.Hear("打开队伍",false,1);follow.Hear("打开队伍界面",true,2);
        Check(follow.Observe(menu,20)==menu,"expire unused request");
        follow.Hear("打开地图",false,21);
        Check(follow.Observe(menu,22)==guided&&follow.Observe(unknown,25)==unknown&&follow.Observe(menu,52)==guided,"stay through submenu and loading");
        for(int i=0;i<3;i++)follow.Observe(world,53+i*.2);
        follow.Hear("打开地图",true,54);
        Check(!follow.Active&&follow.Observe(menu,55)==menu,"consume once despite late final");
        follow.Hear("打开主菜单",true,56);
        Check(follow.Observe(menu,57)==guided&&follow.Observe(GameView.Dialogue,58)==GameView.Dialogue&&!follow.Active,"dialogue retains priority");
        follow.Hear("传送到左边",true,61);follow.Reset();
        Check(follow.Observe(menu,62)==menu,"seek clears follow cue");
        follow.Observe(GameView.Stealth,70);follow.Observe(unknown,82);
        Check(!follow.Active,"lost HUD cannot permanently suppress combat");
        tracker.Update(menu);tracker.Update(menu);
        tracker.Update(GameView.Safe);tracker.Update(GameView.Safe);tracker.Update(GameView.Safe);
        follow.Reset();
        follow.Observe(GameView.Safe,100);
        Check(follow.Observe(menu,100.4)==GameView.Safe&&follow.Observe(menu,101.1)==GameView.Safe&&
            follow.Observe(menu,101.3)==menu,"safe tolerates short dropouts without extending its own timeout");
        follow.Observe(GameView.Safe,102);
        for(int i=1;i<=3;i++)follow.Observe(world,102+.15*i);
        Check(follow.Observe(menu,102.6)==menu,"returning to exploration clears safe grace");
        var transition=new PageTracker();
        for(int i=0;i<3;i++)transition.Update(menu,true);
        Check(!transition.Hidden&&!transition.Update(GameView.Safe,true)&&!transition.Pending,"safe entry ignores early close button");
        for(int i=0;i<4;i++)transition.Update(menu,true);
        Check(transition.Hidden,"sustained Silver menu still hides");
        Check(!tracker.Hidden&&!tracker.Exploring,"safe restores overlay without declaring combat over");
        tracker.Clear();
        Check(!tracker.Update(menu)&&!tracker.Update(world)&&!tracker.Hidden,"ignore transient menu");
        Check(!tracker.Update(menu)&&tracker.Update(menu)&&tracker.Hidden,"confirm menu");
        Check(!tracker.Update(world)&&!tracker.Update(unknown)&&!tracker.Update(GameView.Dialogue)&&tracker.Hidden,"no resume on transition");
        Check(!tracker.Update(world)&&!tracker.Update(world)&&tracker.Update(world)&&!tracker.Hidden,"stable return");
        tracker.Clear(true);
        Check(!tracker.Update(menu)&&!tracker.Update(menu)&&!tracker.Hidden,"manual bypass");
        tracker.Update(world);tracker.Update(world);tracker.Update(world);
        Check(!tracker.Update(menu)&&tracker.Update(menu)&&tracker.Hidden,"rearm after exploration");
    }
}
#endif
