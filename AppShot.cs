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
using System.Collections.Generic;
using System.Linq;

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
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int command);
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement placement);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder buffer,int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    const int ShowNoActivate=4, MinimizeNoActivate=7;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s,int size);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    struct Rect { public int L,T,R,B; }
    struct LastInput { public uint Size,Tick; }
    static uint InputTick(){
        var info=new LastInput{Size=(uint)Marshal.SizeOf(typeof(LastInput))};
        return GetLastInputInfo(ref info)?info.Tick:0;
    }
    struct Placement {
        public int Length,Flags,ShowCommand,MinX,MinY,MaxX,MaxY;
        public Rect Normal;
    }
    static bool Cloaked(IntPtr h){
        int value;
        return DwmGetWindowAttribute(h,14,out value,4)==0 && value!=0;
    }
    static bool WindowBounds(IntPtr h,out Rect bounds){
        // Minimized windows have a tiny off-screen taskbar rectangle.
        if(!IsIconic(h)) return GetWindowRect(h,out bounds) && Usable(bounds);
        var placement=new Placement{Length=Marshal.SizeOf(typeof(Placement))};
        bool ok=GetWindowPlacement(h,ref placement);
        bounds=placement.Normal;
        return ok && Usable(bounds);
    }
    static string WindowClass(IntPtr h){
        var buffer=new StringBuilder(256);
        GetClassName(h,buffer,buffer.Capacity);
        return buffer.ToString();
    }
    static bool Usable(Rect r){
        return r.R-r.L>=120 && r.B-r.T>=80;
    }
    static string Title(IntPtr h) {
        var s = new StringBuilder(512); GetWindowText(h,s,s.Capacity); return s.ToString();
    }
    class Item {
        public IntPtr H;
        public int Pid;
        readonly uint thread;
        readonly string className;
        public bool Minimized {get; private set;}
        public bool Unique {get;set;}
        public string Label {get; private set;}
        public string App {get; private set;}
        public string Caption {get; private set;}
        public string Dimensions {get; private set;}
        public long Area {get; private set;}
        public BitmapSource Logo {get; private set;}
        public Item(IntPtr h,Rect rect) {
            H=h; thread=GetWindowThreadProcessId(h,out Pid);
            className=WindowClass(h);
            Minimized=IsIconic(h);
            int width=rect.R-rect.L,height=rect.B-rect.T;
            Dimensions=Minimized?"已最小化":width+" × "+height;
            Area=(long)width*height;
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
        bool SameWindow(IntPtr handle){
            int pid;
            return thread!=0 && GetWindowThreadProcessId(handle,out pid)==thread &&
                pid==Pid && WindowClass(handle)==className;
        }
        public bool Available(){
            return SameWindow(H) && IsWindowVisible(H) && !Cloaked(H);
        }
        public void Resolve(){
            if(!SameWindow(H)){
                // Only follow a recreated window when its identity is unambiguous.
                var candidates=new List<IntPtr>();
                if(Unique && className.Length>0) EnumWindows(delegate(IntPtr h,IntPtr unused){
                    Rect bounds;
                    if(SameWindow(h) && IsWindowVisible(h) && !Cloaked(h) &&
                       WindowBounds(h,out bounds) && Title(h)==Caption) candidates.Add(h);
                    return true;
                },IntPtr.Zero);
                if(candidates.Count!=1) throw new Exception("原窗口已关闭或发生变化，请刷新列表并重新选择。");
                H=candidates[0];
            }
            if(!Available()) throw new Exception("窗口已隐藏，请从托盘打开或切回对应桌面。");
        }
        public void Check(){
            if(!Available()) throw new Exception("窗口已关闭或隐藏，请重新选择。");
            if(IsIconic(H)) throw new Exception("窗口仍处于最小化状态，请重试。");
            Rect r;
            if(!GetWindowRect(H,out r) || !Usable(r)) throw new Exception("窗口已缩小，请刷新列表或使用框选区域。");
        }
    }
    static Bitmap CaptureOnce(Item item){
        item.Check();
        Rect r;
        if(!GetWindowRect(item.H,out r)) throw new Exception("无法读取窗口尺寸");
        int w=r.R-r.L,h=r.B-r.T;
        if(!Usable(r) || (long)w*h>34000000) throw new Exception("请调整窗口尺寸或使用框选区域");
        using(var b=new Bitmap(w,h,PixelFormat.Format24bppRgb)){
            using(var g=Graphics.FromImage(b)){
                var dc=g.GetHdc();
                try { if(!PrintWindow(item.H,dc,2)) throw new Exception("应用不支持窗口截图"); }
                finally {g.ReleaseHdc(dc);}
            }
            item.Check();
            double factor=Math.Min(1.0,2200.0/Math.Max(w,h));
            return new Bitmap(b,Math.Max(1,(int)(w*factor)),Math.Max(1,(int)(h*factor)));
        }
    }
    static bool Blank(Bitmap b){
        var center=b.GetPixel(b.Width/2,b.Height/2);
        if(center.R!=center.G || center.G!=center.B) return false;
        int first=center.ToArgb();
        for(int y=2;y<b.Height;y+=Math.Max(1,b.Height/48))
            for(int x=2;x<b.Width;x+=Math.Max(1,b.Width/64))
                if(b.GetPixel(x,y).ToArgb()!=first) return false;
        return true;
    }
    static Bitmap CaptureBitmap(Item target){
        // Chromium may need a few compositor frames after becoming visible.
        for(int attempt=0;attempt<3;attempt++){
            if(attempt>0){ System.Threading.Thread.Sleep(180*attempt); DwmFlush(); }
            var frame=CaptureOnce(target);
            if(!Blank(frame)) return frame;
            frame.Dispose();
        }
        throw new Exception("窗口未返回有效画面。请显示目标内容后使用「框选区域」。");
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
    readonly Button preview,refresh,add,zoom,selectArea;
    readonly CheckBox picture,words;
    readonly WpfImage image;
    readonly TextBox tree;
    readonly TextBlock status;
    Bitmap captured;
    bool busy,attempted,region;
    bool windowImage=true,windowText=true;
    string error="";
    T Get<T>(string id) where T:class {return (T)win.FindName(id);}
    void ClearPreview(){
        if(region){
            picture.IsChecked=windowImage;
            words.IsChecked=windowText;
        }
        image.Source=null;
        if(captured!=null) captured.Dispose();
        captured=null; attempted=false; region=false; error=""; tree.Clear(); Update();
    }
    void Update(){
        bool pic=picture.IsChecked==true, txt=words.IsChecked==true;
        bool show=pic && captured!=null;
        bool hasText=!String.IsNullOrWhiteSpace(tree.Text);
        list.IsEnabled=refresh.IsEnabled=picture.IsEnabled=words.IsEnabled=selectArea.IsEnabled=!busy;
        picture.Content=region?"区域截图":"窗口截图";
        words.Content=region?"补充说明":"界面文字";
        preview.IsEnabled=!busy && (region || pic || txt) && list.SelectedItem!=null;
        add.IsEnabled=!busy && (show || (txt && hasText));
        image.Visibility=zoom.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("Empty").Visibility=show?Visibility.Collapsed:Visibility.Visible;
        tree.Visibility=txt && attempted?Visibility.Visible:Visibility.Collapsed;
        tree.IsReadOnly=busy;
        var hint=Get<TextBlock>("Placeholder");
        hint.Visibility=txt && tree.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
        hint.Text=region?(txt?"输入说明，例如「请提取图片中的代码，保留缩进」。":"只会添加框选的图片。勾选「补充说明」可输入文字。"):
          !txt?"已关闭文字提取":busy?"正在读取界面文字…":attempted?"没有可用文字，可在这里输入补充说明。":"生成预览后，可在这里编辑窗口中的文字和控件名称。";
        Get<TextBlock>("Count").Text=!txt?"":!attempted?"可编辑":tree.Text.Trim().Length+" 字";
        Get<TextBlock>("Size").Text=show?captured.Width+" × "+captured.Height:"";
        Get<TextBlock>("PreviewLabel").Text=busy?"正在生成":region?"截取窗口":attempted?"重新预览":"生成预览";
        Get<TextBlock>("EmptyTitle").Text=!pic?"已关闭截图":busy?"正在截取窗口":attempted?"暂无截图":"预览所选窗口";
        Get<TextBlock>("EmptyTip").Text=!pic?"勾选「窗口截图」即可启用":busy?"请稍候":attempted?"点击「重新预览」再试一次":"选择上方的窗口，点击「生成预览」";
        status.Text=busy?"正在读取所选窗口…":error!=""?error:
          !pic && !txt?"请至少勾选一种内容。":
          region?"框选结果来自屏幕可见区域，请检查后再加入草稿。":
          list.SelectedItem==null?"请刷新窗口列表，或直接框选区域。":
          !attempted && IsIconic(((Item)list.SelectedItem).H)?"生成预览时将临时还原所选窗口，完成后恢复最小化。":
          "共享画面、视频或代码片段可用「框选区域」截取。";
    }
    void Reload(){
        var old=list.SelectedItem as Item;
        list.Items.Clear();
        int self=Process.GetCurrentProcess().Id;
        var windows=new List<Item>();
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            Rect bounds;
            if(IsWindowVisible(h) && !Cloaked(h) && WindowBounds(h,out bounds) && Title(h).Length>0){
                try {
                    var item=new Item(h,bounds);
                    if(item.Pid!=self && item.Caption!="Program Manager") windows.Add(item);
                }catch(ArgumentException){}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
            }
            return true;
        },IntPtr.Zero);
        // Preserve foreground application order while putting larger windows first within each app.
        foreach(var group in windows.OrderBy(item=>item.Minimized).GroupBy(item=>new {item.Minimized,item.App})){
            foreach(var item in group.OrderByDescending(w=>w.Area)){
                item.Unique=windows.Count(other=>other.Pid==item.Pid && other.Caption==item.Caption)==1;
                list.Items.Add(item);
                if(old!=null && old.H==item.H && old.Pid==item.Pid) list.SelectedItem=item;
            }
        }
        if(list.SelectedIndex<0 && list.Items.Count>0) list.SelectedIndex=0;
        Update();
    }
    async void SelectRegion(){
        if(busy) return;
        busy=true; Update();
        win.Hide();
        try {
            await Task.Delay(220);
            using(var crop=RegionPicker.Pick()){
                if(crop==null) return;
                // Bound the PNG payload while preserving native resolution for ordinary code selections.
                double scale=Math.Min(1,Math.Sqrt(5000000.0/crop.Width/crop.Height));
                var selected=scale==1?(Bitmap)crop.Clone():new Bitmap(crop,(int)(crop.Width*scale),(int)(crop.Height*scale));
                BitmapSource source;
                try {source=Source(selected);} catch {selected.Dispose();throw;}
                if(!region){
                    windowImage=picture.IsChecked==true;
                    windowText=words.IsChecked==true;
                    if(!windowImage && !windowText) windowImage=true;
                }
                ClearPreview();
                captured=selected; image.Source=source; region=true; attempted=true;
                picture.IsChecked=true; words.IsChecked=false;
            }
        } catch(Exception){
            error="框选失败，请确认屏幕可见后重试。";
        } finally {
            busy=false; Update(); win.Show(); win.Activate();
        }
    }
    Item temporarilyRestored;
    uint inputBeforeRestore;
    bool closed;
    void RestoreState(){
        var target=temporarilyRestored;
        temporarilyRestored=null;
        if(target==null || !target.Available() || IsIconic(target.H)) return;
        // Some applications take focus even when restored without activation.
        // Leave the window up if the user has interacted with it in the meantime.
        if(GetForegroundWindow()==target.H && InputTick()!=inputBeforeRestore) return;
        ShowWindowAsync(target.H,MinimizeNoActivate);
    }
    async Task Prepare(Item target){
        target.Resolve();
        if(IsIconic(target.H)){
            status.Text="正在临时还原窗口，预览后将恢复最小化…";
            inputBeforeRestore=InputTick();
            if(!ShowWindowAsync(target.H,ShowNoActivate))
                throw new Exception("无法临时还原此窗口，请手动还原后重试。");
            temporarilyRestored=target;
            for(int n=0;n<25 && !closed;n++){
                await Task.Delay(60);
                Rect rect;
                if(target.Available() && !IsIconic(target.H) && GetWindowRect(target.H,out rect) && Usable(rect)) break;
            }
            if(closed) return;
            await Task.Delay(260);
            DwmFlush();
        }
        target.Check();
    }
    async Task<string> ReadText(Item target){
        var read=Task.Run(()=>new Reader().Read(target));
        if(await Task.WhenAny(read,Task.Delay(6000))!=read) throw new TimeoutException();
        return await read;
    }
    async Task ReadImage(Item target){
        var capture=Task.Run(()=>CaptureBitmap(target));
        if(await Task.WhenAny(capture,Task.Delay(5000))!=capture){
            capture.GetAwaiter().OnCompleted(delegate{if(capture.Status==TaskStatus.RanToCompletion) capture.Result.Dispose();});
            throw new Exception("截图超时，请重试。");
        }
        var result=await capture;
        if(closed){result.Dispose();return;}
        try {image.Source=Source(result);}
        catch {result.Dispose();throw;}
        captured=result;
        Update();
    }
    async void Preview(){
        var target=list.SelectedItem as Item;
        if(!preview.IsEnabled || target==null) return;
        busy=true; ClearPreview();
        try {
            await Prepare(target);
            if(closed) return;
            var textTask=words.IsChecked==true?ReadText(target):null;
            if(picture.IsChecked==true) try {await ReadImage(target);}
            catch(Exception e){error=e.Message+"  ";}
            if(textTask!=null) try {
                string text=await textTask;
                if(!closed) tree.Text=text;
            } catch(Exception){error+="无法读取界面文字。";}
        } catch(Exception e){error=e.Message;}
        finally {
            RestoreState();
            attempted=true; busy=false;
            if(!closed) Update();
        }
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
        selectArea=Get<Button>("SelectArea");
        selectArea.Click+=delegate{SelectRegion();};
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
        win.ContentRendered+=OnFirstRender;
        win.Closed+=delegate{closed=true; RestoreState(); if(captured!=null) captured.Dispose();};
        win.KeyDown+=(s,e)=>{if(e.Key==Key.Escape && !list.IsDropDownOpen) win.Close();};
    }
    void OnFirstRender(object sender,EventArgs args){
        win.ContentRendered-=OnFirstRender;
        Reload(); win.Activate();
    }
    [STAThread] static void Main(){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        var app=new Application();
        app.Run(new AppShot().win);
    }
}
