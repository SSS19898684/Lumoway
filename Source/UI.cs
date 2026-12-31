using System.Windows.Controls.Primitives;
using System.Windows.Markup;
namespace GuideRunner;
static class UI {
    public const string Mint="#74E7CA", Ink="#0F1420",Soft="#A4B1C7",Card="#1B2435",PanelColor="#141C2B",White="#F0F5FC",BorderColor="#2D394D";
    static readonly Dictionary<string,SolidColorBrush> colors=new();
    public static SolidColorBrush Br(string color){
        if(!colors.TryGetValue(color,out var b)){b=new((Color)ColorConverter.ConvertFromString(color));b.Freeze();colors[color]=b;}
        return b;
    }
    public static TextBlock Txt(string text,double size=14,string color=White,bool strong=false)=>new(){Text=text,Foreground=Br(color),FontSize=size,FontWeight=strong?FontWeights.DemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    public static TextBlock Icon(string c,string color=Soft,int size=17)=>new(){Text=c,Foreground=Br(color),FontSize=size,VerticalAlignment=VerticalAlignment.Center,FontFamily=new FontFamily("Segoe MDL2 Assets")};
    public static StackPanel H(params UIElement[] items){var sp=new StackPanel{Orientation=Orientation.Horizontal};foreach(var it in items)sp.Children.Add(it);return sp;}
    public static StackPanel V(params UIElement[] items){var sp=new StackPanel();foreach(var it in items)sp.Children.Add(it);return sp;}
    public static T Space<T>(this T e,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement{e.Margin=new(l,t,r,b);return e;}
    public static Border Tile(UIElement e,int pad=18,string bg=Card,int rad=12)=>new(){Background=Br(bg),CornerRadius=new(rad),Padding=new(pad),Child=e};
    public static Grid Row(UIElement left,UIElement right){
        var g=new Grid();g.ColumnDefinitions.Add(new());g.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        g.Children.Add(left);Grid.SetColumn(right,1);g.Children.Add(right);return g;
    }
    static ControlTemplate Template(string xml)=>(ControlTemplate)XamlReader.Parse(xml);
    const string buttonMarkup="""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
    <Border x:Name="bg" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Background="{TemplateBinding Background}" CornerRadius="8" Padding="{TemplateBinding Padding}">
    <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/></Border>
    <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="bg" Property="Opacity" Value=".77"/></Trigger>
    <Trigger Property="IsPressed" Value="True"><Setter TargetName="bg" Property="Opacity" Value=".6"/></Trigger></ControlTemplate.Triggers></ControlTemplate>
    """;
    public static readonly ControlTemplate StandardButton=Template(buttonMarkup);
    public static readonly ControlTemplate FlatButton=Template(buttonMarkup.Replace("CornerRadius=\"8\"","CornerRadius=\"2\""));
    static readonly ControlTemplate sw=Template("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ToggleButton">
    <Border x:Name="bg" Background="#43526A" CornerRadius="11" Width="42" Height="23"><Ellipse x:Name="dot" HorizontalAlignment="Left" Width="15" Height="15" Margin="4" Fill="White"/></Border>
    <ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True"><Setter TargetName="bg" Property="Background" Value="#74E7CA"/><Setter TargetName="dot" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="dot" Property="Fill" Value="#112529"/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    public static Button Btn(object text,Action action,bool primary=false){
        var b=new Button{Content=text,Template=StandardButton,FontSize=14,FontWeight=FontWeights.Medium,Foreground=Br(primary?Ink:White),Background=Br(primary?Mint:"#2C394F"),Padding=new(15,9,15,9),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        b.Click+=(_,_)=>action();return b;
    }
    public static ToggleButton Toggle(bool current,Action<bool> change){
        var t=new ToggleButton{IsChecked=current,Template=sw,Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
        t.Click+=(_,_)=>change(t.IsChecked==true);return t;
    }
    public static TextBox Field(string value)=>new(){Text=value,FontSize=14,Background=Br("#111A29"),Foreground=Br(White),Padding=new(12,9,12,9),VerticalContentAlignment=VerticalAlignment.Center,CaretBrush=Br(Mint),BorderBrush=Br(BorderColor),SelectionBrush=Br("#378E87")};
}
