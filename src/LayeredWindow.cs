using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Per-pixel alpha prevents the magenta fringe of a color-keyed desktop window.
internal abstract class LayeredWindow : Form
{
    protected LayeredWindow(){AutoScaleMode=AutoScaleMode.None;}
    private Bitmap pixels;
    private IntPtr surfaceDc, surfaceBitmap, previousBitmap, surfaceBits;
    private Size surfaceSize;
    private byte[] transfer;
    private void ReleaseSurface()
    {
        if(previousBitmap!=IntPtr.Zero)SelectObject(surfaceDc,previousBitmap);
        if(surfaceBitmap!=IntPtr.Zero)DeleteObject(surfaceBitmap);
        if(surfaceDc!=IntPtr.Zero)DeleteDC(surfaceDc);
        surfaceDc=surfaceBitmap=previousBitmap=surfaceBits=IntPtr.Zero;
    }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x00080000 | 0x00000080; return p; }
    }
    internal Bitmap Snapshot() { return pixels == null ? new Bitmap(Width, Height) : new Bitmap(pixels); }
    protected void Present(Bitmap bitmap)
    {
        if (!IsHandleCreated) { bitmap.Dispose(); return; }
        IntPtr screen = GetDC(IntPtr.Zero);
        try
        {
            // Preserve the already premultiplied pixels. GetHbitmap may flatten
            // semi-transparent edges against a matte on some GDI+ paths.
            if(surfaceDc==IntPtr.Zero || surfaceSize!=bitmap.Size) {
                ReleaseSurface();surfaceDc=CreateCompatibleDC(screen);
                var info = new BitmapInfo(); info.Header.Size = Marshal.SizeOf(typeof(BitmapHeader));
                info.Header.Width = bitmap.Width; info.Header.Height = -bitmap.Height;
                info.Header.Planes = 1; info.Header.BitCount = 32;
                surfaceBitmap = CreateDIBSection(screen, ref info, 0, out surfaceBits, IntPtr.Zero, 0);
                if(surfaceBitmap==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                previousBitmap=SelectObject(surfaceDc,surfaceBitmap);surfaceSize=bitmap.Size;
                transfer=new byte[bitmap.Width*bitmap.Height*4];
            }
            var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int row=bitmap.Width*4;
                if(data.Stride==row)Marshal.Copy(data.Scan0,transfer,0,transfer.Length);
                else for(int y=0;y<bitmap.Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),transfer,y*row,row);
                Marshal.Copy(transfer,0,surfaceBits,transfer.Length);
            }
            finally { bitmap.UnlockBits(data); }
            var size = new NativeSize { Width = bitmap.Width, Height = bitmap.Height };
            var destination = new NativePoint { X = Left, Y = Top }; var source = new NativePoint();
            var blend = new Blend { SourceConstantAlpha = 255, AlphaFormat = 1 };
            if (!UpdateLayeredWindow(Handle, screen, ref destination, ref size, surfaceDc, ref source, 0, ref blend, 2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            if (pixels != null) pixels.Dispose(); pixels = bitmap; bitmap = null;
        }
        finally
        {
            if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
            if (bitmap != null) bitmap.Dispose();
        }
    }
    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x84 && pixels != null)
        {
            long packed = message.LParam.ToInt64();
            var local = PointToClient(new Point((short)(packed & 0xffff), (short)((packed >> 16) & 0xffff)));
            if (local.X >= 0 && local.X < pixels.Width && local.Y >= 0 && local.Y < pixels.Height && pixels.GetPixel(local.X, local.Y).A < 20)
            { message.Result = new IntPtr(-1); return; }
        }
        base.WndProc(ref message);
    }
    protected override void Dispose(bool disposing)
    { if (disposing) {if(pixels!=null){pixels.Dispose();pixels=null;}ReleaseSurface();} base.Dispose(disposing); }
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { internal int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeSize { internal int Width, Height; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Blend { internal byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] private struct BitmapHeader {
        internal int Size, Width, Height; internal ushort Planes, BitCount;
        internal uint Compression, SizeImage; internal int XPelsPerMeter, YPelsPerMeter; internal uint ClrUsed, ClrImportant;
    }
    [StructLayout(LayoutKind.Sequential)] private struct BitmapInfo { internal BitmapHeader Header; internal uint Colors; }
    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr item);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref NativePoint destination, ref NativeSize size, IntPtr dc, ref NativePoint source, int colorKey, ref Blend blend, int flags);
}
