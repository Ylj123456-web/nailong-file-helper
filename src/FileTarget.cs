using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

internal static class DesktopTarget
{
    internal static string Diagnostic = "";
    internal static Rectangle? Locate(string path)
    {
        string parent = Path.GetDirectoryName(path);
        if (!String.Equals(parent, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), StringComparison.OrdinalIgnoreCase) &&
            !String.Equals(parent, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), StringComparison.OrdinalIgnoreCase)) return null;
        // Explorer accessibility can stall. Limit the wait, never block the pet.
        // Shell desktop services belong to an STA. UI Automation uses an MTA.
        // Return only coordinates across threads, never a live COM interface.
        var completion = new TaskCompletionSource<Rectangle?>();
        var worker = new Thread(delegate() { try { completion.TrySetResult(ShellDesktopPosition.Find(path)); } catch(Exception) { completion.TrySetResult(null); } });
        worker.IsBackground = true; worker.SetApartmentState(ApartmentState.STA); worker.Start();
        try {
            if (completion.Task.Wait(650) && completion.Task.Result.HasValue) { Diagnostic = "Windows desktop shell view"; return completion.Task.Result; }
            var job = Task.Factory.StartNew(delegate { return FindIcon(Path.GetFileName(path)); });
            return job.Wait(250) ? job.Result : null;
        } catch (Exception) { return null; }
    }
    private static Rectangle? FindIcon(string filename)
    {
        try
        {
            IntPtr list = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr ignored) {
                IntPtr view = FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view != IntPtr.Zero) list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
                return list == IntPtr.Zero;
            }, IntPtr.Zero);
            if (list == IntPtr.Zero) { Diagnostic = "Desktop list not exposed; " + ShellDesktopPosition.Diagnostic; return null; }
            var root = AutomationElement.FromHandle(list);
            var items = root.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
            string stem = Path.GetFileNameWithoutExtension(filename);
            var matches = items.Cast<AutomationElement>().Where(e => String.Equals(e.Current.Name, filename, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0) matches = items.Cast<AutomationElement>().Where(e => String.Equals(e.Current.Name, stem, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length != 1 || matches[0].Current.IsOffscreen) { Diagnostic = "Desktop accessibility items="+items.Count+", matches="+matches.Length+"; "+ShellDesktopPosition.Diagnostic; return null; }
            var rect = matches[0].Current.BoundingRectangle;
            if (rect.IsEmpty || rect.Width < 1 || rect.Height < 1) return null;
            return new Rectangle((int)(rect.X + rect.Width / 2) - 32, (int)rect.Y + 2, 64, 64);
        }
        catch (Exception error) { Diagnostic = error.GetType().Name+": "+error.Message+"; "+ShellDesktopPosition.Diagnostic; return null; }
    }
    internal static Bitmap Thumbnail(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" }.Contains(extension))
        {
            try { using (var image = Image.FromFile(path)) {
                float scale = Math.Min(128f / image.Width, 128f / image.Height);
                var thumbnail = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
                using (var g = Graphics.FromImage(thumbnail)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(image, new Rectangle(Point.Empty, thumbnail.Size)); }
                return thumbnail;
            } } catch (Exception) { }
        }
        try { using (var icon = Icon.ExtractAssociatedIcon(path)) if (icon != null) return icon.ToBitmap(); } catch (Exception) { }
        return SystemIcons.Application.ToBitmap();
    }
    private delegate bool WindowCallback(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
}

internal static class ShellDesktopPosition
{
    internal static string Diagnostic = "";
    internal static Rectangle? Find(string path)
    {
        object application=null, windows=null, desktop=null, browser=null, view=null;
        try
        {
            application=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            windows=application.GetType().InvokeMember("Windows",System.Reflection.BindingFlags.InvokeMethod,null,application,null);
            object[] args={0,0,8,0,1};
            var modifier=new System.Reflection.ParameterModifier(5);modifier[0]=true;modifier[1]=true;modifier[3]=true;
            desktop=windows.GetType().InvokeMember("FindWindowSW",System.Reflection.BindingFlags.InvokeMethod,null,windows,args,new[]{modifier},System.Globalization.CultureInfo.InvariantCulture,null);
            if(desktop==null){Diagnostic="Desktop dispatch unavailable";return null;}
            Guid service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), iid=new Guid("000214E2-0000-0000-C000-000000000046");
            ((ShellServices)desktop).QueryService(ref service,ref iid,out browser);
            ((ShellBrowser)browser).QueryActiveShellView(out view);
            var folder=(FolderView)view;
            IntPtr window;((OleWindow)view).GetWindow(out window);
            int count;folder.ItemCount(2,out count);
            for(int i=0;i<count;i++)
            {
                IntPtr item;folder.Item(i,out item);
                try
                {
                    var name=new System.Text.StringBuilder(32768);
                    if(!SHGetPathFromIDListEx(item,name,(uint)name.Capacity,0) || !String.Equals(name.ToString(),path,StringComparison.OrdinalIgnoreCase))continue;
                    NativePoint point;folder.GetItemPosition(item,out point);ClientToScreen(window,ref point);
                    return new Rectangle(point.X,point.Y,64,64);
                }
                finally { if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item); }
            }
            Diagnostic="Shell items="+count+", source PIDL not matched";
        }
        catch(Exception error){Diagnostic=error.GetType().Name+": "+error.Message;}
        finally
        {
            foreach(var item in new[]{view,browser,desktop,windows,application})if(item!=null && Marshal.IsComObject(item))try{Marshal.ReleaseComObject(item);}catch(Exception){}
        }
        return null;
    }
    [StructLayout(LayoutKind.Sequential)]private struct NativePoint{internal int X,Y;}
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern bool SHGetPathFromIDListEx(IntPtr item,System.Text.StringBuilder path,uint length,uint flags);
    [DllImport("user32.dll")]private static extern bool ClientToScreen(IntPtr window,ref NativePoint point);
    [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ShellServices{void QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out object result);}
    [ComImport,Guid("000214E3-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface OleWindow{void GetWindow(out IntPtr window);void ContextSensitiveHelp(int enter);}
    [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ShellBrowser
    {
        void GetWindow();void ContextSensitiveHelp();void InsertMenusSB();void SetMenuSB();void RemoveMenusSB();void SetStatusTextSB();void EnableModelessSB();
        void TranslateAcceleratorSB();void BrowseObject();void GetViewStateStream();void GetControlWindow();void SendControlMsg();
        void QueryActiveShellView([MarshalAs(UnmanagedType.Interface)]out object view);
    }
    [ComImport,Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface FolderView
    {
        void GetCurrentViewMode();void SetCurrentViewMode();void GetFolder();void Item(int index,out IntPtr item);void ItemCount(uint flags,out int count);
        void Items();void GetSelectionMarkedItem();void GetFocusedItem();void GetItemPosition(IntPtr item,out NativePoint point);
    }
}

// Used only after explicit confirmation and successful deletion, during swallowing.
// It shows the selected file itself, never a hardcoded screenshot from the video.
internal sealed class FileToken : LayeredWindow
{
    private readonly Bitmap image;
    private readonly string filename;
    internal FileToken(Bitmap thumbnail, string name)
    {
        image = new Bitmap(thumbnail); filename = name;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; ClientSize = new Size(100, 112);
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    internal void PaintToken(float amount, bool caption)
    {
        var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Min(80f / image.Width, 80f / image.Height) * amount;
            float w = image.Width * scale, h = image.Height * scale;
            var state = g.Save(); g.TranslateTransform(50, 44); if (!caption) g.RotateTransform((1 - amount) * 180);
            g.DrawImage(image, -w / 2, -h / 2, w, h); g.Restore(state);
            if (caption) using (var font = new Font("Microsoft YaHei UI", 8))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                g.DrawString(filename, font, Brushes.Black, new RectangleF(1, 85, 98, 26), format);
                g.DrawString(filename, font, Brushes.White, new RectangleF(0, 84, 98, 26), format);
            }
        }
        Present(bitmap);
    }
    protected override void Dispose(bool disposing) { if (disposing) image.Dispose(); base.Dispose(disposing); }
}
