using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

// Test-only stand-in for the pre-existing Explorer/desktop photo. Created by
// the harness before a drop, never by the production application's file logic.
internal sealed class OriginalPhotoSurface : LayeredWindow
{
    private Bitmap photo;
    private string path="";
    private bool lastExists;
    private readonly Timer timer=new Timer{Interval=50};
    internal bool NativeDragEnabled, NativeDragStarted;
    internal DragDropEffects NativeDropResult;
    internal Rectangle PhotoBounds {get{return new Rectangle(Left+10,Top+8,80,80);}}
    internal OriginalPhotoSurface()
    {
        Text="QA original photo";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;Location=new Point(850,330);ClientSize=new Size(100,112);
        Shown+=delegate{PaintPhoto();};
        MouseDown+=delegate(object sender,MouseEventArgs e){
            if(!NativeDragEnabled || e.Button!=MouseButtons.Left)return;
            NativeDragStarted=true;
            NativeDropResult=DoDragDrop(new DataObject(DataFormats.FileDrop,new[]{path}),DragDropEffects.Copy|DragDropEffects.Move|DragDropEffects.Link);
        };
        timer.Tick+=delegate{bool exists=File.Exists(path);if(exists!=lastExists)PaintPhoto();};timer.Start();
    }
    internal void SetFile(string file)
    {
        path=file;if(photo!=null)photo.Dispose();photo=DesktopTarget.Thumbnail(path);PaintPhoto();
    }
    private void PaintPhoto()
    {
        if(!IsHandleCreated)return;
        lastExists=File.Exists(path);
        var bitmap=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            if(photo!=null && lastExists)
            {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                float scale=Math.Min(80f/photo.Width,80f/photo.Height);
                int w=(int)(photo.Width*scale),h=(int)(photo.Height*scale);
                g.DrawImage(photo,new Rectangle(10+(80-w)/2,8+(80-h)/2,w,h));
                using(var font=new Font("Microsoft YaHei UI",8))
                using(var format=new StringFormat{Alignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})
                    g.DrawString(Path.GetFileName(path),font,Brushes.White,new RectangleF(0,90,100,22),format);
            }
        }
        Present(bitmap);
    }
    protected override void Dispose(bool disposing){if(disposing){timer.Dispose();if(photo!=null)photo.Dispose();}base.Dispose(disposing);}
}
