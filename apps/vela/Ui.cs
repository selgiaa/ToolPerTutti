// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Path=System.IO.Path;

namespace Vela {
public partial class Ui {
    const string Ink="#142541",Soft="#5D6E87",Blue="#225CE4",Line="#E0E6F0",Paper="#F5F7FB",White="#FFFFFF",Mint="#087958",Red="#BA4248";
    static readonly Dictionary<string,string> icons=new Dictionary<string,string>{
        {"transfer","M3 7H20L15 2 M20 17H3L8 22"},
        {"wifi","M2 8Q12 -1 22 8 M5.5 12Q12 6 18.5 12 M9 16Q12 13 15 16 M12 20L12 20.25"},
        {"backup","M12 2L21 5V11 Q21 18 12 22 Q3 18 3 11V5Z M8 12L11 15L16 9"},
        {"history","M3 4V10H9 M3 10 A9 9 0 1 1 5 18 M12 7V12L16 14"},
        {"gear","M10 2H14L15 5L17 6L20 5L22 9L20 11V13L22 15L20 19L17 18L15 19L14 22H10L9 19L7 18L4 19L2 15L4 13V11L2 9L4 5L7 6L9 5Z M12 8.5A3.5 3.5 0 1 0 12 15.5A3.5 3.5 0 1 0 12 8.5"},
        {"help","M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 M9 9A3 3 0 1 1 14 11Q12 12 12 13.5 M12 17V17.2"},
        {"disk","M3 14L5 5Q5 4 7 4H17Q19 4 19 5L21 14 M4 13H20Q22 13 22 15V18Q22 20 20 20H4Q2 20 2 18V15Q2 13 4 13 M6 16.5H6.2 M10 16.5H10.2"},
        {"photo","M6 3H18Q21 3 21 6V18Q21 21 18 21H6Q3 21 3 18V6Q3 3 6 3 M3 17L9 11L13 15L17 11L21 15 M15 7.5A1.5 1.5 0 1 0 15 10.5A1.5 1.5 0 1 0 15 7.5"},
        {"video","M5 5H13Q16 5 16 8V16Q16 19 13 19H5Q2 19 2 16V8Q2 5 5 5 M16 10L22 6V18L16 14"},
        {"edit","M3 7H11 M17 7H21 M3 17H7 M13 17H21 M14 4A3 3 0 1 0 14 10A3 3 0 1 0 14 4 M10 14A3 3 0 1 0 10 20A3 3 0 1 0 10 14"},
        {"doc","M6 2H14L20 8V20Q20 22 18 22H6Q4 22 4 20V4Q4 2 6 2 M14 2V8H20 M8 13H16 M8 17H13"},
        {"folder","M4 5H10L13 8H20Q22 8 22 10V18Q22 20 20 20H4Q2 20 2 18V7Q2 5 4 5 M2 11H22"},
        {"phone","M8 2H16Q19 2 19 5V19Q19 22 16 22H8Q5 22 5 19V5Q5 2 8 2 M10 18H14"},
        {"refresh","M20 5V10H15 M4 19V14H9 M20 10A8.3 8.3 0 0 0 5 7 M4 14A8.3 8.3 0 0 0 19 17"},
        {"search","M10.5 3A7.5 7.5 0 1 0 10.5 18A7.5 7.5 0 1 0 10.5 3 M16 16L21 21"},
        {"arrow","M3 12H21 M14 5L21 12L14 19"},
        {"copy","M12 2V15M6 9L12 15L18 9 M3 15V19Q3 21 5 21H19Q21 21 21 19V15"},
        {"check","M4 12L10 18L21 6"},
        {"close","M5 5L19 19 M19 5L5 19"},
        {"link","M10 5H5Q3 5 3 7V19Q3 21 5 21H17Q19 21 19 19V14 M13 3H21V11 M21 3L10 14"},
        {"list","M4 5H4.4 M9 5H21 M4 12H4.4 M9 12H21 M4 19H4.4 M9 19H21"},
        {"lock","M5 11H19Q21 11 21 13V19Q21 21 19 21H5Q3 21 3 19V13Q3 11 5 11 M7 11V7A5 5 0 0 1 17 7V11 M12 15V17"}
    };
    public static SolidColorBrush Color(string s){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(Theme(s));b.Freeze();return b;}
    public static FrameworkElement Logo(double n){
        var canvas=new Canvas{Width=44,Height=44};
        canvas.Children.Add(new Rectangle{Width=44,Height=44,RadiusX=13,RadiusY=13,Fill=new LinearGradientBrush(Color("#3986FF").Color,Color("#1748CD").Color,70)});
        canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M22 6L23 29H7Z M7 32H37L31 36H13Z"),Fill=Brushes.White});
        canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M26 14L37 29H26Z"),Fill=Color("#98E2FF")});
        return new Viewbox{Width=n,Height=n,Child=canvas};
    }
    static FrameworkElement Icon(string key,string color,double size=19){
        var p=new System.Windows.Shapes.Path{Data=Geometry.Parse(icons[key]),Stroke=Color(color),StrokeThickness=1.85,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var c=new Canvas{Width=24,Height=24};c.Children.Add(p);
        return new Viewbox{Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center};
    }
    static TextBlock T(string s,double size=14,string color=Ink,bool bold=false){
        return new TextBlock{Text=s,FontFamily=new FontFamily("Segoe UI"),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,FontSize=size,Foreground=Color(color),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    static TItem M<TItem>(TItem e,double l=0,double t=0,double r=0,double b=0) where TItem:FrameworkElement {e.Margin=new Thickness(l,t,r,b);return e;}
    static TItem Add<TItem>(Panel panel,TItem child,int col=0,int row=0) where TItem:UIElement{Grid.SetColumn(child,col);Grid.SetRow(child,row);panel.Children.Add(child);return child;}
    static Border Box(UIElement child,string bg=White,int pad=20,double radius=15,string stroke=Line){
        return new Border{Child=child,Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),Background=Color(bg),BorderBrush=Color(stroke),BorderThickness=new Thickness(stroke=="Transparent"?0:1)};
    }
    static StackPanel Stack(params UIElement[] children){var s=new StackPanel();foreach(var c in children)s.Children.Add(c);return s;}
    static StackPanel Row(params UIElement[] children){var s=Stack(children);s.Orientation=Orientation.Horizontal;s.VerticalAlignment=VerticalAlignment.Center;return s;}
    static Grid Cols(params double[] sizes){
        var g=new Grid();foreach(double n in sizes)g.ColumnDefinitions.Add(new ColumnDefinition{Width=n<0?new GridLength(-n,GridUnitType.Star):n==0?GridLength.Auto:new GridLength(n)});return g;
    }
    static Grid Split(UIElement first,UIElement second){var g=Cols(-1,0);Add(g,first);Add(g,second,1);return g;}
    static Border Tile(string icon,string fg,string bg,int side=42){
        var b=Box(Icon(icon,fg,side*.54),bg,0,side*.28,"Transparent");b.Width=b.Height=side;b.VerticalAlignment=VerticalAlignment.Center;return b;
    }
    static Button B(string text,Action act,string icon="",bool primary=false,bool flat=false){
        string fg=primary?"#FEFEFE":flat?Blue:Ink;
        var label=T(text,13.5,fg,true);label.TextWrapping=TextWrapping.NoWrap;
        var b=new Button{Content=icon==""?(UIElement)label:Row(M(Icon(icon,fg,17),0,0,8),label),Background=Color(primary?"#235BD8":flat?"Transparent":White),BorderBrush=Color(primary?Blue:flat?"Transparent":"#D7E0ED"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
        if(flat)b.Padding=new Thickness(9,7,9,7);
        b.Click+=(s,e)=>{try{act();}catch(Exception x){Alert(x.Message);}};return b;
    }
    static CheckBox Check(string text,bool value){return new CheckBox{Content=text,Padding=new Thickness(10,0,0,0),IsChecked=value,VerticalAlignment=VerticalAlignment.Center};}
    static void Alert(string msg){MessageBox.Show(msg,"Vela",MessageBoxButton.OK,MessageBoxImage.Information);}
    static bool Confirm(string msg){return MessageBox.Show(msg,"Vela",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
    static string Choose(string initial){
        using(var d=new Forms.FolderBrowserDialog{Description="Seleziona la cartella sul PC",ShowNewFolderButton=true}){
            if(Directory.Exists(initial))d.SelectedPath=initial;
            return d.ShowDialog()==Forms.DialogResult.OK?d.SelectedPath:null;
        }
    }
    static void ShowPath(string path){
        if(!Directory.Exists(path)&&!File.Exists(path)){Alert("Percorso non disponibile. Controlla che l’unità sia collegata.");return;}
        if(File.Exists(path))Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\""){UseShellExecute=false});
        else Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=false});
    }
    static void OpenApple(){
        try{
            Type shell=Type.GetTypeFromProgID("Shell.Application");
            dynamic obj=Activator.CreateInstance(shell);
            dynamic folder=obj.NameSpace("shell:AppsFolder");
            foreach(dynamic item in folder.Items()){
                string path=(string)item.Path;
                if(path!=null&&path.StartsWith("AppleInc.AppleDevices_",StringComparison.OrdinalIgnoreCase)){item.InvokeVerb();return;}
            }
        }catch{}
        Process.Start("https://apps.microsoft.com/detail/9np83lwlpz9k?hl=it-IT&gl=IT");
    }
    public static void LoadStyles(){
        Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Store.Resource("Styles.xaml")));
    }
    Window window; Grid body,shell;StackPanel panel;TextBlock title,subtitle,space;ProgressBar disk;
    Button[] nav=new Button[11]; Border badge; int page;
    Prefs prefs;
    List<Phone> phones=new List<Phone>();
    Phone phone;
    List<Media> library=new List<Media>();
    List<string> issues=new List<string>();
    DispatcherTimer timer;
    bool finding,busy,preview,scanned;CancellationTokenSource source;
    Wifi wifi;
    public Ui(bool design=false){preview=design;prefs=design?new Prefs{Folder=@"C:\Trasferimenti\iPhone"}:Store.Get<Prefs>("impostazioni.json");}
    public void Start(){
        dark=prefs.Dark;ApplyTheme();
        if(!Auth.Startup())return;
        window=new Window{Title="Vela 2.0 Pro beta 1  •  Da iPhone a PC",Width=Math.Min(1210,SystemParameters.WorkArea.Width),Height=Math.Min(846,SystemParameters.WorkArea.Height),
            MinWidth=870,MinHeight=590,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Color(Paper),WindowStyle=WindowStyle.SingleBorderWindow};
        Application.Current.MainWindow=window;window.Content=Build();
#if TEST
        if(preview){
            window.ShowActivated=false;window.ShowInTaskbar=false;window.Opacity=0;
            window.Loaded+=async(s,e)=>{timer.Stop();await Simulate();};
        }else
#endif
        window.Loaded+=async (s,e)=>{await Discover(false);Schedule();};
        timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
        timer.Tick+=async(s,e)=>{if(!busy&&wifi==null&&!modal){await Discover(false);Schedule();}};timer.Start();
        window.Closing+=(s,e)=>{
            if(busy){e.Cancel=true;if(source==null)Alert("Attendi che il backup in corso sia terminato.");else if(Confirm("Interrompere il lavoro in corso? I file già copiati resteranno sul PC."))source.Cancel();}
            else if(wifi!=null){if(!Confirm("Chiudere la sessione Wi-Fi e uscire?"))e.Cancel=true;else EndWifi(false,false);}
        };
        window.Closed+=(s,e)=>{timer.Stop();if(tray!=null)tray.Dispose();};
        Application.Current.Run(window);
    }
    public Grid Build(){
        dark=prefs.Dark;ApplyTheme();shell=Cols(226,-1);shell.Background=Color(Paper);shell.UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(shell,TextFormattingMode.Display);
        var sidebar=new DockPanel{LastChildFill=false};
        var side=Add(shell,Box(new ScrollViewer{Content=sidebar,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},White,0,0,"Transparent"));
        side.Padding=new Thickness(14,22,14,16);side.BorderThickness=new Thickness(0,0,1,0);side.BorderBrush=Color(Line);
        var brand=M(Row(Logo(40),M(T("Vela",26,Ink,true),10,-3),M(Box(T("PRO",11,Blue,true),"#EAF1FF",5,6,"Transparent"),9,1)),10,0,0,22);
        DockPanel.SetDock(brand,Dock.Top);Add(sidebar,brand);
        var top=Stack();DockPanel.SetDock(top,Dock.Top);Add(sidebar,top);
        Add(top,M(T("DISPOSITIVO",10.5,"#7A8BA4",true),14,0,0,7));
        var bottom=Stack();DockPanel.SetDock(bottom,Dock.Bottom);Add(sidebar,bottom);
        foreach(int i in new[]{7,0,1,6,2,9,8,10,3,4,5}){
            if(i==9)Add(top,M(T("STRUMENTI",10.5,"#7A8BA4",true),14,12,0,7));
            Add(i==4||i==5?bottom:top,nav[i]=Menu(i,false));
        }
        space=T("",12,Soft);disk=new ProgressBar{Maximum=100,Height=6};
        Add(bottom,M(Box(Stack(Row(Icon("disk",Soft,18),M(T("Spazio sul PC",13,Ink,true),8)),M(disk,0,14,0,8),space),Paper,14,12,"Transparent"),0,18));
        var wrapper=new Grid{MaxWidth=1170,Margin=new Thickness(32,23,32,24)};
        wrapper.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});wrapper.RowDefinitions.Add(new RowDefinition());
        title=T("",28,Ink,true);subtitle=T("",13.5,Soft);
        badge=Box(null,White,0,16);badge.VerticalAlignment=VerticalAlignment.Center;badge.Padding=new Thickness(12,7,12,7);
        Add(wrapper,M(Split(Stack(title,M(subtitle,0,4)),badge),0,0,0,20));
        body=Add(wrapper,new Grid(),0,1);Add(shell,wrapper,1);
        RefreshSpace();Navigate(7);return shell;
    }
    Button Menu(int index,bool active){
        string[] labels={"Importa via USB","Ricevi via Wi-Fi","Backup iPhone","Cronologia","Impostazioni","Guida","File e iCloud","Panoramica","Conversioni","Rubrica e chat","Automazioni"};
        string[] sym={"transfer","wifi","backup","history","gear","help","folder","phone","edit","list","refresh"};
        string fg=active?Blue:"#4B5F7A";
        var btn=new Button{Background=Color(active?"#EAF1FF":"Transparent"),BorderBrush=Brushes.Transparent,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(12,9,4,9),Margin=new Thickness(0,0,0,2),
            Content=Row(Icon(sym[index],fg,20),M(T(labels[index],14,fg,true),11))};
        btn.Click+=(s,e)=>Navigate(index);return btn;
    }
    void RefreshSpace(){
        long f=Store.Free(prefs.Folder);
        space.Text=f<0?"Unità non disponibile":Store.Size(f)+" disponibili";
        try{var d=new DriveInfo(Path.GetPathRoot(prefs.Folder));disk.Value=100*(1-f/(double)d.TotalSize);disk.Foreground=Color(disk.Value>93?Red:Blue);}catch{disk.Value=0;}
    }
    void Badge(string text,bool green=false){
        badge.Visibility=text.Length==0?Visibility.Collapsed:Visibility.Visible;
        badge.Background=Color(green?"#DBF7EB":"#E8EDF5");badge.BorderThickness=new Thickness(0);
        string c=green?Mint:Soft;
        badge.Child=Row(new Ellipse{Width=7,Height=7,Fill=Color(green?"#16A977":"#8B9AAF")},M(T(text,12.5,c,true),8));
    }
    public void Navigate(int index){
        if(busy)return;
        guided=false;
        if(wifi!=null&&index!=1){
            if(!Confirm("Per cambiare sezione devi chiudere la sessione Wi-Fi. Continuare?"))return;
            EndWifi(false,false);
        }
        page=index;
        for(int i=0;i<nav.Length;i++){
            var orig=nav[i];var updated=Menu(i,i==index);
            object content=updated.Content;updated.Content=null;orig.Content=content;orig.Background=updated.Background;
        }
        title.Text=new[]{"Importa da iPhone","Ricevi via Wi-Fi","Backup iPhone","Cronologia","Impostazioni","Guida ai trasferimenti","File e iCloud","Panoramica","Conversioni","Rubrica e conversazioni","Automazioni"}[index];
        subtitle.Text=new[]{"Copia sul PC foto, video e file accessibili tramite USB.","Invia foto, video e documenti da Safari sulla stessa rete.","Salva un backup locale o recupera i dati di una copia esistente.","Rivedi le copie effettuate e consulta i rapporti.","Personalizza le copie e le verifiche dei file.","Scegli il metodo adatto ai tuoi dati.","Raccogli in un solo posto i contenuti provenienti dalle app e da iCloud.","Gestisci i tuoi iPhone e controlla lo stato delle copie.","Crea versioni compatibili per Windows mantenendo gli originali.","Consulta ed esporta i dati locali e le chat che hai salvato.","Pianifica le copie per il dispositivo scelto."}[index];
        Badge("");RefreshSpace();body.Children.Clear();
        panel=Stack();var sc=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,PanningMode=PanningMode.VerticalOnly};
        Add(body,sc);
        switch(index){case 0:Home();break;case 1:Wireless();break;case 2:Backups();break;case 3:History();break;case 4:Settings();break;case 5:Guide();break;case 6:ExtraFiles();break;case 7:Dashboard();break;case 8:ConvertPage();break;case 9:People();break;case 10:Plans();break;}
        if(!preview&&SystemParameters.ClientAreaAnimation)panel.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0.35,1,TimeSpan.FromMilliseconds(190)));
    }
    void Save(){Store.Set("impostazioni.json",prefs);RefreshSpace();}
    Border Destination(bool change=true){
        string path=(page==0||page==7||page==10)&&phone!=null?Catalog.Target(prefs,phone):prefs.Folder;
        var p=T(path,13,Soft);p.TextWrapping=TextWrapping.NoWrap;p.TextTrimming=TextTrimming.CharacterEllipsis;p.ToolTip=path;
        var g=Cols(0,-1,0);
        Add(g,M(Tile("folder","#BF8011","#FFF3D7",40),0,0,13));
        Add(g,M(Stack(T("Cartella di destinazione",14,Ink,true),M(p,0,4)),0,0,10),1);
        if(change)Add(g,B("Cambia",()=>{
            string folder=SelectTarget();if(folder==null)return;Store.Sub(folder);
            prefs.Folder=folder;Save();Navigate(page);
        }),2);
        var b=Box(g);b.Padding=new Thickness(18,15,18,15);return b;
    }
    string SelectTarget(){
        var editor=new TextBox{Text=prefs.Folder,FontSize=14,Padding=new Thickness(10,9,10,9),VerticalContentAlignment=VerticalAlignment.Center};
        var w=new Window{Width=595,SizeToContent=SizeToContent.Height,Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Vela Pro   •   Destinazione",Background=Color(Paper)};
        var browse=B("Sfoglia",()=>{var d=Choose(editor.Text);if(d!=null)editor.Text=d;},"folder");
        string chosen=null;
        var confirm=B("Usa cartella",()=>{
            string dir=editor.Text.Trim().Trim('"');
            if(!System.Text.RegularExpressions.Regex.IsMatch(dir,@"^(?:[a-zA-Z]:[\\/]|\\\\[^\\/]+\\[^\\/]+)"))throw new IOException("Inserisci un percorso completo su disco o una condivisione di rete.");
            dir=Path.GetFullPath(dir);
            if(!Directory.Exists(dir)&&!Confirm("La cartella non esiste. Crearla in "+dir+"?"))return;
            Store.Sub(dir);chosen=dir;w.DialogResult=true;
        },"check",true);
        w.Content=M(Stack(T("Dove vuoi salvare i file?",19,Ink,true),M(T(@"Scegli un disco locale, un SSD esterno o un NAS già accessibile. Per una condivisione puoi inserire un percorso come \\NAS\Archivio\iPhone.",14,Soft),0,8),M(Split(M(editor,0,0,10),browse),0,16,0,16),Row(confirm,M(B("Annulla",()=>w.Close()),10))),24,24,24,24);
        modal=true;try{w.ShowDialog();return chosen;}finally{modal=false;}
    }
    static Border Hint(string text,string icon="help",bool warning=false){
        var g=Cols(0,-1);Add(g,M(Icon(icon,warning?"#AB7024":Blue,19),0,0,11));Add(g,T(text,13,warning?"#855820":"#355780"),1);
        return Box(g,warning?"#FFF4E1":"#EAF2FF",14,11,"Transparent");
    }
#if TEST
    public void FakeConnected(){phone=new Phone{Name="Apple iPhone",Id="test"};phones.Add(phone);Navigate(7);}
    public Grid DarkPreview(){prefs.Dark=true;return Build();}
    public void DemoChart(){
        phone.Model="iPhone 15 Pro";phone.IOS="18.2";phone.Total=128L<<30;phone.Free=39L<<30;phone.Battery="83%";
        for(int i=0;i<320;i++)library.Add(new Media{Name="Esempio",Group=categories[i%4],Size=(long)(new[]{18,32,1,3}[i%4])*1024*1024});
        scanned=true;Navigate(7);
    }
#endif
}
}
