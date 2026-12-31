using static GuideRunner.UI;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using Stroke=System.Windows.Media.Pen;

namespace GuideRunner;
partial class Main {
    bool endfield=>wind&&themeId==5;
    const string Graphite="#191A1C", Signal="#FFE600";
    static readonly Lazy<Brush> fieldPaper=new(()=>Terrain(false)),fieldRail=new(()=>Terrain(true));
    // Fine contours in the navigation rail and a receding calibration grid below the controls.
    static Brush Terrain(bool dark){
        var drawing=new DrawingGroup();
        var area=new Rect(0,0,dark?207:1000,800);
        using(var dc=drawing.Open()){
            dc.PushClip(new RectangleGeometry(area));
            dc.DrawRectangle(dark?Wash("#292A2C","#111214",85):Wash("#F7F7F7","#DCDDDD",90),null,area);
            var line=new Stroke(Br(dark?"#16FFFFFF":"#1185898D"),.8);
            dc.PushTransform(new TranslateTransform(dark?210:958,dark?494:147));
            for(int i=0;i<35;i++){
                double r=20+i*10;
                var contour=new StreamGeometry();
                using(var path=contour.Open()){
                    for(int j=0;j<128;j++){
                        double a=Math.PI*j/64;
                        double radius=r*(1+.13*Math.Sin(3*a+i*.045)+.06*Math.Cos(7*a)+.026*Math.Cos(13*a+i*.1));
                        var p=new Point(radius*Math.Cos(a),radius*1.36*Math.Sin(a));
                        if(j==0)path.BeginFigure(p,false,true);else path.LineTo(p,true,true);
                    }
                }
                dc.DrawGeometry(null,line,contour);
            }
            dc.Pop();
            if(!dark){
                for(int j=0;j<12;j++){
                    double y=601+7*j+j*j, step=18+2.4*j;
                    for(double x=500%step;x<1000;x+=step)
                        dc.DrawRectangle(Br("#4053565A"),null,new Rect(x,y,1+j*.14,1+j*.14));
                }
                for(int x=55;x<1000;x+=148){
                    var mark=new Stroke(Br("#55414549"),1);
                    dc.DrawLine(mark,new(x-5,685),new(x+5,685));
                    dc.DrawLine(mark,new(x,680),new(x,690));
                }
            }
            dc.Pop();
        }
        var brush=new DrawingBrush(drawing);brush.Freeze();return brush;
    }
    static Brush Hatch(string color,double width){
        var tile=new DrawingGroup();
        using(var dc=tile.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,width));
            dc.DrawLine(new Stroke(Br(color),1),new(0,width),new(width,0));
        }
        var brush=new DrawingBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new(0,0,width,width)};
        brush.Freeze();return brush;
    }
    static readonly Brush stripes=Hatch("#30222324",6),paperGrain=Hatch("#0E161719",4);
    static TextBlock Machine(string text,double size,string color){
        var t=Txt(text,size,color,true);t.FontFamily=new FontFamily("Arial Black");return t;
    }
    static Grid FieldDivider(string title,int size,bool light){
        var label=H(new Border{Width=4,Height=size,Background=Br(light?Graphite:Signal)},
            Txt(title,size,light?Graphite:"#EEEEEE",true).Space(8));
        var rule=new Grid{Height=8,VerticalAlignment=VerticalAlignment.Center};
        rule.Children.Add(new Border{Height=1,Background=Br(light?"#44000000":"#50FFFFFF")});
        if(light)rule.Children.Add(new Border{Background=stripes,Width=46,HorizontalAlignment=HorizontalAlignment.Right});
        rule.Margin=new(12,0,0,0);
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());
        grid.Children.Add(label);Grid.SetColumn(rule,1);grid.Children.Add(rule);return grid;
    }
    static readonly Lazy<ControlTemplate> fieldSwitch=new(()=>(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ToggleButton">
      <Border x:Name="track" Width="44" Height="22" Background="#66686A" CornerRadius="2">
        <Border x:Name="tab" Width="16" Margin="3" HorizontalAlignment="Left" Background="White" CornerRadius="1"/>
      </Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsChecked" Value="True">
          <Setter TargetName="track" Property="Background" Value="#FFE600"/>
          <Setter TargetName="tab" Property="Background" Value="#191A1C"/>
          <Setter TargetName="tab" Property="HorizontalAlignment" Value="Right"/>
        </Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
    """));
    static void FieldAction(Button b,bool primary){
        b.Template=UI.FlatButton;
        b.Background=Br(primary?Signal:Graphite);b.Foreground=Br(primary?Graphite:"#FFFFFF");
        b.FontWeight=FontWeights.Bold;
    }
    static void FieldSetting(UIElement control){
        if(control is Panel group)foreach(UIElement child in group.Children)FieldSetting(child);
        if(control is ToggleButton sw)sw.Template=fieldSwitch.Value;
        if(control is Button b)FieldAction(b,b.Background==Br(Mint));
        if(control is TextBox input){
            input.Background=Br("#ECEDEE");input.Foreground=Br(Graphite);
            input.CaretBrush=Br(Graphite);input.BorderBrush=Br("#ADAFB1");input.SelectionBrush=Br("#AB8C00");
        }
    }
    // Preserve the sticker outline, both mascots and the hand at the right edge.
    // Reserve space for the title, then fit the diagonal and the illustrated portion.
    Border FieldBanner(StackPanel words,bool home){
        var panel=new Grid{Height=home?220:156,Background=Br("#FCFCFC"),ClipToBounds=true};
        panel.Children.Add(new Border{Background=paperGrain});
        var art=new ImageBrush(skin.Image){Stretch=Stretch.Fill};
        var portrait=new Border{Background=art,HorizontalAlignment=HorizontalAlignment.Right};
        RenderOptions.SetBitmapScalingMode(portrait,BitmapScalingMode.HighQuality);
        var stripe=new Border{Background=Br(Signal),Height=home?15:12,VerticalAlignment=VerticalAlignment.Center,RenderTransform=new TranslateTransform(0,home?-14:-27)};
        panel.Children.Add(stripe);
        if(home){
            var marks=new Canvas{Height=130,VerticalAlignment=VerticalAlignment.Center};
            foreach(int y in new[]{0,123}){
                var point=Machine("+",16,"#797D80");
                Canvas.SetLeft(point,247);Canvas.SetTop(point,y-9);marks.Children.Add(point);
            }
            panel.Children.Add(marks);
        }
        panel.Children.Add(new Border{Background=stripes,Width=22,Height=stripe.Height,VerticalAlignment=stripe.VerticalAlignment,
            HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=stripe.RenderTransform});
        var cut=new Grid{Background=Br(Signal),Height=home?39:30,Width=410,HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,RenderTransform=new RotateTransform(-60)};
        var wordmark=Machine("ENDFIELD",home?29:21,Graphite);
        wordmark.HorizontalAlignment=HorizontalAlignment.Center;
        cut.Children.Add(wordmark);
        foreach(var edge in new[]{HorizontalAlignment.Left,HorizontalAlignment.Right})
            cut.Children.Add(new Border{Background=stripes,Width=home?114:139,HorizontalAlignment=edge});
        var band=new Canvas();band.Children.Add(cut);panel.Children.Add(band);panel.Children.Add(portrait);
        panel.SizeChanged+=(_,_)=>{
            double width=panel.ActualWidth;
            if(width<=0)return;
            // The left sticker starts at 39% of the asset, halfway down the image.
            double ratio=(double)skin.Image.PixelWidth/skin.Image.PixelHeight;
            double textWidth=home?277:273;
            double fit=(width-textWidth)/(.62*ratio+.34);
            double h=home?Math.Clamp(Math.Min(fit,width*.268),173,244)
                         :Math.Clamp(Math.Min(fit,width*.20),156,196);
            panel.Height=h;
            double left=Math.Max(Math.Max(textWidth,width*.34),width-h*ratio);
            double run=h/Math.Sqrt(3);
            portrait.Width=Math.Max(0,width-left);
            double visible=Math.Min(1,portrait.Width/(h*ratio));
            art.Viewbox=new Rect(1-visible,0,visible,1);
            portrait.Clip=new PathGeometry([new PathFigure(new(run,0),[
                new LineSegment(new(portrait.Width,0),true),new LineSegment(new(portrait.Width,h),true),
                new LineSegment(new(0,h),true)],true)]);
            // Centre the rotated strip on the sloping edge, with a small overlap under the image.
            wordmark.FontSize=Math.Min(home?29:21,h*.14);
            Canvas.SetLeft(cut,left+run/2-cut.Width*.25-(cut.Height-1)*.866);
            Canvas.SetTop(cut,h*.5+cut.Width*.433-(cut.Height-1)*.5);
        };
        words.VerticalAlignment=VerticalAlignment.Center;words.HorizontalAlignment=HorizontalAlignment.Left;
        panel.Children.Add(words.Space(home?30:26));
        return new Border{Child=panel,BorderBrush=Br("#C7C8C9"),BorderThickness=new(1)};
    }
}
