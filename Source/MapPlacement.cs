using static GuideRunner.UI;
namespace GuideRunner;

// Compass geometry, video crop and enlarged inset placement are independent.
internal static class MapLayout {
    internal static MapCircle Circle(int game,Profile p,Size screen,Rect view,double pixel,bool zenOutdoor=false){
        if((Profile.Supported(game)||game==Profile.PlayerOnly)&&p.Region.SequenceEqual(Profile.DefaultMap(game)))
        {
            var region=p.Region;
            if(game==Profile.Zen&&zenOutdoor)region=[region[0],306d/1080,region[2]];
            return view.IsEmpty?MapCircle.Stock(region,new Rect(screen),1):MapCircle.Stock(region,view,pixel);
        }
        return MapCircle.FromRegion(p.Region,screen);
    }
    internal static void SetClip(FrameworkElement map,bool round,double side){
        if(!round){if(map.Clip!=null)map.Clip=null;return;}
        double r=side/2;
        if(map.Clip is not EllipseGeometry ellipse||ellipse.RadiusX!=r)
            map.Clip=new EllipseGeometry(new Point(r,r),r,r);
    }
    internal static Rect Bounds(int game,MapCircle circle,Size screen,double[]? position,double side){
        side=Math.Min(Math.Clamp(side,100,340),Math.Min(screen.Width,screen.Height));
        double dx=screen.Width-side,dy=screen.Height-side;
        // Silver Palace has additional quest and shortcut controls to the right of its compass.
        double x=game==Profile.Zen?circle.Center.X-circle.Radius-side-48:circle.Center.X+circle.Radius+(game==Profile.Silver?100:48);
        double y=circle.Center.Y-side/2;
        if(position is {Length:2}){x=position[0]*dx;y=position[1]*dy;}
        return new(Math.Clamp(x,0,dx),Math.Clamp(y,0,dy),side,side);
    }
    internal static double[] Normalize(Size screen,Point origin,double side)=>[
        Math.Clamp(origin.X/Math.Max(1,screen.Width-side),0,1),
        Math.Clamp(origin.Y/Math.Max(1,screen.Height-side),0,1)
    ];
}

internal sealed partial class MapPlacement:Window {
    readonly Size screen=new(SystemParameters.PrimaryScreenWidth,SystemParameters.PrimaryScreenHeight);
    readonly Border frame,bar;
    readonly TextBlock status=Txt("",13,Mint,true);
    readonly int game;
    readonly double defaultSize;
    readonly bool round;
    readonly MatrixTransform transform=new();
    MapCircle circle;
    Rect bounds;
    double[]? position;
    double? customSize;
    Vector grab;
    double pixel=1;

    public static void Edit(Settings s,int index,Rect view,ImageSource? source=null){
        var editor=new MapPlacement(s,index,view,source);
        if(editor.ShowDialog()!=true)return;
        var p=s.Profiles[index];
        p.MapPosition=editor.position;p.MapSize=editor.customSize;
        s.Save();
    }
    MapPlacement(Settings s,int index,Rect view,ImageSource? source){
        game=index;defaultSize=s.Size;
        var p=s.Profiles[game];
        round=game==Profile.PlayerOnly&&p.RoundInset;
        position=p.MapPosition;customSize=p.MapSize;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        Title="伴途 · 调整视频小地图";ShowInTaskbar=false;AllowsTransparency=true;Topmost=true;
        Left=Top=0;Width=screen.Width;Height=screen.Height;Background=Br("#42081120");
        FontFamily=new FontFamily("Microsoft YaHei UI");
        var canvas=new Canvas();
        var placeholder=V(Icon("\uE8F0",Mint,28),Txt("视频小地图",15,White,true).Space(0,6));
        placeholder.HorizontalAlignment=HorizontalAlignment.Center;
        placeholder.VerticalAlignment=VerticalAlignment.Center;
        foreach(FrameworkElement item in placeholder.Children)item.HorizontalAlignment=HorizontalAlignment.Center;
        frame=new Border{Background=Br("#E5111C2D"),BorderBrush=Br(Mint),BorderThickness=new(2),
            Cursor=Cursors.SizeAll,Child=source==null?placeholder:new Image{Source=source,Stretch=Stretch.Uniform}};
        canvas.Children.Add(frame);
        bar=Tile(V(Row(Txt("移动视频小地图",16,White,true),status),
            Txt("拖动地图或点选空位，滚轮缩放，方向键微调。",13).Space(0,7,0,12),
            H(Btn("恢复默认",Reset),Btn("取消  Esc",Close).Space(8),Btn("保存  Enter",()=>DialogResult=true,true).Space(8))),14,"#FA111C2D");
        bar.RenderTransform=transform;
        bar.BorderBrush=Br("#6658D7C3");bar.BorderThickness=new(1);
        Content=new Grid{Children={canvas,bar}};
        bar.HorizontalAlignment=HorizontalAlignment.Left;bar.VerticalAlignment=VerticalAlignment.Top;
        Loaded+=(_,_)=>{
            pixel=1/VisualTreeHelper.GetDpi(this).DpiScaleX;
            circle=MapLayout.Circle(game,p,screen,view,pixel);
            Refresh();
        };
        MouseLeftButtonDown+=(_,e)=>{
            if(bar.IsMouseOver)return;
            var pt=e.GetPosition(canvas);
            grab=bounds.Contains(pt)?pt-bounds.TopLeft:new Vector(bounds.Width/2,bounds.Height/2);
            frame.CaptureMouse();MoveTo(pt-grab);
        };
        MouseMove+=(_,e)=>{if(frame.IsMouseCaptured)MoveTo(e.GetPosition(canvas)-grab);};
        MouseLeftButtonUp+=(_,_)=>frame.ReleaseMouseCapture();
        PreviewMouseWheel+=(_,e)=>{ResizeBy(Math.Sign(e.Delta)*4);e.Handled=true;};
        PreviewKeyDown+=(_,e)=>{
            double step=pixel*((Keyboard.Modifiers&ModifierKeys.Shift)!=0?5:1);
            switch(e.Key){
                case Key.Escape:Close();break;
                case Key.Enter:DialogResult=true;break;
                case Key.Left:MoveTo(bounds.TopLeft+new Vector(-step,0));break;
                case Key.Right:MoveTo(bounds.TopLeft+new Vector(step,0));break;
                case Key.Up:MoveTo(bounds.TopLeft+new Vector(0,-step));break;
                case Key.Down:MoveTo(bounds.TopLeft+new Vector(0,step));break;
                case Key.Add:case Key.OemPlus:ResizeBy(4);break;
                case Key.Subtract:case Key.OemMinus:ResizeBy(-4);break;
                default:return;
            }
            e.Handled=true;
        };
    }
    void Reset(){position=null;customSize=null;Refresh();}
    void MoveTo(Point origin){
        position=MapLayout.Normalize(screen,origin,bounds.Width);
        Refresh();
    }
    void ResizeBy(double delta){
        var side=Math.Clamp(bounds.Width+delta,100,Math.Min(340,Math.Min(screen.Width,screen.Height)));
        customSize=side;
        double offset=(side-bounds.Width)/2;
        position=MapLayout.Normalize(screen,bounds.TopLeft-new Vector(offset,offset),side);
        Refresh();
    }
    void Refresh(){
        bounds=MapLayout.Bounds(game,circle,screen,position,customSize??defaultSize);
        frame.Width=frame.Height=bounds.Width;
        if(round)frame.CornerRadius=new(bounds.Width/2);
        MapLayout.SetClip(frame,round,bounds.Width);
        Canvas.SetLeft(frame,bounds.X);Canvas.SetTop(frame,bounds.Y);
        status.Text=$"{bounds.X/pixel:0}, {bounds.Y/pixel:0}  ·  {bounds.Width/pixel:0} px";
        if(bar.ActualWidth>0){
            var center=new Point(bounds.X+bounds.Width/2,bounds.Y+bounds.Height/2);
            transform.Matrix=MapRing.BarPlacement(new MapCircle(center,bounds.Width/2),screen,bar.RenderSize);
        }
    }
}
partial class Player {
    void AddMapCommands(ContextMenu menu){
        menu.Items.Add(MapCommand());
        if(s.Active==0){
            foreach(var (label,large) in new (string,bool?)[]{("自动识别",null),("左上放大图",true),("游戏原尺寸",false)}){
                var crop=new MenuItem{Header="本 P 截取范围 · "+label};
                crop.Click+=(_,_)=>SetMapCrop(large.HasValue?Guide.GenshinCrop(large.Value):null,"视频小地图 · "+label);
                menu.Opened+=(_,_)=>{
                    crop.IsEnabled=large.HasValue||MapSeries?.MapCrop==null;
                    crop.IsChecked=large.HasValue?guide.HasPartCrop&&guide.Crop.SequenceEqual(Guide.GenshinCrop(large.Value)):guide.AutoMap&&crop.IsEnabled;
                };
                menu.Items.Add(crop);
            }
        }
        if(Rail||Zen||FieldGame){
            string name=Zen?"绝区零":Rail?"星铁":s.Active==Profile.Promilia?"蓝色星原":"终末地";
            var reset=new MenuItem{Header=$"本 P 截取范围 · 恢复{name}原尺寸"};
            reset.Click+=(_,_)=>{
                SetMapCrop(Guide.DefaultCrop(s.Active,guide.Id),$"已恢复{name}小地图截取范围");
            };
            menu.Items.Add(reset);
        }
        if(Silver)foreach(bool large in new[]{true,false}){
            var item=new MenuItem{Header=large?"本 P 截取范围 · 左上放大图":"本 P 截取范围 · 游戏原尺寸"};
            item.Click+=(_,_)=>{
                SetMapCrop(Guide.SilverCrop(large),large?"已截取左上放大图":"已截取原尺寸地图");
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        var manual=new MenuItem{Header="框选视频小地图 · 手动校准"};
        manual.Click+=(_,_)=>RequestCrop();
        var inherit=new MenuItem{Header="取消本 P 单独校准"};
        inherit.Click+=(_,_)=>SetMapCrop(null,"已取消本 P 单独校准");
        var clear=new MenuItem{Header="清除整套攻略校准"};
        clear.Click+=(_,_)=>{
            if(MapSeries is not {} album)return;
            album.MapCrop=album.DetectedCrop=null;
            ApplyCrop(guide.HasPartCrop?"已清除整套校准 · 本 P 单独校准保留":"已清除整套校准");
        };
        menu.Opened+=(_,_)=>{
            var album=MapSeries;
            inherit.IsEnabled=guide.HasPartCrop;
            clear.IsEnabled=album?.MapCrop!=null||album?.DetectedCrop!=null;
            string source=guide.HasPartCrop?"仅本 P":album?.MapCrop!=null?"整套攻略":
                s.Active==Profile.PlayerOnly?"默认范围":album?.DetectedCrop!=null?"自动识别 · 整套攻略":"自动识别";
            manual.Header="框选视频小地图 · 当前为"+source;
            clear.Header=album?.MapCrop==null&&s.Active!=Profile.PlayerOnly?"清除整套识别结果":"清除整套攻略校准";
        };
        menu.Items.Add(manual);menu.Items.Add(inherit);menu.Items.Add(clear);
    }
    MenuItem MapCommand(){
        var item=new MenuItem{Header="调整视频小地图位置和大小"};
        item.Click+=(_,_)=>Dispatcher.BeginInvoke(()=>{
            if(!closed&&pip){
                MapPlacement.Edit(s,s.Active,lastViewport,P.Map?hud.Map.Source:null);
                SettingsChanged?.Invoke(s.Active);
            }
        });
        return item;
    }
    Rect lastViewport=Rect.Empty;
}
