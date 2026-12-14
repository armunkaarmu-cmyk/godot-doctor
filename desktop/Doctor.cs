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
    public string Level { get { return (Doctor.Uk ? new[]{"","Помилка","Попередження","Підказка"} : new[]{"","Error","Warning","Hint"})[Array.IndexOf(Doctor.Keys,severity)]; } }
    public string Color { get { return Doctor.Colors[Array.IndexOf(Doctor.Keys,severity)]; } }
    public string Description {
        get {
            if (!Doctor.Uk) return message;
            if (code == "USE001") return "Статичних посилань не виявлено. Перед видаленням перевірте динамічне завантаження.";
            return message.Replace("Unresolved path", "Не знайдено шлях").Replace("Duplicate node path","Повторний шлях вузла")
              .Replace("Missing scene root","Відсутній кореневий вузол сцени").Replace("Node has no name","Вузол без назви")
              .Replace("Cannot read image dimensions","Не вдалося прочитати розміри зображення").Replace("exceeds","перевищує")
              .Replace("Undeclared","Не оголошено").Replace("Duplicate","Повторний");
        }
    }
}

public class Doctor {
    public static bool Uk = RegionInfo.CurrentRegion.TwoLetterISORegionName == "UA" || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "uk";
    public static string[] Keys = {"all","error","warning","info"};
    public static string[] Colors = {"#5BF1CA","#FF899D","#FFCB75","#9DBBFF"};
    static string T(string ua,string en) { return Uk ? ua : en; }
    public static string Level(int n) {
        return (Uk ? new[]{"Усі","Помилки","Попередження","Підказки"} : new[]{"All","Errors","Warnings","Hints"})[n];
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
                dlg.Description=T("Виберіть папку з project.godot","Select the folder containing project.godot");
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
        Btn("Lang").Click+=delegate { Uk=!Uk; Translate(); };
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
        Btn("Lang").Content=Uk?"EN   English":"UA   Українська";
        Btn("Browse").Content=T("Вибрати папку","Choose folder");
        Btn("Copy").Content=T("Копіювати запис","Copy finding");
        Label("Heading",T("Діагностика проєкту","Project diagnostics"));
        Label("ProjectLabel",T("Папка проєкту","Project folder"));
        Label("Hint",T("Або перетягніть папку чи project.godot у вікно.","Or drop a folder or project.godot here."));
        Label("SizeLabel",T("Макс. сторона текстури","Max texture side"));
        Label("UnusedText",T("Шукати ресурси без статичних посилань","Include assets without static references"));
        Label("SearchHint",T("Пошук за файлом, кодом або описом","Search files, codes or messages"));
        Refresh();
    }
    void Reset() {
        data=null; filter=0; search.Clear(); Refresh();
    }
    void Refresh() {
        var progress=Get<ProgressBar>("Progress");
        progress.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
        progress.IsIndeterminate=busy && Motion;
        Btn("Run").Content=busy?T("Перевіряю…","Scanning…"):T("▶    Запустити перевірку","▶    Run scan");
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
        Label("EmptyTitle",busy?T("Триває перевірка…","Scanning…"):data==null?T("Виберіть проєкт Godot","Choose a Godot project"):
            clean?T("Проблем не виявлено","No findings"):T("Збігів немає","No matching findings"));
        Label("EmptyBody",busy?T("Читаю файли проєкту.","Reading project files."):data==null?
            T("Вкажіть папку з project.godot та запустіть перевірку.","Select the folder containing project.godot and run a scan."):
            clean?T("За вибраними перевірками зауважень немає.","The selected checks passed."):T("Змініть фільтр або пошуковий запит.","Try another filter or search term."));
        Label("Status",data==null?T("Локальна перевірка  ·  Лише читання","Local scan  ·  Read only"):
            Path.GetFileName(project)+"   /   "+data.files.ToString("N0")+T(" файлів   /   показано "," files   /   showing ")+rows.Length);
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
                throw new Exception(T("У цій папці немає project.godot.","This folder has no project.godot."));
            int max;
            if (!int.TryParse(size.Text,out max)||max<1) throw new Exception(T("Вкажіть додатне ціле число.","Enter a positive integer."));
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
            catch(IOException ex) { MessageBox.Show(win,T("Оберіть нове ім’я файлу. ","Choose a new filename. ")+ex.Message); }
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
        Uk=true; Translate();
        if(args.Length>2) {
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
