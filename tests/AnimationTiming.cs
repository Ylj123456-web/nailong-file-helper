using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;

// Samples actual WM_TIMER-driven presentations without screenshots/PNG writes
// on the animation path. No user files are selected, recycled or deleted.
internal static class AnimationTiming
{
    private sealed class Sample {internal string Phase;internal int Frame;internal long Time;}
    private static readonly List<Sample> samples=new List<Sample>();
    private static void Require(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);}
    private static void Pump(){Application.DoEvents();System.Threading.Thread.Sleep(1);}
    private static string Hash(DesktopPet pet){using(var bitmap=pet.Snapshot())using(var stream=new MemoryStream())using(var sha=SHA256.Create()){bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Png);return Convert.ToBase64String(sha.ComputeHash(stream.ToArray()));}}
    private static object Call(DesktopPet pet,string name,params object[] args){return typeof(DesktopPet).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(pet,args);}
    private static object Measure(string phase)
    {
        Sample[] frames=samples.Where(s=>s.Phase==phase).ToArray();
        double[] gaps=frames.Skip(1).Select((s,i)=>(s.Time-frames[i].Time)*1000.0/Stopwatch.Frequency).Where(g=>g>1).OrderBy(g=>g).ToArray();
        Require(gaps.Length>30,phase+" has repeated real timer presentations");
        int changed=frames.Select(s=>s.Frame).Distinct().Count();
        double p95=gaps[(int)(gaps.Length*.95)],maximum=gaps[gaps.Length-1];
        Console.WriteLine("TIMING {0}: samples={1}, changingFrames={2}, median={3:F2}ms, p95={4:F2}ms, max={5:F2}ms",phase,frames.Length,changed,gaps[gaps.Length/2],p95,maximum);
        Require(p95<65,phase+" actual presentation interval p95 stays below 65ms");
        if(phase=="burp")Require(changed>70,"Burp advances through source frames across the full recording");
        return new{phase=phase,presentations=frames.Length,distinctFrames=changed,medianMs=gaps[gaps.Length/2],p95Ms=p95,maxMs=maximum};
    }
    [STAThread]private static int Main()
    {
        try {
            ScreenCoordinates.Initialize();Application.EnableVisualStyles();
            using(var voice=new Voice{Enabled=false})using(var pet=new DesktopPet(delegate{},delegate{},voice)) {
                pet.Location=new Point(450,180);pet.Show();Pump();
                pet.FramePresented+=delegate(string phase,int frame,long time){samples.Add(new Sample{Phase=phase,Frame=frame,Time=time});};
                var hashes=new HashSet<string>();var clock=Stopwatch.StartNew();int nextHash=1100;
                Call(pet,"SetPhase","burp","burp",null,false,false);
                while(pet.Phase=="burp" && clock.ElapsedMilliseconds<5000){Pump();if(clock.ElapsedMilliseconds>=nextHash){hashes.Add(Hash(pet));nextHash+=250;}}
                Require(pet.Phase=="laugh","Burp completes and enters laughter");
                Require(hashes.Count>=7,"Late burp pixels keep changing instead of freezing after 0.85s");
                object burp=Measure("burp");
                typeof(DesktopPet).GetField("tripScreen",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pet,Screen.FromControl(pet).Bounds);
                Call(pet,"StartMotion","runout",new Point(pet.Left+1400,pet.Top),2400,null);
                clock.Restart();while(pet.Phase=="runout" && clock.ElapsedMilliseconds<3500)Pump();
                object run=Measure("runout");
                var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
                File.WriteAllText("animation-timing.json",serializer.Serialize(new{burp=burp,runout=run,lateBurpPixelHashes=hashes.Count}));
            }
            Console.WriteLine("ANIMATION TIMING CHECKS PASSED");return 0;
        }catch(Exception error){Console.WriteLine(error);return 1;}
    }
}
