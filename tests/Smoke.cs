using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Security.Cryptography;

internal static class Smoke
{
    private static int checks;
    private static OriginalPhotoSurface source;
    private static Dictionary<string,Rectangle> OriginalPositions(params string[] paths)
    {
        source.SetFile(paths[0]);
        return paths.ToDictionary(path=>Path.GetFullPath(path),path=>source.PhotoBounds,StringComparer.OrdinalIgnoreCase);
    }
    private static void Assert(bool ok, string text) { if (!ok) throw new Exception(text); checks++; Console.WriteLine("PASS " + text); }
    private static void Pump(int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
    }
    private static void WaitIdle(DesktopPet pet)
    {
        var clock = Stopwatch.StartNew();
        while (pet.Busy && clock.ElapsedMilliseconds < 20000) Pump(20);
        Assert(!pet.Busy, "Interaction returns to idle");
    }
    private static void WaitPhase(DesktopPet pet, string phase, int timeout)
    {
        var clock=Stopwatch.StartNew();
        while(pet.Phase!=phase && clock.ElapsedMilliseconds<timeout) Pump(15);
        Assert(pet.Phase==phase,"Reached phase: "+phase);
    }
    private static byte[] PixelHash(DesktopPet pet)
    {
        using(var image=pet.Snapshot()) using(var memory=new MemoryStream()) using(var hash=SHA256.Create())
        { image.Save(memory,System.Drawing.Imaging.ImageFormat.Png);return hash.ComputeHash(memory.ToArray()); }
    }
    private static void Drop(DesktopPet pet, string[] files)
    {
        source.SetFile(files[0]);Rectangle original=source.Bounds;
        if(files.Length>1)
        {pet.BeginReview(files,false,delegate{},OriginalPositions(files));WaitPhase(pet,"confirm",7000);return;}
        Point start=new Point(source.PhotoBounds.Left+40,source.PhotoBounds.Top+40);
        Point end=new Point(pet.Left+70,pet.Top+70);
        pet.DragOrigin.Observe(0x201,start);pet.DragOrigin.Observe(0x200,end);pet.DragOrigin.Observe(0x202,end);
        var data = new DataObject(DataFormats.FileDrop, files);
        var args = new DragEventArgs(data, 0, pet.Left + 70, pet.Top + 70, DragDropEffects.Copy, DragDropEffects.None);
        typeof(Control).GetMethod("OnDragEnter", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pet, new object[] { args });
        Assert(args.Effect == DragDropEffects.Copy, "File drag accepted on desktop pet");
        typeof(Control).GetMethod("OnDragDrop", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pet, new object[] { args });
        Assert(args.Effect==DragDropEffects.None,"Drop returns no transfer to Explorer; original photo snaps back");
        Pump(30);
        Assert(pet.Phase=="locating" || pet.Phase=="walking","Dropped file starts locating and approach animation");
        WaitPhase(pet,"confirm",7000);
        Assert(source.Bounds==original && pet.TargetBounds.Contains(start),"Pet approaches the original source position without moving the source");
        Assert(!Application.OpenForms.OfType<FileToken>().Any(),"No replacement thumbnail is created before confirmation");
    }
    private static void Click(PetBubble bubble, string text)
    {
        var button = bubble.Controls.OfType<Button>().Single(b => b.Text == text);
        Assert(button.Visible && button.Enabled, "Choice is clickable: " + text);
        button.PerformClick(); Pump(60);
    }
    private static void Preview(DesktopPet pet)
    {
        Rectangle bounds = Rectangle.Union(pet.Bounds, pet.Bubble.Bounds);
        using (var image = new Bitmap(bounds.Width + 30, bounds.Height + 30))
        using (var graphics = Graphics.FromImage(image))
        using (var pose = pet.Snapshot())
        using (var card = new Bitmap(pet.Bubble.Width, pet.Bubble.Height))
        {
            graphics.Clear(Color.FromArgb(39, 57, 61));
            graphics.DrawImage(pose, pet.Left - bounds.Left + 15, pet.Top - bounds.Top + 15);
            pet.Bubble.DrawToBitmap(card, new Rectangle(Point.Empty, card.Size));
            var saved=graphics.Save();
            graphics.TranslateTransform(pet.Bubble.Left - bounds.Left + 15, pet.Bubble.Top - bounds.Top + 15);
            graphics.SetClip(pet.Bubble.Region, System.Drawing.Drawing2D.CombineMode.Replace);
            graphics.DrawImage(card,0,0); graphics.Restore(saved);
            image.Save("in-place-preview.png");
        }
    }
    [STAThread]
    private static int Main()
    {
        try
        {
            ScreenCoordinates.Initialize();
            Application.EnableVisualStyles();
            string root = Path.Combine(Environment.CurrentDirectory, "QA-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            typeof(UserData).GetField("Root", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, root);
            UserData.Sound = false; UserData.PetPosition = new Point(450, 180); UserData.Save();
            string a = Path.Combine(root,"测试-取消.txt"), b = Path.Combine(root,"测试-图片.png"), c = Path.Combine(root,"测试-变化.txt"), d = Path.Combine(root,"测试-永久.txt");
            foreach (string path in new[] { a, c, d }) File.WriteAllText(path,"Created only for QA");
            using(var image=new Bitmap(160,100))using(var g=Graphics.FromImage(image))
            {g.Clear(Color.Coral);g.FillRectangle(Brushes.DodgerBlue,0,0,80,100);image.Save(b);}
            Assert(Targets.Check(a).Name == Path.GetFileName(a), "Unicode target accepted");
            foreach (string path in new[] { root, "C:relative.txt", @"\\server\share\file.txt", a+":stream" })
            {
                bool rejected = false; try { Targets.Check(path); } catch { rejected = true; }
                Assert(rejected,"Invalid target rejected");
            }
            foreach (string mood in new[] { "idle", "point", "mouth", "eat", "laugh", "oops", "walk", "run", "crouch", "chew", "burp" })
            {
                var clip=SpriteClip.Get(mood);
                Assert(clip.Count > 0 && clip.Atlas.Width > 0, "Embedded original-reference sprites: "+mood);
            }
            Assert(SpriteClip.Get("run").Fps==60 && SpriteClip.Get("walk").Fps==60,"Walk and run have 60fps optical-flow transitions");
            Assert(!typeof(Program).Assembly.GetReferencedAssemblies().Any(x=>x.Name=="System.Speech"), "No synthesized speech dependency");
            using(source=new OriginalPhotoSurface())
            using (var main = new MainWindow(new string[0]))
            {
                source.Show();source.SetFile(a);
                main.Show(); Pump(150);
                var pet=(DesktopPet)typeof(MainWindow).GetField("pet",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(main);
                var sound=(Voice)typeof(MainWindow).GetField("voice",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(main);
                Assert(pet.DragOrigin!=null && pet.DragOrigin.IsActive,"Native drag-origin hook is installed");
                Assert(!main.Visible && pet.Visible,"Startup shows only the desktop pet");
                Assert(ScreenCoordinates.NativeBounds(pet.Handle)==pet.Bounds,"Layered window physical bounds equal managed bounds at current desktop scale");
                Assert(pet.Size==ScreenCoordinates.Scale(new Size(156,194)),"Pet is about twenty percent smaller");
                var rendering=typeof(DesktopPet).GetMethod("Render",BindingFlags.Instance|BindingFlags.NonPublic);
                var poseMethod=typeof(DesktopPet).GetMethod("SetPose",BindingFlags.Instance|BindingFlags.NonPublic);
                poseMethod.Invoke(pet,new object[]{"run"});
                var renderTimes=new List<double>();
                for(int i=0;i<90;i++){var clock=Stopwatch.StartNew();rendering.Invoke(pet,null);renderTimes.Add(clock.Elapsed.TotalMilliseconds);}
                renderTimes.Sort();double p95=renderTimes[(int)(renderTimes.Count*.95)];
                Console.WriteLine("RUN RENDER p95={0:F2}ms",p95);Assert(p95<33,"Cached run composition p95 fits within a 33ms frame budget");
                poseMethod.Invoke(pet,new object[]{"idle"});
                var idleHash=PixelHash(pet);Pump(200);
                Assert(idleHash.SequenceEqual(PixelHash(pet)),"Idle silhouette has no frame-to-frame crawling border");
                Point original=pet.Location;
                Drop(pet,new[]{a});
                Assert(sound.RequestedCue=="ask","Confirmation uses the user's fifth recording");
                Assert(!main.Visible && pet.Location!=original,"Pet approaches target without opening the main window");
                Assert(pet.Bubble.Visible && pet.Bubble.AcceptButton==null,"Local bubble awaits explicit click");
                Assert(ScreenCoordinates.NativeBounds(pet.Handle)==pet.Bounds && ScreenCoordinates.NativeBounds(pet.Bubble.Handle)==pet.Bubble.Bounds,"Pet and confirmation card share physical screen coordinates");
                Assert(Application.OpenForms.Count <= 4 && Application.OpenForms.Cast<Form>().All(f => f is DesktopPet || f is PetBubble || f == source || f == main),"No replacement photo or extra confirmation window");
                Pump(900); Assert(File.Exists(a),"Waiting never confirms or deletes a file");
                Preview(pet);
                Click(pet.Bubble,"不对，搞错了"); WaitIdle(pet);
                Assert(File.Exists(a),"Cancel preserves original file");
                Drop(pet,new[]{a,b}); pet.StopBatch();
                Assert(File.Exists(a)&&File.Exists(b),"Stop batch preserves all pending files");
                var sequence=new List<string>();pet.PhaseChanged+=delegate(string phase){sequence.Add(phase);};
                source.SetFile(b);Pump(60);
                using(var recorder=new MotionRecorder(pet)){
                Drop(pet,new[]{b});
                var thumbnail=(Bitmap)typeof(DesktopPet).GetField("fileIcon",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(pet);
                Assert(thumbnail.GetPixel(10,10).B>200 && thumbnail.GetPixel(thumbnail.Width-10,10).R>240,"Target preview uses the actual selected image pixels");
                Pump(1500);Click(pet.Bubble,"是的就是它");
                WaitPhase(pet,"eat",2500);
                Assert(!File.Exists(b)&&pet.Phase=="eat","Confirmed file recycles and plays local swallow animation");
                Assert(File.ReadAllText(Path.Combine(root,"history.txt")).Contains(b),"Successful operation recorded");
                WaitPhase(pet,"chew",3000);Assert(sound.RequestedCue=="chew","Chewing phase has source chewing audio");
                WaitPhase(pet,"burp",3000);Assert(sound.RequestedCue=="burp","Burp follows chewing with its own source audio");
                Assert((string)typeof(DesktopPet).GetField("mood",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(pet)=="burp","Burp selects its own actual filmed open-mouth animation");
                var earlyBurp=PixelHash(pet);Pump(1200);var lateBurp=PixelHash(pet);
                Pump(450);Assert(!earlyBurp.SequenceEqual(lateBurp) && !lateBurp.SequenceEqual(PixelHash(pet)),"Burp keeps moving after the old chewing clip would have frozen");
                Assert(pet.Phase=="burp" && sound.RequestedCue=="burp","Full added burp recording is not cut to the old 1550ms duration");
                WaitPhase(pet,"laugh",5000);Assert(sound.RequestedCue=="laugh","User first recording follows the mixed burp");
                Pump(2900);Assert(pet.Phase=="laugh","Full user laughter is not cut to the shorter sprite duration");
                WaitPhase(pet,"crouch",2000);Assert(sound.RequestedCue=="depart","User fourth recording starts as soon as laughter finishes");
                WaitPhase(pet,"runout",10000);
                Assert(sound.RequestedCue=="depart","Departure recording continues into the run without restarting");
                WaitPhase(pet,"offscreen",10000);
                Assert(!pet.Visible,"Pet fully leaves the display after the comic run");
                Assert(sound.RequestedCue==null,"Offscreen waiting is silent");
                WaitPhase(pet,"runin",3000);
                Assert(sound.RequestedCue==null,"Return starts quietly before the near-home cue");
                WaitPhase(pet,"arrived",4000);
                Assert(sound.RequestedCue=="return" && pet.Location==original,"Third recording begins near home and continues at the original position");
                WaitIdle(pet);
                }
                Assert(pet.Visible&&pet.Location==original,"Pet runs back to its original position");
                Assert(new[]{"locating","walking","confirm","eat","chew","burp","laugh","crouch","runout","offscreen","runin","arrived","idle"}.SequenceEqual(sequence),"Full user audio and actions run in order through arrival");
                Assert(typeof(Program).Assembly.GetManifestResourceStream("reference.author_laugh.wav")==null,"Filming author's audio is absent from the executable");
                Assert(UserData.PetPosition==original,"Automatic trips do not persist an offscreen position");
                source.SetFile(a);Rectangle originalPhoto=source.Bounds;
                Assert(RealDragDriver.Perform(source,pet),"Real mouse input and OLE drag preserve the original photo coordinates at actual desktop DPI");
                Assert(ScreenCoordinates.NativeBounds(pet.Handle)==pet.Bounds && ScreenCoordinates.NativeBounds(pet.Bubble.Handle)==pet.Bubble.Bounds,"Actual native window rectangles agree after real input");
                Assert(source.Bounds==originalPhoto && File.Exists(a),"Real drag leaves the original file and photo position untouched");
                Click(pet.Bubble,"不对，搞错了");WaitIdle(pet);
                Drop(pet,new[]{c}); File.AppendAllText(c,"changed after preview");
                Click(pet.Bubble,"是的就是它");
                Assert(File.Exists(c)&&pet.Phase=="error"&&!main.Visible,"Changed file stays safe; error remains beside pet");
                Click(pet.Bubble,"知道啦"); WaitIdle(pet);
                pet.BeginReview(new[]{d},true,delegate{},OriginalPositions(d)); WaitPhase(pet,"confirm",4000);
                Click(pet.Bubble,"是的就是它"); Assert(File.Exists(d),"First permanent confirmation does not delete");
                Click(pet.Bubble,"确认永久删除"); WaitPhase(pet,"eat",2500); Assert(!File.Exists(d),"Second explicit permanent confirmation handles QA file");
                WaitPhase(pet,"offscreen",15000);pet.StopBatch();
                Assert(pet.Visible && pet.Location==original,"Stopping while offscreen immediately recovers the pet");
                Drop(pet,new[]{a});
                Rectangle work=Screen.FromControl(pet).WorkingArea;
                pet.Location=new Point(work.Left,work.Top); pet.Bubble.AnchorTo(pet.Bounds);
                Assert(work.Contains(pet.Bubble.Bounds),"Bubble stays onscreen at left edge");
                pet.Location=new Point(work.Right-pet.Width,work.Bottom-pet.Height); pet.Bubble.AnchorTo(pet.Bounds);
                Assert(work.Contains(pet.Bubble.Bounds),"Bubble stays onscreen at right and bottom edges");
                pet.StopBatch();
                Assert(pet.Location==original,"Stopping a batch restores the original position");
                pet.BeginReview(new[]{a},false,delegate{},OriginalPositions(a));Pump(120);pet.StopBatch();
                Assert(File.Exists(a)&&pet.Location==original,"Stopping during approach preserves the file and home position");
                pet.BeginReview(new[]{a},false,delegate{});WaitPhase(pet,"error",3000);
                Assert(File.Exists(a) && !Application.OpenForms.OfType<FileToken>().Any(),"Missing source coordinates stop safely without inventing a thumbnail location");pet.StopBatch();
                main.OpenWindow(); Assert(main.Visible,"Settings remain available on request");
                typeof(MainWindow).GetField("quitting",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(main,true); main.Close();
            }
            Console.WriteLine("ALL "+checks+" CHECKS PASSED. QA root: "+root);
            return 0;
        }
        catch(Exception error) { Console.WriteLine(error.GetType().FullName+": "+error.Message+"\n"+error.StackTrace); return 1; }
    }
}
