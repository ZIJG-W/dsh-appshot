using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

class AppShot : Form {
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
        public string Label;
        public Item(IntPtr h) {
            H=h; GetWindowThreadProcessId(h,out Pid);
            Label=Process.GetProcessById(Pid).ProcessName+"  ·  "+Title(h);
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
    readonly ComboBox list=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Dock=DockStyle.Fill,DropDownWidth=840 };
    readonly Button refresh=new Button {Text="刷新",Dock=DockStyle.Fill};
    readonly Button preview=new Button {Text="生成预览",Dock=DockStyle.Fill};
    readonly Button add=new Button {Text="加入草稿",Width=120,Height=36,Enabled=false,BackColor=Color.FromArgb(28,92,185),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
    readonly CheckBox picture=new CheckBox {Text="窗口截图",Checked=true,AutoSize=true};
    readonly CheckBox text=new CheckBox {Text="界面文字",Checked=true,AutoSize=true};
    readonly PictureBox image=new PictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(230,234,241)};
    readonly TextBox tree=new TextBox {Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=15000};
    readonly Label status=new Label {Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    void ClearPreview(){
        if(image.Image!=null) image.Image.Dispose();
        image.Image=null; tree.Clear(); add.Enabled=false;
        status.Text="选择未最小化的窗口，点击「生成预览」。";
    }
    void Reload(){
        ClearPreview(); list.Items.Clear();
        int self=Process.GetCurrentProcess().Id;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            int hidden;
            if(IsWindowVisible(h) && !IsIconic(h) && Title(h).Length>0 &&
                (DwmGetWindowAttribute(h,14,out hidden,4)!=0 || hidden==0)){
                try { var item=new Item(h); if(item.Pid!=self && Title(h)!="Program Manager") list.Items.Add(item); }
                catch(ArgumentException){} catch(System.ComponentModel.Win32Exception){}
            }
            return true;
        },IntPtr.Zero);
        if(list.Items.Count>0) list.SelectedIndex=0;
    }
    async void Preview(){
        ClearPreview();
        var target=list.SelectedItem as Item;
        if(target==null || (!picture.Checked && !text.Checked)){status.Text="请选择窗口和至少一种内容。";return;}
        list.Enabled=refresh.Enabled=preview.Enabled=picture.Enabled=text.Enabled=false;
        status.Text="正在读取所选窗口…";
        string errors="";
        if(picture.Checked) try {
            var capture=Task.Run(()=>CaptureBitmap(target));
            if(await Task.WhenAny(capture,Task.Delay(5000))!=capture) throw new Exception("截图超时");
            image.Image=await capture;
        } catch(Exception e){ errors+=e.Message+"  "; }
        if(text.Checked) try {
            var read=Task.Run(()=>new Reader().Read(target));
            if(await Task.WhenAny(read,Task.Delay(6000))!=read) throw new Exception();
            tree.Text=await read;
        } catch(Exception){errors+="无法读取界面文字。";}
        list.Enabled=refresh.Enabled=preview.Enabled=picture.Enabled=text.Enabled=true;
        add.Enabled=image.Image!=null || tree.TextLength>0;
        status.Text=errors.Length>0?errors:"请检查敏感信息。右侧文字可编辑，黑屏时可取消勾选截图。";
    }
    static void Output(Image img,string content){
        string png=null;
        if(img!=null) using(var stream=new MemoryStream()){
            img.Save(stream,ImageFormat.Png); png=Convert.ToBase64String(stream.ToArray());
        }
        var json=new JavaScriptSerializer { MaxJsonLength=24000000 }.Serialize(new {png=png,tree=content});
        using(var writer=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false))) writer.Write(json);
    }
    AppShot(){
        Text="应用快照  ·  DeepSeek Harness"; Font=new Font("Microsoft YaHei UI",10);
        StartPosition=FormStartPosition.CenterScreen; ClientSize=new Size(960,610); MinimumSize=new Size(680,440);
        BackColor=Color.White; Padding=new Padding(16);
        var grid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=4};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,118));
        foreach(int h in new[]{42,42,0,54}) grid.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
        grid.Controls.Add(list,0,0);grid.Controls.Add(refresh,1,0);grid.Controls.Add(preview,2,0);
        var options=new FlowLayoutPanel {Dock=DockStyle.Fill};
        options.Controls.AddRange(new Control[]{picture,text});grid.Controls.Add(options,0,1);
        var split=new SplitContainer {Dock=DockStyle.Fill,Width=900,SplitterDistance=560,SplitterWidth=10};
        split.Panel1.Controls.Add(image);split.Panel2.Controls.Add(tree);grid.Controls.Add(split,0,2);grid.SetColumnSpan(split,3);
        grid.Controls.Add(status,0,3);grid.SetColumnSpan(status,2);grid.Controls.Add(add,2,3);add.Anchor=AnchorStyles.Right;
        Controls.Add(grid);
        list.SelectedIndexChanged+=delegate{ClearPreview();};
        refresh.Click+=delegate{Reload();};preview.Click+=delegate{Preview();};
        add.Click+=delegate{
            var img=picture.Checked?image.Image:null; string content=text.Checked?tree.Text.Trim():"";
            if(img==null && content==""){status.Text="请先生成预览并选择要添加的内容。";return;}
            Output(img,content);Close();
        };
        Shown+=delegate{Reload();Activate();};
        KeyPreview=true; KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) Close();};
    }
    [STAThread] static void Main(){
        SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();
        Application.Run(new AppShot());
    }
}

