using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class RealDragDriver
{
    internal static bool Perform(OriginalPhotoSurface source,DesktopPet pet)
    {
        Point saved=Cursor.Position;
        var from=new Point(source.PhotoBounds.Left+source.PhotoBounds.Width/2,source.PhotoBounds.Top+source.PhotoBounds.Height/2);
        var to=new Point(pet.Left+pet.Width/2,pet.Top+pet.Height*3/5);
        int step=0;source.NativeDragEnabled=true;source.NativeDragStarted=false;
        Exception inputError=null;
        using(var finished=new System.Threading.ManualResetEvent(false))
        {
            SetForegroundWindow(source.Handle);
            var driver=new System.Threading.Thread(delegate(){
                try {
                    System.Threading.Thread.Sleep(200);Move(from);System.Threading.Thread.Sleep(100);Button(2);
                    for(step=1;step<=20;step++){
                        System.Threading.Thread.Sleep(55);float p=step/20f;
                        Move(new Point((int)(from.X+(to.X-from.X)*p),(int)(from.Y+(to.Y-from.Y)*p)));
                    }
                    System.Threading.Thread.Sleep(150);Button(4);
                }catch(Exception error){inputError=error;}finally{Button(4);finished.Set();}
            });driver.IsBackground=true;
            try
            {
                driver.Start();var clock=Stopwatch.StartNew();
                while(pet.Phase!="confirm" && pet.Phase!="error" && clock.ElapsedMilliseconds<9000)
                {Application.DoEvents();System.Threading.Thread.Sleep(12);}
                Console.WriteLine("REAL DRAG started={0} result={1} phase={2} from={3} target={4} cursor={5} steps={6}",source.NativeDragStarted,source.NativeDropResult,pet.Phase,from,pet.TargetBounds,Cursor.Position,step);
                if(inputError!=null)throw inputError;
                return source.NativeDragStarted && source.NativeDropResult==DragDropEffects.None && pet.Phase=="confirm" && pet.TargetBounds.Contains(from);
            }
            finally{finished.WaitOne(3000);Button(4);Move(saved);source.NativeDragEnabled=false;}
        }
    }
    private static void Move(Point point)
    {
        Rectangle area=SystemInformation.VirtualScreen;
        var input=new Input{Type=0};input.Data.Mouse.X=(int)Math.Round((point.X-area.Left)*65535.0/(area.Width-1));input.Data.Mouse.Y=(int)Math.Round((point.Y-area.Top)*65535.0/(area.Height-1));
        input.Data.Mouse.Flags=0x8000|0x4000|1;Inject(input);
    }
    private static void Button(uint flag){var input=new Input{Type=0};input.Data.Mouse.Flags=flag;Inject(input);}
    private static void Inject(Input input){if(SendInput(1,new[]{input},Marshal.SizeOf(typeof(Input)))!=1)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Native mouse input rejected");}
    [StructLayout(LayoutKind.Sequential)]private struct MouseInput{internal int X,Y;internal uint Data,Flags,Time;internal IntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)]private struct InputUnion{[FieldOffset(0)]internal MouseInput Mouse;}
    [StructLayout(LayoutKind.Sequential)]private struct Input{internal uint Type;internal InputUnion Data;}
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,Input[] input,int size);
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr window);
}
