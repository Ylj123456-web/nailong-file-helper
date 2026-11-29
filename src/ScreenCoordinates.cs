using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Every screen point is a physical pixel: hooks, Explorer, WinForms and the
// layered-window compositor. Mixing DPI-virtualized points caused the 1.4 drift.
internal static class ScreenCoordinates
{
    internal static void Initialize()
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch(EntryPointNotFoundException) { SetProcessDPIAware(); }
        try { SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch(EntryPointNotFoundException) { }
    }
    internal static double ScaleFactor { get { try {return GetDpiForSystem()/96.0;}catch(EntryPointNotFoundException){return 1;} } }
    internal static int Scale(int value){return (int)Math.Round(value*ScaleFactor);}
    internal static Size Scale(Size size){return new Size(Scale(size.Width),Scale(size.Height));}
    internal static void ScaleForm(Form form)
    {
        form.AutoScaleMode=AutoScaleMode.None;
        foreach(Control control in form.Controls) ScaleControl(control);
        form.ClientSize=Scale(form.ClientSize);
    }
    private static void ScaleControl(Control control)
    {
        Rectangle r=control.Bounds;control.Bounds=new Rectangle(Scale(r.X),Scale(r.Y),Scale(r.Width),Scale(r.Height));
        foreach(Control child in control.Controls)ScaleControl(child);
    }
    internal static Rectangle NativeBounds(IntPtr window)
    {
        NativeRect r;return GetWindowRect(window,out r)?Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom):Rectangle.Empty;
    }
    [StructLayout(LayoutKind.Sequential)]private struct NativeRect{internal int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
}
