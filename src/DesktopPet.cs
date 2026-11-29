using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Linq;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Collections.Generic;

internal static class UserData
{
    internal static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DragonFileHelper");
    internal static bool Sound = true, Pinned = false;
    internal static Point PetPosition = new Point(-1, -1);
    internal static void Load()
    {
        try
        {
            var doc = new XmlDocument(); doc.Load(Path.Combine(Root, "settings.xml"));
            Sound = doc.DocumentElement.GetAttribute("sound") != "false";
            Pinned = doc.DocumentElement.GetAttribute("pinned") == "true";
            PetPosition = new Point(Int32.Parse(doc.DocumentElement.GetAttribute("x")), Int32.Parse(doc.DocumentElement.GetAttribute("y")));
            if(doc.DocumentElement.GetAttribute("coordinateSpace")!="physical-v2")PetPosition=new Point(-1,-1);
        }
        catch (Exception) { }
    }
    internal static void Save()
    {
        try
        {
            Directory.CreateDirectory(Root);
            var doc = new XmlDocument(); var e = doc.CreateElement("settings"); doc.AppendChild(e);
            e.SetAttribute("sound", Sound ? "true" : "false"); e.SetAttribute("pinned", Pinned ? "true" : "false");
            e.SetAttribute("x", PetPosition.X.ToString()); e.SetAttribute("y", PetPosition.Y.ToString());
            e.SetAttribute("coordinateSpace","physical-v2");
            string temp = Path.Combine(Root, "settings.tmp"); doc.Save(temp);
            string target = Path.Combine(Root, "settings.xml");
            if (File.Exists(target)) File.Replace(temp, target, null); else File.Move(temp, target);
        }
        catch (Exception) { }
    }
    internal static string Record(string path, bool permanent)
    {
        try
        {
            Directory.CreateDirectory(Root);
            File.AppendAllText(Path.Combine(Root, "history.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" +
                (permanent ? "永久删除" : "已放入回收站") + "\t" + path + Environment.NewLine, Encoding.UTF8);
            return "";
        }
        catch (Exception) { return "操作已完成，但记录未能保存。"; }
    }
    internal static void ShowHistory(IWin32Window owner)
    {
        using (var form = new Form { Text = "文件收集记录 · 从回收站恢复", Size = new Size(780, 440), StartPosition = FormStartPosition.CenterParent, Font = new Font("Microsoft YaHei UI", 10) })
        {
            string content = "暂无记录。成功处理的文件会记录在这里。";
            try { if (File.Exists(Path.Combine(Root, "history.txt"))) content = File.ReadAllText(Path.Combine(Root, "history.txt"), Encoding.UTF8); }
            catch (Exception e) { content = e.Message; }
            form.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both, Text = content });
            form.Controls.Add(new Label { Dock = DockStyle.Bottom, Height = 55, Text = "恢复文件：点击主窗口的「回收站」，在 Windows 回收站中右键文件 → 还原。\n记录仅保存操作信息；永久删除的文件无法从回收站恢复。" });
            form.ShowDialog(owner);
        }
    }
}

internal sealed class BatchSummary
{
    internal int Removed, Skipped, Failed;
    internal string Warning = "";
}

internal sealed class DesktopPet : LayeredWindow
{
    private readonly PetBubble bubble = new PetBubble();
    private readonly Voice voice;
    private readonly Timer timer = new Timer { Interval = 15 };
    private readonly Stopwatch animation = Stopwatch.StartNew();
    private readonly ToolTip hint = new ToolTip();
    private readonly ContextMenuStrip menu = new ContextMenuStrip();
    private Point startMouse, startWindow, home, motionStart, motionEnd, offscreen;
    private Rectangle tripScreen, targetBounds;
    private bool dragging, mirrored;
    private int motionDuration;
    private bool returnCuePlayed;
    private readonly Stopwatch returnCueTime=new Stopwatch();
    internal event Action<string,bool> CueRequested {add{voice.CueRequested+=value;}remove{voice.CueRequested-=value;}}
    private string mood = "idle", phase = "idle";
    private string[] files;
    private int cursor;
    private bool erase, permanentArmed;
    private FileInfo selected;
    private long length;
    private DateTime stamp, created;
    private BatchSummary summary;
    private Action<BatchSummary> complete;
    private Bitmap fileIcon;
    private FileToken token;
    private int targetRequest;
    private DragOriginTracker dragOrigin;
    private Dictionary<string,Rectangle> sourcePositions;
    internal bool Busy { get { return files != null; } }
    internal PetBubble Bubble { get { return bubble; } }
    internal string Phase { get { return phase; } }
    internal Rectangle TargetBounds { get { return targetBounds; } }
    internal DragOriginTracker DragOrigin { get { return dragOrigin; } }
    internal event Action<string> PhaseChanged;
    internal event Action<string,int,long> FramePresented;
    internal DesktopPet(Action open, Action quit, Voice sound)
    {
        voice = sound;
        Text = "小龙 · 拖入文件，原地确认";
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        ClientSize = ScreenCoordinates.Scale(new Size(156, 194)); StartPosition = FormStartPosition.Manual;
        var area = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(area.Right - Width - 30, area.Bottom - Height - 25);
        if (UserData.PetPosition.X >= 0)
            foreach (var screen in Screen.AllScreens)
                if (screen.WorkingArea.Contains(new Rectangle(UserData.PetPosition, Size))) Location = UserData.PetPosition;
        menu.Items.Add("打开文件助手", null, delegate { open(); });
        menu.Items.Add("文件收集记录", null, delegate { UserData.ShowHistory(this); });
        menu.Items.Add("停止当前批次", null, delegate { StopBatch(); });
        menu.Items.Add("退出", null, delegate { quit(); });
        ContextMenuStrip = menu;
        DoubleClick += delegate { if (!Busy) open(); };
        MouseDown += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left && (!Busy || phase == "confirm" || phase == "error")) {
                dragging = true; startMouse = Cursor.Position; startWindow = Location; Capture = true;
            }
        };
        MouseMove += delegate { if (dragging) {
            Point p = Cursor.Position; Rectangle work = Screen.FromPoint(p).WorkingArea;
            Location = new Point(Math.Max(work.Left, Math.Min(work.Right - Width, startWindow.X + p.X - startMouse.X)),
                Math.Max(work.Top, Math.Min(work.Bottom - Height, startWindow.Y + p.Y - startMouse.Y)));
            if (bubble.Visible) bubble.AnchorTo(Bounds);
        } };
        MouseUp += delegate {
            if (!dragging) return;
            dragging = false; Capture = false;
            UserData.PetPosition = Location; if (Busy) home = Location; UserData.Save();
        };
        AllowDrop = true;
        DragEnter += delegate(object sender, DragEventArgs e) {
            e.Effect = !Busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            if (e.Effect != DragDropEffects.None) SetPose("mouth");
        };
        DragLeave += delegate { if (!Busy) SetPose("idle"); };
        DragDrop += delegate(object sender, DragEventArgs e) { ReceiveDrop(e); };
        hint.SetToolTip(this, "拖动换位置 · 双击设置\n拖入文件：走近、指认、确认后吞入");
        bubble.Confirm = ConfirmCurrent; bubble.Cancel = CancelCurrent; bubble.Stop = StopBatch;
        timer.Tick += Tick; timer.Start();
        Shown += delegate {
            if(dragOrigin==null)dragOrigin=new DragOriginTracker(Handle);
            foreach(string pose in new[]{"idle","walk","run","point","mouth","eat","chew","burp","laugh","crouch","oops"})SpriteClip.Get(pose).Prepare(ClientSize);
            voice.Prepare();Render();
        };
        VisibleChanged += delegate {
            if (!Visible) bubble.Hide();
            else if (Busy && (phase == "confirm" || phase == "error")) ShowBubble();
        };
    }
    internal void ReceiveDrop(DragEventArgs e)
    {
        var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
        var origins=dragOrigin==null?null:dragOrigin.Take(paths);
        // Identifies a file only. Returning NONE lets Explorer cancel its drag
        // image and leaves the original icon and file exactly where they were.
        e.Effect=DragDropEffects.None;
        if(paths!=null)BeginInvoke(new Action(delegate {if(!IsDisposed && !Disposing)BeginReview(paths,false,delegate{},origins);}));
    }
    private void SetPose(string value) { mood = value; animation.Restart(); Render(); }
    private void SetPhase(string next, string pose, string cue, bool loop, bool keepSound=false)
    {
        phase = next; if(!keepSound)voice.Stop(); SetPose(pose);
        if (cue != null) voice.Play(cue, loop);
        if (PhaseChanged != null) PhaseChanged(phase);
    }
    private double PoseTime()
    {
        double time=animation.Elapsed.TotalSeconds;
        if(phase=="burp")return time*SpriteClip.Get("burp").Duration/voice.Duration("burp",3533);
        if(phase=="laugh")return time*SpriteClip.Get("laugh").Duration/Math.Max(SpriteClip.Get("laugh").Duration,voice.Duration("laugh",2750));
        if(phase=="eat")return time*SpriteClip.Get("eat").Duration/650;
        if(phase=="crouch")return time*SpriteClip.Get("crouch").Duration/160;
        return time;
    }
    private void Render()
    {
        if (!Visible || !IsHandleCreated) return;
        var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Transparent);
            if (phase == "runout" || phase == "runin")
                graphics.SetClip(new Rectangle(tripScreen.Left - Left, tripScreen.Top - Top, tripScreen.Width, tripScreen.Height));
            double time = PoseTime();
            SpriteClip.Get(mood).Draw(graphics, new Rectangle(Point.Empty, ClientSize), time,
                phase == "walking" || phase == "walkback" || phase == "runout" || phase == "runin" || phase == "chew", mirrored);
        }
        Present(bitmap);
        if(FramePresented!=null)FramePresented(phase,SpriteClip.Get(mood).FrameAt(PoseTime(),phase=="walking"||phase=="walkback"||phase=="runout"||phase=="runin"||phase=="chew"),Stopwatch.GetTimestamp());
        if (phase == "eat" && token != null)
        {
            float p = Math.Min(1f, (float)animation.Elapsed.TotalMilliseconds / 650f);
            Point mouth = new Point(Left + (int)(Width * (mirrored ? .4f : .6f)), Top + (int)(Height * .23f));
            Point from = new Point(targetBounds.Left + targetBounds.Width / 2, targetBounds.Top + targetBounds.Height / 2);
            token.Location = new Point((int)(from.X + (mouth.X - from.X) * p) - 50, (int)(from.Y + (mouth.Y - from.Y) * p) - 44);
            token.PaintToken(Math.Max(.01f, 1-p), false);
        }
    }
    private void StartMotion(string next, Point destination, int duration, string cue)
    {
        motionStart = Location; motionEnd = destination; motionDuration = Math.Max(1, duration);
        mirrored = destination.X < Left;
        SetPhase(next, next=="walking" || next=="walkback" ? "walk" : "run", cue, next=="walking" || next=="walkback",next=="runout");
    }
    private static int WalkDuration(Point from, Point to)
    {
        double distance = Math.Sqrt((double)(to.X-from.X)*(to.X-from.X) + (double)(to.Y-from.Y)*(to.Y-from.Y));
        return (int)Math.Max(700, distance / ScreenCoordinates.Scale(150) * 1000);
    }
    private bool AdvanceMotion(double amount)
    {
        double p = Math.Max(0, Math.Min(1, amount));
        double eased = phase == "runout" ? p*p : phase == "runin" ? 1-(1-p)*(1-p) : p*p*(3-2*p);
        Location = new Point((int)Math.Round(motionStart.X+(motionEnd.X-motionStart.X)*eased),
            (int)Math.Round(motionStart.Y+(motionEnd.Y-motionStart.Y)*eased));
        return p >= 1;
    }
    private void Tick(object sender, EventArgs e)
    {
        long elapsed = animation.ElapsedMilliseconds;
        if (phase == "walking" && AdvanceMotion((double)elapsed/motionDuration)) ShowConfirmation();
        else if (phase == "eat" && elapsed >= 650)
        {
            RemoveToken(); SetPhase("chew", "chew", "chew", false);
        }
        else if (phase == "chew" && elapsed >= 1000) SetPhase("burp", "burp", "burp", false);
        else if (phase == "burp" && elapsed >= voice.Duration("burp",1550)) SetPhase("laugh", "laugh", "laugh", false);
        else if (phase == "laugh" && elapsed >= Math.Max(SpriteClip.Get("laugh").Duration,voice.Duration("laugh",2750)))
            SetPhase("crouch", "crouch", "depart", false);
        else if (phase == "crouch" && elapsed >= 160)
        {
            tripScreen = Screen.FromControl(this).Bounds;
            offscreen = new Point(tripScreen.Right + Width + 12, Top);
            int duration = (int)Math.Max(voice.Duration("depart",1500), Math.Min(2300, (offscreen.X-Left)/1000.0*1000));
            StartMotion("runout", offscreen, duration, null);
        }
        else if (phase == "runout" && AdvanceMotion((double)elapsed/motionDuration))
        {
            SetPhase("offscreen", "run", null, false); Hide();
        }
        else if (phase == "offscreen" && elapsed >= 450)
        {
            returnCuePlayed=false;returnCueTime.Reset();
            StartMotion("runin", home, (int)Math.Max(850, Math.Min(1900, Math.Abs(home.X-Left)/1000.0*1000)), null); Show();
        }
        else if (phase == "runin") {
            if(!returnCuePlayed && elapsed>=motionDuration*.72){returnCuePlayed=true;returnCueTime.Restart();voice.Play("return");}
            if(AdvanceMotion((double)elapsed/motionDuration)) {
                Location=home;
                // Keep the arrival recording intact after the last movement.
                phase="arrived";SetPose("idle");if(PhaseChanged!=null)PhaseChanged(phase);
            }
        }
        else if(phase=="arrived" && returnCueTime.ElapsedMilliseconds>=voice.Duration("return",2250))Next();
        else if (phase == "cancelled" && elapsed >= 750) WalkBack();
        else if (phase == "walkback" && AdvanceMotion((double)elapsed/motionDuration)) Next();
        if (phase != "idle" || mood != "idle") Render();
    }
    internal bool BeginReview(string[] paths, bool permanent, Action<BatchSummary> callback, IDictionary<string,Rectangle> origins = null)
    {
        if (Busy) { if (bubble.Visible) bubble.Activate(); return false; }
        home = Location;
        sourcePositions=origins==null?new Dictionary<string,Rectangle>(StringComparer.OrdinalIgnoreCase):new Dictionary<string,Rectangle>(origins,StringComparer.OrdinalIgnoreCase);
        files = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        cursor = 0; erase = permanent; summary = new BatchSummary(); complete = callback;
        Show(); Next(); return true;
    }
    private void ShowBubble() { bubble.AnchorTo(Bounds); if (!bubble.Visible) bubble.Show(this); bubble.Activate(); }
    private void RemoveToken() { if (token != null) { token.Dispose(); token = null; } }
    private void Next()
    {
        voice.Stop(); bubble.Hide(); permanentArmed = false; RemoveToken();
        if (fileIcon != null) { fileIcon.Dispose(); fileIcon = null; }
        if (!Busy || cursor >= files.Length) { Finish(); return; }
        try
        {
            selected = Targets.Check(files[cursor]);
            fileIcon = DesktopTarget.Thumbnail(selected.FullName);
            int request=++targetRequest;
            string path=selected.FullName;
            Rectangle origin;
            Rectangle? captured=sourcePositions.TryGetValue(path,out origin)?(Rectangle?)origin:null;
            SetPhase("locating","mouth",null,false);
            Task.Factory.StartNew(delegate { return DesktopTarget.Locate(path) ?? captured; }).ContinueWith(delegate(Task<Rectangle?> job) {
                try {
                    if(IsDisposed || !IsHandleCreated)return;
                    BeginInvoke(new Action(delegate {
                        if(!Busy || phase!="locating" || request!=targetRequest)return;
                        try { ApproachTarget(job.Status==TaskStatus.RanToCompletion?job.Result:null); }
                        catch(Exception error){ShowFailure(error);}
                    }));
                } catch(InvalidOperationException) { }
            });
        }
        catch (Exception error) { ShowFailure(error); }
    }
    private void ApproachTarget(Rectangle? actual)
    {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (!actual.HasValue)throw new IOException("没有取得照片的原位置。请让照片在桌面或文件夹中可见，再从原图标拖给我。文件没有移动或删除。");
            targetBounds = actual.Value;
            area = Screen.FromRectangle(targetBounds).WorkingArea;
            int petX = targetBounds.Left - Width + 16;
            bool standOnRight = petX < area.Left;
            if (standOnRight) petX = targetBounds.Right - 16;
            int petY = targetBounds.Top + targetBounds.Height/2 - (int)(Height*.4);
            Point destination = new Point(Math.Max(area.Left, Math.Min(petX, area.Right-Width)),
                Math.Max(area.Top, Math.Min(petY, area.Bottom-Height)));
            StartMotion("walking", destination, WalkDuration(Location,destination), "steps");
    }
    private void ShowConfirmation()
    {
        try
        {
            selected = Targets.Check(selected.FullName); length = selected.Length; stamp = selected.LastWriteTimeUtc; created = selected.CreationTimeUtc;
            mirrored = targetBounds.Left + targetBounds.Width/2 < Left + Width/2;
            SetPhase("confirm", "point", "ask", false);
            bubble.UpdateContent("是它吗？", selected.Name, selected.FullName,
                (erase ? "永久删除（两次确认）" : "移到回收站") + " · " + (cursor+1) + " / " + files.Length, true, false);
            ShowBubble();
        }
        catch (Exception error) { ShowFailure(error); }
    }
    private FileInfo Recheck()
    {
        var current = Targets.Check(selected.FullName);
        if (current.Length != length || current.LastWriteTimeUtc != stamp || current.CreationTimeUtc != created)
            throw new IOException("文件在确认期间发生变化，请重新选择。");
        return current;
    }
    private void ConfirmCurrent()
    {
        if (!Busy || phase != "confirm") return;
        if (erase && !permanentArmed)
        {
            permanentArmed = true;
            bubble.UpdateContent("永久删除？", selected.Name, selected.FullName, "无法从回收站还原 · 再次确认", true, true);
            voice.Stop(); return;
        }
        try { Recheck(); bubble.Hide(); DeleteConfirmed(); }
        catch (Exception error) { ShowFailure(error); }
    }
    private void DeleteConfirmed()
    {
        FileInfo current;
        try
        {
            current = Recheck();
            if (erase) File.Delete(current.FullName); else Targets.Recycle(current.FullName, Handle);
            if (File.Exists(current.FullName)) throw new IOException("文件仍在原位置，操作未完成。");
        }
        catch (Exception error) { ShowFailure(error); return; }
        summary.Removed++; cursor++;
        string warning = UserData.Record(current.FullName, erase); if (warning.Length != 0) summary.Warning = warning;
        // A display failure after a successful recycle must never report the next
        // file as failed or advance the batch twice.
        try
        {
            RemoveToken();
            token = new FileToken(fileIcon, "") { Location = new Point(targetBounds.Left-18,targetBounds.Top-8) };
            token.Show(); token.PaintToken(1,false);
        }
        catch (Exception) { RemoveToken(); }
        SetPhase("eat", "eat", "eat", false);
    }
    private void CancelCurrent()
    {
        if (!Busy) { bubble.Hide(); return; }
        if (phase == "error") { bubble.Hide(); WalkBack(); return; }
        if (phase != "confirm") return;
        summary.Skipped++; cursor++; SetPhase("cancelled", "oops", null, false);
        bubble.UpdateContent("好，放过它", selected.Name, selected.FullName, "文件留在原处", false, false);
    }
    private void WalkBack()
    {
        bubble.Hide(); RemoveToken();
        StartMotion("walkback", home, WalkDuration(Location,home), "steps");
    }
    private void ShowFailure(Exception error)
    {
        summary.Failed++;
        string path = files[Math.Min(cursor,files.Length-1)]; cursor++;
        SetPhase("error", "oops", null, false);
        bubble.UpdateContent("这次没成功", Path.GetFileName(path), path, error.Message, false, false); ShowBubble();
    }
    internal void StopBatch()
    {
        if (!Busy) return;
        summary.Skipped += Math.Max(0,files.Length-cursor); Finish();
    }
    private void Finish()
    {
        voice.Stop(); bubble.Hide(); RemoveToken(); files = null; targetRequest++; Location = home; mirrored = false;
        SetPhase("idle","idle",null,false); Show(); Render();
        if (fileIcon != null) { fileIcon.Dispose(); fileIcon = null; }
        var callback = complete; complete = null;
        if (callback != null) callback(summary);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose(); bubble.Dispose(); hint.Dispose(); menu.Dispose(); RemoveToken();
            if(dragOrigin!=null)dragOrigin.Dispose();
            if (fileIcon != null) fileIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
