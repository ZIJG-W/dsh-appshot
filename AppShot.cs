using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Markup;
using System.Reflection;

using Image = System.Drawing.Image;
using WpfImage = System.Windows.Controls.Image;
using Path = System.IO.Path;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class AppShot {
    delegate bool Visit(IntPtr h, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit, IntPtr arg);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s,int size);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    struct Rect { public int L,T,R,B; }
    static string Title(IntPtr h) {
        var s = new StringBuilder(512); GetWindowText(h,s,s.Capacity); return s.ToString();
    }
    class Item {
        public IntPtr H;
        public int Pid;
        public string Label {get; private set;}
        public string App {get; private set;}
        public string Caption {get; private set;}
        public BitmapSource Logo {get; private set;}
        public Item(IntPtr h) {
            H=h; GetWindowThreadProcessId(h,out Pid);
            using(var process=Process.GetProcessById(Pid)){
                App=process.ProcessName;
                Caption=Title(h);
                Label=App+"  ·  "+Caption;
                try {
                    var path=process.MainModule.FileName;
                    if(Path.IsPathRooted(path) && !path.StartsWith(@"\\") && new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed)
                        using(var icon=Icon.ExtractAssociatedIcon(path)){
                            if(icon!=null) Logo=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                        }
                } catch(Exception) { /* Restricted processes keep the window glyph. */ }
            }
        }
        public override string ToString(){return Label;}
        public void Check(){
            int p; GetWindowThreadProcessId(H,out p);
            if(p!=Pid || !IsWindowVisible(H) || IsIconic(H)) throw new Exception("窗口已关闭或最小化，请还原后刷新。");
        }
    }
    static Bitmap CaptureBitmap(Item item){
        item.Check();
        Rect r;
        if(!GetWindowRect(item.H,out r)) throw new Exception("无法读取窗口尺寸");
        int w=r.R-r.L,h=r.B-r.T;
        if(w<2 || h<2 || (long)w*h>34000000) throw new Exception("请调整窗口尺寸后重试");
        using(var b=new Bitmap(w,h,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(b)){
                var dc=g.GetHdc();
                try { if(!PrintWindow(item.H,dc,2)) throw new Exception("应用不支持窗口截图"); }
                finally {g.ReleaseHdc(dc);}
            }
            double factor=Math.Min(1.0,2200.0/Math.Max(w,h));
            return new Bitmap(b,Math.Max(1,(int)(w*factor)),Math.Max(1,(int)(h*factor)));
        }
    }
    class Reader {
        readonly Stopwatch timer=Stopwatch.StartNew();
        readonly StringBuilder output=new StringBuilder();
        readonly TreeWalker walker=TreeWalker.ControlViewWalker;
        int count;
        bool Full { get { return count>=350 || output.Length>=12000 || timer.ElapsedMilliseconds>4200; } }
        void Walk(AutomationElement a,int level){
            if(level>20 || Full || a==null) return;
            count++;
            try {
                var c=a.Current;
                if(c.IsPassword) return;
                string name=c.Name ?? "";
                if(name.Length>200) name=name.Substring(0,200)+"…";
                if(name.Length>0 || c.ControlType!=ControlType.Pane)
                    output.Append(' ',level*2).Append(c.LocalizedControlType).Append(" ").AppendLine(name.Replace('\n',' ').Replace('\r',' '));
                for(var child=walker.GetFirstChild(a); child!=null && !Full; child=walker.GetNextSibling(child))
                    Walk(child,level+1);
            } catch(ElementNotAvailableException) {} catch(InvalidOperationException) {} catch(COMException) {}
        }
        public string Read(Item item){
            item.Check();
            output.AppendLine(item.Label);
            Walk(AutomationElement.FromHandle(item.H),0);
            if(Full) output.AppendLine("…（已截断）");
            return output.ToString();
        }
    }
    static void Output(Image img,string content){
        string png=null;
        if(img!=null) using(var stream=new MemoryStream()){
            img.Save(stream,ImageFormat.Png); png=Convert.ToBase64String(stream.ToArray());
        }
        var json=new JavaScriptSerializer { MaxJsonLength=24000000 }.Serialize(new {png=png,tree=content});
        using(var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false))) writer.Write(json);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    static void DarkTitle(Window w){
        int on=1;
        DwmSetWindowAttribute(new WindowInteropHelper(w).Handle,20,ref on,4);
    }
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    static BitmapSource Source(Bitmap b){
        var h=b.GetHbitmap();
        try {return Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
        finally {DeleteObject(h);}
    }
    readonly Window win;
    readonly ComboBox list;
    readonly Button preview,refresh,add,zoom;
    readonly CheckBox picture,words;
    readonly WpfImage image;
    readonly TextBox tree;
    readonly TextBlock status;
    Bitmap captured;
    bool busy,attempted;
    string error="";
    T Get<T>(string id) where T:class {return (T)win.FindName(id);}
    void ClearPreview(){
        image.Source=null;
        if(captured!=null) captured.Dispose();
        captured=null; attempted=false; error=""; tree.Clear(); Update();
    }
    void Update(){
        bool pic=picture.IsChecked==true, txt=words.IsChecked==true;
        bool show=pic && captured!=null;
        bool hasText=!String.IsNullOrWhiteSpace(tree.Text);
        list.IsEnabled=refresh.IsEnabled=picture.IsEnabled=words.IsEnabled=!busy;
        preview.IsEnabled=!busy && (pic || txt) && list.SelectedItem!=null;
        add.IsEnabled=!busy && (show || (txt && hasText));
        image.Visibility=zoom.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("Empty").Visibility=show?Visibility.Collapsed:Visibility.Visible;
        tree.Visibility=txt && attempted?Visibility.Visible:Visibility.Collapsed;
        tree.IsReadOnly=busy;
        var hint=Get<TextBlock>("Placeholder");
        hint.Visibility=txt && tree.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
        hint.Text=!txt?"已关闭文字提取":busy?"正在读取界面文字…":attempted?"没有可用文字，可在这里输入补充说明。":"生成预览后，可在这里编辑窗口中的文字和控件名称。";
        Get<TextBlock>("Count").Text=!txt?"":!attempted?"可编辑":tree.Text.Trim().Length+" 字";
        Get<TextBlock>("Size").Text=show?captured.Width+" × "+captured.Height:"";
        Get<TextBlock>("PreviewLabel").Text=busy?"正在生成":attempted?"重新预览":"生成预览";
        Get<TextBlock>("EmptyTitle").Text=!pic?"已关闭截图":busy?"正在截取窗口":attempted?"暂无截图":"预览所选窗口";
        Get<TextBlock>("EmptyTip").Text=!pic?"勾选「窗口截图」即可启用":busy?"请稍候":attempted?"点击「重新预览」再试一次":"选择上方的窗口，点击「生成预览」";
        status.Text=busy?"正在读取所选窗口…":list.SelectedItem==null?"请还原目标窗口，再刷新列表。":
          !pic && !txt?"请至少勾选一种内容。":error!=""?error:
          attempted?"请检查敏感信息。只有勾选的内容会加入草稿。":"快照仅加入对话草稿，由你决定何时发送。";
    }
    void Reload(){
        var old=list.SelectedItem as Item;
        list.Items.Clear();
        int self=Process.GetCurrentProcess().Id;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            int hidden;
            if(IsWindowVisible(h) && !IsIconic(h) && Title(h).Length>0 &&
                (DwmGetWindowAttribute(h,14,out hidden,4)!=0 || hidden==0)){
                try {
                    var item=new Item(h);
                    if(item.Pid!=self && item.Caption!="Program Manager"){
                        list.Items.Add(item);
                        if(old!=null && old.H==h && old.Pid==item.Pid) list.SelectedItem=item;
                    }
                }catch(ArgumentException){}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
            }
            return true;
        },IntPtr.Zero);
        if(list.SelectedIndex<0 && list.Items.Count>0) list.SelectedIndex=0;
        Update();
    }
    async void Preview(){
        var target=list.SelectedItem as Item;
        if(!preview.IsEnabled || target==null) return;
        busy=true;
        ClearPreview();
        if(picture.IsChecked==true) try {
            var capture=Task.Run(()=>CaptureBitmap(target));
            if(await Task.WhenAny(capture,Task.Delay(5000))!=capture){
                capture.GetAwaiter().OnCompleted(delegate{if(capture.Status==TaskStatus.RanToCompletion) capture.Result.Dispose();});
                throw new Exception("截图超时");
            }
            captured=await capture;
            image.Source=Source(captured);
            Update();
        } catch(Exception e){
            if(captured!=null) captured.Dispose();
            captured=null;
            error=e.Message+"  ";
        }
        if(words.IsChecked==true) try {
            var read=Task.Run(()=>new Reader().Read(target));
            if(await Task.WhenAny(read,Task.Delay(6000))!=read) throw new Exception();
            tree.Text=await read;
        } catch(Exception){error+="无法读取界面文字。";}
        attempted=true; busy=false; Update();
    }
    void Enlarge(){
        if(image.Source==null) return;
        var enlarged=new WpfImage{Source=image.Source,Stretch=System.Windows.Media.Stretch.Uniform,Margin=new Thickness(12)};
        var dialog=new Window{Title="截图预览    ·    点击切换原始尺寸    ·    Esc 返回",Owner=win,
            Background=win.Background,WindowState=WindowState.Maximized,ShowInTaskbar=false};
        var scroll=new ScrollViewer{Content=enlarged,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        dialog.Content=scroll;
        dialog.SourceInitialized+=delegate{DarkTitle(dialog);};
        dialog.KeyDown+=(s,e)=>{if(e.Key==Key.Escape) dialog.Close();};
        enlarged.Cursor=Cursors.Hand;
        enlarged.MouseLeftButtonDown+=delegate{
            bool full=Double.IsNaN(enlarged.Width);
            enlarged.Width=full?captured.Width:Double.NaN;
            scroll.HorizontalScrollBarVisibility=scroll.VerticalScrollBarVisibility=full?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
            dialog.Title=full?"截图预览    ·    点击适应窗口    ·    Esc 返回":"截图预览    ·    点击切换原始尺寸    ·    Esc 返回";
        };
        dialog.ShowDialog();
    }
    AppShot(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Picker.xaml"))
            win=(Window)XamlReader.Load(stream);
        var area=SystemParameters.WorkArea;
        win.Width=Math.Min(win.Width,area.Width-20); win.Height=Math.Min(win.Height,area.Height-20);
        list=Get<ComboBox>("Windows"); refresh=Get<Button>("Refresh"); preview=Get<Button>("Preview");
        add=Get<Button>("Add"); zoom=Get<Button>("Zoom");
        picture=Get<CheckBox>("Picture"); words=Get<CheckBox>("Words");
        image=Get<WpfImage>("Shot"); tree=Get<TextBox>("Tree"); status=Get<TextBlock>("Status");
        list.SelectionChanged+=delegate{ClearPreview();};
        refresh.Click+=delegate{Reload();}; preview.Click+=delegate{Preview();};
        picture.Click+=delegate{Update();}; words.Click+=delegate{Update();};
        tree.TextChanged+=delegate{Update();};
        zoom.Click+=delegate{Enlarge();};image.MouseLeftButtonDown+=delegate{Enlarge();};
        Get<Button>("Cancel").Click+=delegate{win.Close();};
        add.Click+=delegate{
            if(!add.IsEnabled) return;
            Output(picture.IsChecked==true?captured:null,words.IsChecked==true?tree.Text.Trim():"");
            win.Close();
        };
        win.SourceInitialized+=delegate{DarkTitle(win);};
        win.Loaded+=delegate{Reload();win.Activate();};
        win.Closed+=delegate{if(captured!=null) captured.Dispose();};
        win.KeyDown+=(s,e)=>{if(e.Key==Key.Escape && !list.IsDropDownOpen) win.Close();};
    }
    [STAThread] static void Main(){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        var app=new Application();
        app.Run(new AppShot().win);
    }
}
