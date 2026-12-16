using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The desktop stays in memory only while the user selects a rectangle.
// Drawing and cropping share the same physical-pixel coordinate system.
sealed class RegionPicker : Form {
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    readonly Bitmap frame;
    readonly Rectangle desktop;
    readonly Font labelFont;
    readonly float scale;
    bool dragging;
    Point start;
    Rectangle selection;

    RegionPicker(Bitmap source, Rectangle bounds) {
        frame=source;
        desktop=bounds;
        Text="应用快照 · 框选区域";
        ShowInTaskbar=false; TopMost=true; FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        Bounds=bounds;
        DoubleBuffered=true;
        Cursor=Cursors.Cross;
        using(var g=Graphics.FromHwnd(IntPtr.Zero)) scale=Math.Max(1f,g.DpiX/96f);
        labelFont=new Font("Microsoft YaHei UI",14*scale,FontStyle.Regular,GraphicsUnit.Pixel);
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        Bounds=desktop;
        Activate();
    }
    protected override void Dispose(bool disposing){
        if(disposing && labelFont!=null) labelFont.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.DrawImageUnscaled(frame,0,0);
        var state=g.Save();
        if(dragging) g.ExcludeClip(selection);
        using(var shade=new SolidBrush(Color.FromArgb(105,6,10,20))) g.FillRectangle(shade,ClientRectangle);
        g.Restore(state);
        if(dragging && selection.Width>0 && selection.Height>0)
            using(var line=new Pen(Color.FromArgb(86,153,255),2*scale)) g.DrawRectangle(line,selection);
        string label=dragging?selection.Width+" × "+selection.Height+"   松开预览  ·  Esc 取消":
            "拖动框选代码或画面   ·   Esc 或右键取消";
        var size=TextRenderer.MeasureText(label,labelFont);
        int pad=(int)(10*scale);
        var pos=Cursor.Position;
        var monitor=Screen.FromPoint(pos).Bounds;
        monitor.Offset(-desktop.Left,-desktop.Top);
        int width=size.Width+pad*2,height=size.Height+pad*2;
        int x=dragging?selection.Left:monitor.Left+(monitor.Width-width)/2;
        int y=dragging?selection.Top-height-pad:monitor.Top+pad*3;
        if(y<monitor.Top) y=selection.Bottom+pad;
        x=Math.Max(monitor.Left,Math.Min(x,monitor.Right-width));
        y=Math.Max(monitor.Top,Math.Min(y,monitor.Bottom-height));
        using(var fill=new SolidBrush(Color.FromArgb(245,32,37,49))) g.FillRectangle(fill,x,y,width,height);
        TextRenderer.DrawText(g,label,labelFont,new Point(x+pad,y+pad),Color.White);
    }
    internal static Rectangle Selection(Point a,Point b,Rectangle frameBounds){
        return Rectangle.Intersect(frameBounds,Rectangle.FromLTRB(
            Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y)));
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
        if(e.Button!=MouseButtons.Left) return;
        start=e.Location; dragging=true; Capture=true; selection=Rectangle.Empty;
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(!dragging) return;
        selection=Selection(start,e.Location,ClientRectangle);
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(!dragging || e.Button!=MouseButtons.Left) return;
        dragging=false; Capture=false;
        selection=Selection(start,e.Location,ClientRectangle);
        if(selection.Width>=8 && selection.Height>=8) DialogResult=DialogResult.OK;
        else Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    internal static Bitmap Pick(){
        var previous=SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            DwmFlush();
            var bounds=SystemInformation.VirtualScreen;
            if((long)bounds.Width*bounds.Height>64000000) throw new InvalidOperationException("桌面尺寸过大，请改用窗口截图。");
            using(var snapshot=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(snapshot))
                    g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size,CopyPixelOperation.SourceCopy);
                using(var picker=new RegionPicker(snapshot,bounds)){
                    if(picker.ShowDialog()!=DialogResult.OK) return null;
                    var r=picker.selection;
                    return snapshot.Clone(r,PixelFormat.Format24bppRgb);
                }
            }
        } finally {if(previous!=IntPtr.Zero) SetThreadDpiAwarenessContext(previous);}
    }
}
