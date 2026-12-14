using System;
using System.IO;
using System.Windows.Media.Animation;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Web.Script.Serialization;
using Forms = System.Windows.Forms;
using System.Globalization;
using System.Reflection;

public class Report {
    public ulong rgba8_bytes;
    public int files, errors, warnings, info;
    public Finding[] issues;
}
public class Finding {
    public string severity { get; set; }
    public string message { get; set; }
    public string file { get; set; }
    public string code { get; set; }
    public int line { get; set; }
    public string Location { get { return file + (line == 0 ? "" : ":" + line); } }
    public string Level { get { return Doctor.Level(Array.IndexOf(Doctor.Keys,severity)+4); } }
    public string Color { get { return Doctor.Colors[Array.IndexOf(Doctor.Keys,severity)]; } }
    public string Description { get { return Doctor.Describe(code,message); } }
}

public class Doctor {
    static readonly string[] Codes={"uk","en","es","de"};
    static readonly string[] Languages={"Українська","English","Español","Deutsch"};
    static readonly string Preference=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GodotDoctor","language.txt");
    static int locale=LoadLanguage();
    static int LoadLanguage() {
        try {
            if(File.Exists(Preference)) {
                int saved=Array.IndexOf(Codes,File.ReadAllText(Preference).Trim());
                if(saved>=0) return saved;
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        if(RegionInfo.CurrentRegion.TwoLetterISORegionName=="UA") return 0;
        int index=Array.IndexOf(Codes,CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        return index<0?1:index;
    }
    void ChooseLanguage() {
        var menu=new ContextMenu{PlacementTarget=Btn("Lang"),Placement=System.Windows.Controls.Primitives.PlacementMode.Top,MinWidth=190};
        for(int i=0;i<Languages.Length;i++){
            int selected=i;
            var option=new MenuItem{Header=Languages[i],IsChecked=locale==i,Padding=new Thickness(8,6,8,6)};
            option.Click+=delegate {
                locale=selected;
                Translate();
                try {
                    Directory.CreateDirectory(Path.GetDirectoryName(Preference));
                    File.WriteAllText(Preference,Codes[locale]);
                } catch(IOException ex){MessageBox.Show(win,ex.Message);} catch(UnauthorizedAccessException ex){MessageBox.Show(win,ex.Message);}
            };
            menu.Items.Add(option);
        }
        menu.IsOpen=true;
    }
    public static string[] Keys = {"all","error","warning","info"};
    public static string[] Colors = {"#5BF1CA","#FF899D","#FFCB75","#9DBBFF"};
    static string T(string ua,string en,string es,string de) {
        switch(locale){case 0:return ua; case 2:return es; case 3:return de; default:return en;}
    }
    static readonly string[][] Labels={
        new[]{"Усі","Помилки","Попередження","Підказки","","Помилка","Попередження","Підказка"},
        new[]{"All","Errors","Warnings","Hints","","Error","Warning","Hint"},
        new[]{"Todos","Errores","Avisos","Sugerencias","","Error","Aviso","Sugerencia"},
        new[]{"Alle","Fehler","Warnungen","Hinweise","","Fehler","Warnung","Hinweis"}
    };
    public static string Level(int n) { return Labels[locale][n]; }
    public static string Describe(string code,string message) {
        if(locale==1) return message;
        switch(code) {
            case "PERF001":return T("Перевірте, чи можна кешувати завантаження в циклі кадру",message,"Considera almacenar el recurso en caché fuera del bucle de fotogramas.","Ressource außerhalb der Frame-Schleife zwischenspeichern.");
            case "USE001":return T("Статичних посилань не виявлено. Перед видаленням перевірте динамічне завантаження.",message,"No hay referencias estáticas. Comprueba la carga dinámica antes de borrar el archivo.","Keine statischen Verweise gefunden. Vor dem Löschen dynamische Ladevorgänge prüfen.");
            case "TEX001":return message.Replace(" exceeds ",T(" перевищує "," exceeds "," supera el límite de "," überschreitet den Grenzwert von "));
            case "TEX002":return T("Не вдалося прочитати розміри зображення",message,"No se pueden leer las dimensiones de la imagen","Bildabmessungen konnten nicht gelesen werden");
            case "SCN002":return T("Вузол без назви",message,"Nodo sin nombre","Knoten ohne Namen");
            case "SCN005":return T("Відсутній кореневий вузол сцени",message,"Falta el nodo raíz de la escena","Wurzelknoten der Szene fehlt");
        }
        string prefix,translation;
        switch(code){
            case "SCN001":prefix="Duplicate node path";translation=T("Повторний шлях вузла",prefix,"Ruta de nodo duplicada","Doppelter Knotenpfad");break;
            case "SCN003":prefix="Duplicate";translation=T("Повторний ідентифікатор",prefix,"Identificador duplicado","Doppelte Kennung");break;
            case "SCN004":prefix="Undeclared";translation=T("Не оголошено",prefix,"Referencia sin declarar","Nicht deklariert");break;
            default:prefix="Unresolved path";translation=T("Не знайдено шлях",prefix,"Ruta no encontrada","Pfad nicht gefunden");break;
        }
        return message.StartsWith(prefix,StringComparison.Ordinal)?translation+message.Substring(prefix.Length):message;
    }
    Window win;
    Report data;
    string html,json,project;
    bool busy;
    int filter;
    TextBox folder,search,size;
    ListBox results;
    string temp = Path.Combine(Path.GetTempPath(),"GodotDoctor-"+Guid.NewGuid().ToString("N"));
    T Get<T>(string name) where T:class { return (T)win.FindName(name); }
    Button Btn(string name) { return Get<Button>(name); }
    void Label(string name,string s) { Get<TextBlock>(name).Text=s; }
    static Brush Paint(string s) { return (Brush)new BrushConverter().ConvertFromString(s); }

    static bool Motion { get { return SystemParameters.ClientAreaAnimation; } }
    static DoubleAnimation Slide(double from,double to,int ms) {
        return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)) {
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
        };
    }
    static void Reveal(UIElement item) {
        if(!Motion) return;
        var shift=new TranslateTransform();
        item.RenderTransform=shift;
        shift.BeginAnimation(TranslateTransform.YProperty,Slide(9,0,245));
        item.BeginAnimation(UIElement.OpacityProperty,Slide(.15,1,220));
    }
    static void Hover(Button b) {
        if(!Motion) return;
        var shift=new TranslateTransform();
        b.RenderTransform=shift;
        b.MouseEnter+=delegate{ shift.BeginAnimation(TranslateTransform.YProperty,Slide(shift.Y,-2,145)); };
        b.MouseLeave+=delegate{ shift.BeginAnimation(TranslateTransform.YProperty,Slide(shift.Y,0,180)); };
    }
    void AnimateBot() {
        if(!Motion) return;
        var bob=new TranslateTransform();
        Get<Canvas>("Bot").RenderTransform=bob;
        var drift=new DoubleAnimation(3,-5,TimeSpan.FromSeconds(1.65)){
            AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
        };
        bob.BeginAnimation(TranslateTransform.YProperty,drift);
        var eyes=new ScaleTransform();
        Get<StackPanel>("Eyes").RenderTransform=eyes;
        var blink=new DoubleAnimationUsingKeyFrames { RepeatBehavior=RepeatBehavior.Forever };
        blink.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.5))));
        blink.KeyFrames.Add(new LinearDoubleKeyFrame(.08,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.58))));
        blink.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(3.69))));
        eyes.BeginAnimation(ScaleTransform.ScaleYProperty,blink);
    }
    public Doctor() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            win=(Window)XamlReader.Load(stream);
        folder=Get<TextBox>("Folder"); search=Get<TextBox>("Search"); size=Get<TextBox>("Size");
        results=Get<ListBox>("Results");
        Btn("Browse").Click+=delegate {
            using (var dlg=new Forms.FolderBrowserDialog()) {
                dlg.Description=T("Виберіть папку з project.godot","Select the folder containing project.godot","Seleccione la carpeta que contiene project.godot","Ordner mit project.godot auswählen");
                dlg.ShowNewFolderButton=false;
                if (Directory.Exists(folder.Text)) dlg.SelectedPath=folder.Text;
                if (dlg.ShowDialog()==Forms.DialogResult.OK) folder.Text=dlg.SelectedPath;
            }
        };
        win.PreviewDragOver+=(s,e)=>{e.Effects=!busy && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        win.PreviewDrop+=(s,e)=>{
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if (!busy && files!=null && files.Length>0) folder.Text=Normalize(files[0]);
            e.Handled=true;
        };
        folder.TextChanged+=delegate { Reset(); };
        size.TextChanged+=delegate { Reset(); };
        Get<CheckBox>("Unused").Click+=delegate { Reset(); };
        Btn("Run").Click+=async delegate { await Run(); };
        Btn("Lang").Click+=delegate { ChooseLanguage(); };
        Btn("Html").Click+=delegate { Save("html",html); };
        Btn("Json").Click+=delegate { Save("json",json); };
        Btn("Copy").Click+=delegate {
            var item=results.SelectedItem as Finding;
            if (item!=null) {
                try { Clipboard.SetText(item.Location+" "+item.code+" "+item.Description); }
                catch(Exception ex) { MessageBox.Show(win,ex.Message); }
            }
        };
        results.SelectionChanged+=delegate { Btn("Copy").IsEnabled=results.SelectedItem!=null; };
        search.TextChanged+=delegate { ShowList(); };
        win.Closing+=(s,e)=>{e.Cancel=busy;};
        foreach(var id in new[]{"Run","Browse","Html","Json","Copy","Lang"}) Hover(Btn(id));
        win.Loaded+=delegate { AnimateBot(); Reveal(Get<Grid>("Root")); };
        Translate();
    }
    void Translate() {
        Btn("Lang").Content=Codes[locale].ToUpperInvariant()+"    "+Languages[locale]+"     ▴";
        Btn("Browse").Content=T("Вибрати папку","Choose folder","Elegir carpeta","Ordner auswählen");
        Btn("Copy").Content=T("Копіювати запис","Copy finding","Copiar resultado","Eintrag kopieren");
        Label("Heading",T("Діагностика проєкту","Project diagnostics","Diagnóstico del proyecto","Projektdiagnose"));
        Label("ProjectLabel",T("Папка проєкту","Project folder","Carpeta del proyecto","Projektordner"));
        Label("Hint",T("Або перетягніть папку чи project.godot у вікно.","Or drop a folder or project.godot here.","O arrastra aquí una carpeta o el archivo project.godot.","Oder Ordner bzw. project.godot hierher ziehen."));
        Label("SizeLabel",T("Макс. сторона текстури","Max texture side","Lado máximo de textura","Maximale Texturkante"));
        Label("UnusedText",T("Шукати ресурси без статичних посилань","Include assets without static references","Incluir recursos sin referencias estáticas","Ressourcen ohne statische Verweise anzeigen"));
        Label("SearchHint",T("Пошук за файлом, кодом або описом","Search files, codes or messages","Buscar por archivo, código o mensaje","Nach Datei, Code oder Meldung suchen"));
        Refresh();
        results.Items.Refresh();
    }
    void Reset() {
        data=null; filter=0; search.Clear(); Refresh();
    }
    void Refresh() {
        var progress=Get<ProgressBar>("Progress");
        progress.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
        progress.IsIndeterminate=busy && Motion;
        Btn("Run").Content=busy?T("Перевіряю…","Scanning…","Analizando…","Prüfung läuft…"):T("▶    Запустити перевірку","▶    Run scan","▶    Iniciar análisis","▶    Prüfung starten");
        Get<StackPanel>("Options").IsEnabled=!busy;
        Btn("Json").IsEnabled=Btn("Html").IsEnabled=data!=null;
        var cards=Get<Panel>("Cards"); cards.Children.Clear();
        for (int i=0;i<4;i++) {
            int idx=i;
            int count=data==null?0:new[]{data.issues.Length,data.errors,data.warnings,data.info}[i];
            var stack=new StackPanel();
            stack.Children.Add(new TextBlock{Text=Level(i),FontSize=13,Foreground=Paint("#C3CFE5")});
            var metrics=new DockPanel {Margin=new Thickness(0,6,0,0)};
            var icon=new TextBlock{Text=new[]{"\uECA5","\uEA39","\uE7BA","\uE946"}[i],
                FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=19,Foreground=Paint(Colors[i]),
                VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(icon,Dock.Right);
            metrics.Children.Add(icon);
            metrics.Children.Add(new TextBlock{Text=data==null?"—":count.ToString("N0"),FontSize=25,Foreground=Paint(Colors[i])});
            stack.Children.Add(metrics);
            var tint=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(new[]{"#17383C","#352337","#332E29","#202E4B"}[i]),
                (Color)ColorConverter.ConvertFromString("#151F33"),35);
            var b=new Button {Content=stack,Background=tint,Margin=new Thickness(4),Padding=new Thickness(12,11,12,10),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,
                BorderThickness=new Thickness(1),BorderBrush=Paint(i==filter?Colors[i]:"#303D57")};
            Hover(b);
            b.Click+=delegate { filter=idx; Refresh(); Reveal(results); };
            cards.Children.Add(b);
        }
        ShowList();
    }
    void ShowList() {
        string q=search.Text.Trim();
        Get<TextBlock>("SearchHint").Visibility=q.Length==0?Visibility.Visible:Visibility.Hidden;
        var rows=data==null?new Finding[0]:data.issues.Where(x=>(filter==0||x.severity==Keys[filter]) &&
            (q.Length==0||(x.Location+" "+x.code+" "+x.Description).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
        results.ItemsSource=rows;
        Get<StackPanel>("Empty").Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
        bool clean=data!=null && data.issues.Length==0;
        Label("EmptyTitle",busy?T("Триває перевірка…","Scanning…","Analizando…","Prüfung läuft…"):data==null?T("Виберіть проєкт Godot","Choose a Godot project","Elige un proyecto de Godot","Godot-Projekt auswählen"):
            clean?T("Проблем не виявлено","No findings","Sin incidencias","Keine Probleme gefunden"):T("Збігів немає","No matching findings","Sin coincidencias","Keine Treffer"));
        Label("EmptyBody",busy?T("Читаю файли проєкту.","Reading project files.","Leyendo archivos del proyecto.","Projektdateien werden gelesen."):data==null?
            T("Вкажіть папку з project.godot та запустіть перевірку.","Select the folder containing project.godot and run a scan.","Elige la carpeta que contiene project.godot e inicia el análisis.","Ordner mit project.godot auswählen und Prüfung starten."):
            clean?T("За вибраними перевірками зауважень немає.","The selected checks passed.","Las comprobaciones seleccionadas no detectaron problemas.","Bei den ausgewählten Prüfungen wurden keine Probleme gefunden."):T("Змініть фільтр або пошуковий запит.","Try another filter or search term.","Cambia el filtro o la búsqueda.","Filter oder Suchbegriff ändern."));
        Label("Status",data==null?T("Локальна перевірка  ·  Лише читання","Local scan  ·  Read only","Análisis local  ·  Solo lectura","Lokale Prüfung  ·  Nur Lesezugriff"):
            Path.GetFileName(project)+"   /   "+data.files.ToString("N0")+T(" файлів   /   показано "," files   /   showing "," archivos   /   visibles: "," Dateien   /   angezeigt: ")+rows.Length+"    ·    RGBA8 ≈ "+(data.rgba8_bytes/1048576.0).ToString("N1")+" MiB");
    }
    static string Normalize(string path) {
        path=path.Trim().Trim('"');
        if (path.Length==0 || path.IndexOf('"')>=0) return "";
        if (path.EndsWith("project.godot",StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            return Path.GetDirectoryName(Path.GetFullPath(path));
        return path;
    }
    async Task Run() {
        if (busy) return;
        try {
            string path=Normalize(folder.Text);
            if (path=="" || !File.Exists(Path.Combine(path,"project.godot")))
                throw new Exception(T("У цій папці немає project.godot.","This folder has no project.godot.","Esta carpeta no contiene project.godot.","Dieser Ordner enthält keine project.godot."));
            int max;
            if (!int.TryParse(size.Text,out max)||max<1) throw new Exception(T("Вкажіть додатне ціле число.","Enter a positive integer.","Introduce un número entero positivo.","Eine positive ganze Zahl eingeben."));
            bool unused=Get<CheckBox>("Unused").IsChecked==true;
            project=Path.GetFullPath(path).TrimEnd('\\','/');
            if(project.EndsWith(":")) project+="\\.";
            busy=true; Reset();
            data=await Task.Run(()=>{ Clean(); return Scan(max,unused); });
        } catch(Exception ex) { MessageBox.Show(win,ex.Message,"Godot Doctor",MessageBoxButton.OK,MessageBoxImage.Warning); }
        finally { busy=false; Refresh(); Reveal(results); Reveal(Get<StackPanel>("Empty")); }
    }
    Report Scan(int max,bool unused) {
        Directory.CreateDirectory(temp);
        string name=Path.Combine(temp,Guid.NewGuid().ToString("N"));
        json=name+".json"; html=name+".html";
        var start=new ProcessStartInfo {
            FileName=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"godot-doctor.exe"),
            Arguments="\""+project+"\" --max-texture "+max+(unused?" --unused":"")+" --json \""+json+"\" --html \""+html+"\"",
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8
        };
        using (var proc=Process.Start(start)) {
            var errors=proc.StandardError.ReadToEndAsync();
            proc.StandardOutput.ReadToEnd(); proc.WaitForExit();
            if (proc.ExitCode!=0 && proc.ExitCode!=1) throw new Exception(errors.Result);
        }
        return new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<Report>(File.ReadAllText(json));
    }
    void Save(string ext,string path) {
        var dlg=new Microsoft.Win32.SaveFileDialog{FileName="godot-report."+ext,Filter=ext.ToUpper()+"|*."+ext};
        if(dlg.ShowDialog(win)==true) {
            try { File.Copy(path,dlg.FileName,false); }
            catch(IOException ex) { MessageBox.Show(win,T("Оберіть нове ім’я файлу. ","Choose a new filename. ","Elige otro nombre de archivo. ","Einen neuen Dateinamen wählen. ")+ex.Message); }
        }
    }
    void Clean() {
        if(!Directory.Exists(temp))return;
        try {
            foreach(string path in Directory.GetFiles(temp)) File.Delete(path);
            Directory.Delete(temp);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    [STAThread]
    public static int Main(string[] args) {
        var app=new Application();
        var ui=new Doctor();
        try {
#if SMOKE
            ui.Test(args);
#else
            if(args.Length>0) ui.folder.Text=Normalize(args[0]);
            app.Run(ui.win);
#endif
            return 0;
        } finally { ui.Clean(); }
    }
#if SMOKE
    void Test(string[] args) {
        locale=args.Length>2?Array.IndexOf(Codes,args[2]):0; if(locale<0) locale=0; Translate();
        if(args.Length>3) {
            Render(args[1]);
            AnimateBot();
            if (Motion) {
                var frame=new System.Windows.Threading.DispatcherFrame();
                var timer=new System.Windows.Threading.DispatcherTimer();
                timer.Interval=TimeSpan.FromMilliseconds(830);
                timer.Tick+=delegate { timer.Stop(); frame.Continue=false; };
                timer.Start();
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                var motion=(TranslateTransform)Get<Canvas>("Bot").RenderTransform;
                Console.WriteLine("Robot Y after 830ms: "+motion.Y);
                if (motion.Y>=3 || motion.Y<=-5) throw new Exception("Motion failed");
            } else Console.WriteLine("Motion disabled by system");
            return;
        }
        project=Path.GetFullPath(args[0]); folder.Text=@"C:\Projects\Doctor Demo";
        Get<CheckBox>("Unused").IsChecked=true;
        data=Scan(4096,true); Refresh();
        Console.WriteLine("files={0} issues={1}",data.files,data.issues.Length);
        if(data.files<1 || !File.Exists(html)) throw new Exception("Missing report");
        search.Text="__no_such_file_9876";
        if(results.Items.Count!=0) throw new Exception("Search failed");
        search.Clear();
        if(results.Items.Count!=data.issues.Length) throw new Exception("Reset failed");
        filter=1; Refresh();
        if(results.Items.Count!=data.errors) throw new Exception("Filter failed");
        filter=0; Refresh();
        int selectedLocale=locale;
        for(int lang=0;lang<4;lang++){
            locale=lang; Translate();
            if(results.Items.Count!=data.issues.Length || Btn("Lang").Content.ToString().IndexOf(Languages[lang],StringComparison.Ordinal)<0)
                throw new Exception("Language switching failed");
        }
        locale=selectedLocale; Translate();
        Console.WriteLine("UI {0}: {1} / {2}",Codes[locale],Get<TextBlock>("Heading").Text,Btn("Run").Content);
        Render(args[1]);
    }
    void Render(string path) {
        var root=Get<Grid>("Root");
        root.Measure(new Size(1100,680)); root.Arrange(new Rect(0,0,1100,680)); root.UpdateLayout();
        var image=new System.Windows.Media.Imaging.RenderTargetBitmap(1100,680,96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using(var output=File.Create(path)) enc.Save(output);
    }
#endif
}
