using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Keeps only the current mouse gesture in memory. No screenshots, filenames,
// click history or keyboard input are collected by the hook.
internal sealed class DragOriginTracker : IDisposable
{
    private readonly HookProc callback;
    private IntPtr hook;
    private Point origin;
    private bool down, moved;
    private long completed, sequence, consumed;
    internal bool IsActive { get { return hook != IntPtr.Zero; } }
    internal DragOriginTracker(IntPtr owner)
    {
        callback=HandleMouse;
        hook=SetWindowsHookEx(14,callback,GetModuleHandle(null),0);
    }
    private IntPtr HandleMouse(int code,IntPtr message,IntPtr data)
    {
        try
        {
            if(code>=0)
            {
                var mouse=(MouseData)Marshal.PtrToStructure(data,typeof(MouseData));
                var point=mouse.Position;
                Observe((uint)message.ToInt64(),new Point(point.X,point.Y));
            }
        }
        catch(Exception){}
        return CallNextHookEx(hook,code,message,data);
    }
    internal void Observe(uint message,Point location)
    {
        if(message==0x201)
        {origin=location;down=true;moved=false;sequence++;completed=0;}
        else if(message==0x200 && down)
        {
            long dx=location.X-origin.X,dy=location.Y-origin.Y;
            if(dx*dx+dy*dy>=16)moved=true;
        }
        else if(message==0x202 && down)
        {down=false;completed=Stopwatch.GetTimestamp();}
    }
    internal Dictionary<string,Rectangle> Take(string[] paths)
    {
        var result=new Dictionary<string,Rectangle>(StringComparer.OrdinalIgnoreCase);
        if(paths==null || paths.Length!=1 || !moved || sequence==consumed)return result;
        if(!down && (completed==0 || (Stopwatch.GetTimestamp()-completed)*1000.0/Stopwatch.Frequency>2000))return result;
        consumed=sequence;
        int radius=ScreenCoordinates.Scale(32);
        try {result[Path.GetFullPath(paths[0])]=new Rectangle(origin.X-radius,origin.Y-radius,radius*2,radius*2);}catch(Exception){}
        return result;
    }
    public void Dispose(){if(hook!=IntPtr.Zero){UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}}
    private delegate IntPtr HookProc(int code,IntPtr message,IntPtr data);
    [StructLayout(LayoutKind.Sequential)]private struct NativePoint{internal int X,Y;}
    [StructLayout(LayoutKind.Sequential)]private struct MouseData{internal NativePoint Position;internal uint MouseInfo,Flags,Time;internal IntPtr Extra;}
    [DllImport("user32.dll",SetLastError=true)]private static extern IntPtr SetWindowsHookEx(int type,HookProc proc,IntPtr module,uint thread);
    [DllImport("user32.dll")]private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")]private static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr GetModuleHandle(string name);
}
