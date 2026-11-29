using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

// Built-in artwork contains actual decoded reference pixels, never redrawn art.
internal sealed class SpriteClip
{
    internal Image Atlas;
    internal int Width, Height, Columns = 1, Count = 1, Fps = 20;
    internal int Duration { get { return Count * 1000 / Fps; } }
    private static readonly Dictionary<string, SpriteClip> Cache = new Dictionary<string, SpriteClip>();
    private readonly Dictionary<string, Bitmap[]> frames = new Dictionary<string, Bitmap[]>();
    internal void Prepare(Size size) { Frames(size,false); Frames(size,true); }
    private Bitmap[] Frames(Size size, bool mirrored)
    {
        string key=size.Width+"x"+size.Height+":"+mirrored;
        Bitmap[] result;if(frames.TryGetValue(key,out result))return result;
        result=new Bitmap[Count];
        float scale=Math.Min((float)size.Width/Width,(float)size.Height/Height);
        int w=(int)(Width*scale),h=(int)(Height*scale);
        for(int i=0;i<Count;i++) {
            var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(image)) {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.DrawImage(Atlas,new Rectangle((size.Width-w)/2,size.Height-h,w,h),new Rectangle(i%Columns*Width,i/Columns*Height,Width,Height),GraphicsUnit.Pixel);
            }
            if(mirrored)image.RotateFlip(RotateFlipType.RotateNoneFlipX);
            result[i]=image;
        }
        frames[key]=result;return result;
    }
    internal static SpriteClip Get(string mood)
    {
        SpriteClip clip;
        if (Cache.TryGetValue(mood, out clip)) return clip;
        clip = new SpriteClip();
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DragonFileHelperAssets");
        string file = Path.Combine(root, mood + ".png");
        try
        {
            if (File.Exists(file))
            {
                using (var image = Image.FromFile(file)) clip.Atlas = new Bitmap(image);
                string meta = Path.Combine(root, mood + ".txt");
                if (File.Exists(meta)) clip.ReadMeta(File.ReadAllText(meta));
                else { clip.Width = clip.Atlas.Width; clip.Height = clip.Atlas.Height; }
            }
            else LoadBuiltIn(clip, mood);
        }
        catch (Exception)
        {
            if (clip.Atlas != null) clip.Atlas.Dispose();
            LoadBuiltIn(clip, mood);
        }
        Cache[mood] = clip;
        return clip;
    }
    private static void LoadBuiltIn(SpriteClip clip, string mood)
    {
        var assembly = typeof(SpriteClip).Assembly;
        using (var stream = assembly.GetManifestResourceStream("reference." + mood + ".png"))
        using (var image = Image.FromStream(stream)) clip.Atlas = new Bitmap(image);
        using (var stream = assembly.GetManifestResourceStream("reference." + mood + ".txt"))
        using (var reader = new StreamReader(stream)) clip.ReadMeta(reader.ReadToEnd());
    }
    private void ReadMeta(string text)
    {
        string[] parts = text.Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Width = Int32.Parse(parts[0]); Height = Int32.Parse(parts[1]); Columns = Int32.Parse(parts[2]); Count = Int32.Parse(parts[3]); Fps = Int32.Parse(parts[4]);
        if (Width < 1 || Height < 1 || Columns < 1 || Count < 1 || Fps < 1 || Fps > 120 ||
            (long)Width * Columns > Atlas.Width || (long)Height * ((Count + Columns - 1) / Columns) > Atlas.Height)
            throw new InvalidDataException("Invalid sprite atlas metadata.");
    }
    internal int FrameAt(double elapsed,bool loop)
    {
        int frame = Math.Max(0, (int)(elapsed * Fps));
        return loop ? frame % Count : Math.Min(frame, Count - 1);
    }
    internal void Draw(Graphics graphics, Rectangle bounds, double elapsed, bool loop, bool mirrored = false)
    {
        int frame=FrameAt(elapsed,loop);
        graphics.DrawImageUnscaled(Frames(bounds.Size,mirrored)[frame],bounds.Location);
    }
}

internal sealed class Dragon : Control
{
    internal string Mood;
    private readonly Timer timer = new Timer { Interval = 50 };
    private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    internal Dragon(string mood)
    {
        Mood = mood; DoubleBuffered = true;
        timer.Tick += delegate { Invalidate(); }; timer.Start();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        SpriteClip.Get(Mood).Draw(e.Graphics, ClientRectangle, clock.Elapsed.TotalSeconds, true);
    }
    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}
