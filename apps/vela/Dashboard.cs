// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using TL=System.Windows.Threading;
using Forms=System.Windows.Forms;
namespace Vela {
public partial class Ui {
    static bool dark;
    static readonly Dictionary<string,string> tones=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {Paper,"#0E1522"},{White,"#182337"},{Ink,"#EFF5FF"},{Line,"#2A3A51"},{Blue,"#89BAFF"},{Soft,"#AFBED4"},
        {Mint,"#58DDAD"},{Red,"#FF8D94"},{"#4B5F7A","#B7CAE0"},{"#7A8BA4","#95A9C6"},{"#EAF1FF","#203E6A"},
        {"#DBF7EB","#123C38"},{"#E8EDF5","#29384F"},{"#EEEFFF","#303451"},{"#EAF2FF","#203752"},{"#355780","#BFDAFF"},
        {"#FFF4E1","#493524"},{"#855820","#FFD393"},{"#D7E0ED","#35465D"},{"#F2F7FF","#182F4F"},{"#385574","#C3D7F9"},
        {"#EEF5FF","#172844"},{"#CFE4FF","#244373"},{"#D8E6FC","#2F4F76"},{"#E9F1FF","#253D5E"},{"#E0ECFF","#224574"},
        {"#1760D2","#90BEFF"},{"#F0E7FF","#3F3159"},{"#7B48DA","#C1A3FF"},{"#FFF0DA","#503926"},{"#C67313","#FFD588"},
        {"#DAF5EF","#123F3D"},{"#00886F","#7BEAD2"},{"#DFF9EE","#183F39"},{"#FFEEEE","#4C2B3C"},{"#DCFAEF","#143B38"}
    };
    static string Theme(string c){string v;return dark&&tones.TryGetValue(c,out v)?v:c;}
    static void ApplyTheme(){
        var x=Store.Resource("Styles.xaml");
        if(dark)x=x.Replace("#233851","#D8E4FA").Replace("#21344E","#DFEAFF").Replace("Background=\"White\"","Background=\"#202E46\"").Replace("Value=\"White\"","Value=\"#202E46\"").Replace("#CEDBEA","#405776").Replace("#486482","#C3D9FF").Replace("#E8EEF7","#354661").Replace("#D5DFEF","#425976");
        var d=Application.Current.Resources.MergedDictionaries;d.Clear();d.Add((ResourceDictionary)XamlReader.Parse(x));
    }
    void ToggleDark(){
        prefs.Dark=!prefs.Dark;Save();dark=prefs.Dark;window.Background=Color(Paper);window.Content=Build();
    }
    Forms.NotifyIcon tray;TL.DispatcherTimer balloon;
    bool modal;string lastConnected="",lastInfo="";DateTime nextInfo;
    void NotifyResult(string summary){
        if(!prefs.Notify||preview)return;
        try{
            if(tray==null){
                tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),Text="Vela Pro"};
                tray.BalloonTipClicked+=(s,e)=>{window.WindowState=WindowState.Normal;window.Activate();};
                balloon=new TL.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
                balloon.Tick+=(s,e)=>{tray.Visible=false;balloon.Stop();};
            }
            tray.Visible=true;tray.ShowBalloonTip(7500,"Vela Pro",summary,Forms.ToolTipIcon.Info);balloon.Stop();balloon.Start();
        }catch{}
    }
    static Border CardStat(string icon,string caption,string value,string fg,string bg){
        var b=Box(Row(Tile(icon,fg,bg,38),M(Stack(T(caption,12.5,Soft),M(T(value,18,Ink,true),0,2)),12)),White,16,14);return b;
    }
    FrameworkElement PhoneArt(double max){
        string art=Store.Resource("Hero.xaml");
        string model=phone==null?"":DisplayPhone();
        if(phone!=null&&System.Text.RegularExpressions.Regex.IsMatch(model,@"iPhone (13|14(?! Pro)|16e|17e)")){
            art=art.Replace("Canvas.Left=\"24\" Canvas.Top=\"3.5\" Width=\"27\" Height=\"7\"","Canvas.Left=\"20\" Canvas.Top=\"-3\" Width=\"35\" Height=\"10\"");
        }
        if(model.Contains("Pro"))art=art.Replace("#1644CB","#3B28BE").Replace("#60C6FF","#A6B6FF").Replace("#3463FF","#693EE9");
        if(model.Contains("mini"))art=art.Replace("<RotateTransform Angle=\"-11\"/>","<TransformGroup><ScaleTransform ScaleX=\".86\" ScaleY=\".86\"/><RotateTransform Angle=\"-11\"/></TransformGroup>");
        var view=(Viewbox)XamlReader.Parse(art);view.MaxWidth=max;return view;
    }
    void Dashboard(){
        var linked=phone!=null;
        Badge(linked?"Collegato via USB":"Nessun iPhone",linked);
        var actions=Row(B(dark?"Tema chiaro":"Tema scuro",ToggleDark,"gear",false,true));
        if(linked)actions.Children.Insert(0,B("Modello",ModelPicker,"phone",false,true));
        if(Auth.Enabled)Add(actions,B("Blocca",Lock,"lock",false,true));
        var heading=T(linked?"Dispositivo attivo":"Collegamento",16,Ink,true);
        FrameworkElement picker=heading;
        if(phones.Count>1){
            var select=new ComboBox{ItemsSource=phones,SelectedItem=phone,MaxWidth=340,HorizontalAlignment=HorizontalAlignment.Left};
            select.SelectionChanged+=(s,e)=>{if(select.SelectedItem!=null){phone=(Phone)select.SelectedItem;ResetLibrary();lastInfo="";Navigate(7);}};
            picker=select;
        }
        Add(panel,M(Split(picker,actions),0,0,0,9));
        var hero=new Grid{Height=194,ClipToBounds=true};
        var art=PhoneArt(350);Add(hero,art);
        var left=Stack();left.VerticalAlignment=VerticalAlignment.Center;left.HorizontalAlignment=HorizontalAlignment.Left;
        Add(hero,M(left,25,0,0,0));
        Add(left,Row(Icon("phone",Blue,16),M(T(linked?"IPHONE    /    "+phone.Key.Substring(0,6):"TRASFERIMENTO LOCALE",11,Blue,true),6)));
        var device=T(linked?DisplayPhone():"Collega il tuo iPhone",25,Ink,true);
        device.TextWrapping=TextWrapping.NoWrap;device.TextTrimming=TextTrimming.CharacterEllipsis;
        Add(left,M(device,0,5,0,5));
        string stats=linked?String.Join("    ·    ",new[]{phone.IOS==""?"":"iOS "+phone.IOS,phone.Battery==""?"":"Batteria "+phone.Battery,phone.Free<0?"":Store.Size(phone.Free)+" liberi"+(phone.Total>0?" su "+Store.Size(phone.Total):"")}.Where(t=>t!="")):"";
        if(stats=="")stats=linked?"Sblocca il telefono per leggere i contenuti disponibili.":"Usa un cavo dati o avvia una sessione Wi-Fi.";
        Add(left,T(stats,13.5,"#385574"));
        var go=linked?B("Trasferisci tutto",()=>Guided(false),"copy",true):B("Cerca iPhone",async()=>{await Discover(true);if(phone==null)Navigate(0);},"refresh",true);
        Add(left,M(Row(go,M(B(linked?"Scegli file":"Usa Wi-Fi",()=>Navigate(linked?0:1),linked?"list":"wifi"),10)),0,17));
        hero.SizeChanged+=(s,e)=>{art.MaxWidth=Math.Min(350,Math.Max(128,e.NewSize.Width-415));left.MaxWidth=e.NewSize.Width-art.MaxWidth-8;};
        var banner=Box(hero,"#EEF5FF",0,17,"#D8E6FC");
        banner.Background=new LinearGradientBrush(Color("#EEF5FF").Color,Color("#CFE4FF").Color,12);
        banner.SizeChanged+=(s,e)=>banner.Clip=new RectangleGeometry(new Rect(0,0,banner.ActualWidth,banner.ActualHeight),17,17);
        Add(panel,banner);
        var history=preview?new List<Record>():Store.Get<List<Record>>("cronologia.json");
        var copies=history.Where(r=>r.Kind!="Verifica").ToList();
        var cards=new UniformGrid{Columns=3};
        Add(cards,M(CardStat("copy","Dati copiati",Store.Size(copies.Sum(r=>r.Bytes)),Blue,"#EAF1FF"),0,0,6));
        Add(cards,M(CardStat("check","Già presenti",copies.Sum(r=>r.Skipped).ToString("N0"),Mint,"#DFF9EE"),6,0,6));
        Add(cards,M(CardStat("history","Ultima attività",history.Count==0?"—":history[0].When.Substring(0,5)+"  "+history[0].When.Substring(11),"#7B48DA","#F0E7FF"),6));
        Add(panel,M(cards,0,15,0,16));
        if(linked&&File.Exists(Path.Combine(Store.Home,Catalog.Queue(phone)))){
            var pending=Store.Get<Pending>(Catalog.Queue(phone));
            if(pending.Files.Count>0)Add(panel,M(Box(Split(T("Una copia USB è rimasta in sospeso.",14,Ink,true),B("Riprendi",()=>Guided(true),"refresh",true)),White,13),0,0,0,14));
        }
        var info=Stack(Split(T(scanned?"Contenuti USB  ·  "+library.Count.ToString("N0")+" file":"Contenuti sull’iPhone",16,Ink,true),B(scanned?"Aggiorna":"Analizza",()=>{if(!linked)Navigate(0);else Scan();},"search",false,true)));
        if(scanned){
            var bytes=categories.Select(cat=>library.Where(f=>f.Group==cat&&f.Size>0).Sum(f=>f.Size)).ToArray();
            string[] colors={"#357BFB","#9966EA","#F09B3A","#15B798"};
            var bar=new Grid{Height=10};var legend=new WrapPanel();
            for(int i=0;i<4;i++){
                bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(bytes[i],GridUnitType.Star)});
                Add(bar,Box(null,colors[i],0,3,"Transparent"),i);
                var dot=Box(null,colors[i],0,5,"Transparent");dot.Width=dot.Height=9;
                Add(legend,M(Row(dot,M(T(categories[i]+"  "+Store.Size(bytes[i]),12.5,Soft),6)),0,0,20,5));
            }
            Add(info,M(bar,0,12,0,11));Add(info,legend);
            if(issues.Count>0)Add(info,T("Scansione parziale. Controlla l’autorizzazione USB.",13,Red));
        }else Add(info,M(T(connectNote!=""?connectNote:"La scansione mostra quanto spazio occupano foto, video e altri file visibili da Windows.",13.5,Soft),0,6,0,4));
        Add(panel,Box(info,White,17));
        Add(panel,M(Destination(),0,15));
        Add(panel,M(Split(T("App e impostazioni richiedono anche un backup locale.",13,Soft),B("Backup iPhone",()=>Navigate(2),"backup",false,true)),2,10));
    }
    public sealed class LabelConfig{public string Model="";}
    string DisplayPhone(){
        var label=preview?"":Store.Get<LabelConfig>("modello-"+phone.Key+".json").Model;
        if(!String.IsNullOrEmpty(label))return label+"   ·   manuale";
        return String.IsNullOrEmpty(phone.Model)||phone.Model=="iPhone"?phone.Name:DeviceDetails.Pretty(phone.Model);
    }
    void ModelPicker(){
        if(phone==null)return;
        var id=phone.Key;var file="modello-"+id+".json";
        var choices=new[]{"Automatico"}.Concat(DeviceDetails.Models.Values.Distinct()).ToArray();
        var select=new ComboBox{ItemsSource=choices,SelectedIndex=Math.Max(0,Array.IndexOf(choices,Store.Get<LabelConfig>(file).Model))};
        var w=new Window{Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=430,SizeToContent=SizeToContent.Height,Title="Modello iPhone",Background=Color(Paper)};
        var accept=B("Salva",()=>{Store.Set(file,new LabelConfig{Model=select.SelectedIndex==0?"":(string)select.SelectedItem});w.DialogResult=true;},"check",true);
        w.Content=M(Stack(T("Modello del dispositivo",18,Ink,true),M(T("Windows può fornire un nome generico. Puoi indicare il modello mostrato in Impostazioni → Generali → Info. La scelta riguarda solo la visualizzazione.",14,Soft),0,9),M(select,0,15,0,15),accept),22,22,22,22);
        modal=true;try{w.ShowDialog();}finally{modal=false;Navigate(7);}
    }
    void Guided(bool resume){
        guided=true;
        if(phone==null){Navigate(0);return;}
        if(resume){
            var queued=Store.Get<Pending>(Catalog.Queue(phone));
            if(queued.Device!=phone.Key||queued.Files.Count==0||!String.Equals(queued.Destination,Catalog.Target(prefs,phone),StringComparison.OrdinalIgnoreCase)){
                Alert("Per riprendere seleziona di nuovo la destinazione della copia originale.\n"+queued.Destination);return;
            }
        }
        panel.Children.Clear();
        var plan=Stack(T(resume?"Riprendi la copia":"Trasferisci tutto",23,Ink,true),M(T("1   •   Contenuti USB",16,Ink,true),0,21,0,6),
            T("Scansione e copia di foto, video, modifiche e altri file che l’iPhone rende disponibili. Gli originali rimangono sul telefono.",14,Soft));
        var next=Check("Solo nuovi o modificati",resume||prefs.OnlyNew);next.IsEnabled=!resume;Add(plan,M(next,0,14));
        Add(plan,M(T("2   •   Backup di app e impostazioni",16,Ink,true),0,24,0,6));
        bool can=prefs.BackupTool!=""&&phones.Count==1;
        var direct=Check("Esegui poi il backup tramite idevicebackup2",false);direct.IsEnabled=can;
        if(can)Add(plan,M(direct,0,6,0,10));
        Add(plan,T(can?"Il programma esterno usa la cifratura configurata sull’iPhone. Se non è attiva può creare dati in chiaro.":"Al termine della copia apri Dispositivi Apple per creare il backup locale cifrato.",14,Soft));
        Add(plan,M(Hint("Per i contenuti sincronizzati con iCloud e i documenti delle app usa anche File e iCloud. La scansione USB non può includerli tutti.","backup"),0,17));
        var row=Row(B("Indietro",()=>Navigate(7)),M(B(resume?"Riprendi":"Avvia trasferimento",()=>FullTransfer(resume,next.IsChecked==true,direct.IsChecked==true,false),"copy",true),10));
        Add(plan,M(row,0,22));
        Add(panel,Box(plan,White,24));Add(panel,M(Destination(false),0,15));
    }
}
}
