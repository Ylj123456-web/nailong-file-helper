using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed class MotionRecorder : IDisposable
{
    private readonly DesktopPet pet;
    private readonly Timer timer=new Timer{Interval=33};
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private int index;
    private readonly string root=Path.Combine(Environment.CurrentDirectory,"motion-preview");
    internal MotionRecorder(DesktopPet source)
    {
        pet=source;Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root,"frames.tsv"),"");
        File.WriteAllText(Path.Combine(root,"cues.tsv"),"");
        pet.CueRequested+=RecordCue;
        var screen=Screen.FromControl(pet).Bounds;
        File.WriteAllText(Path.Combine(root,"viewport.txt"),String.Join(" ",new[]{screen.Left,screen.Top,screen.Right,screen.Bottom,pet.Left,pet.Top}));
        timer.Tick+=delegate{Capture();};timer.Start();Capture();
    }
    private void Capture()
    {
        string id=index.ToString("D4");index++;
        using(var image=pet.Snapshot())image.Save(Path.Combine(root,id+"-pet.png"));
        var token=Application.OpenForms.OfType<FileToken>().FirstOrDefault(f=>f.Visible);
        if(token!=null)using(var image=token.Snapshot())image.Save(Path.Combine(root,id+"-token.png"));
        if(pet.Bubble.Visible)
        {
            using(var image=new Bitmap(pet.Bubble.Width,pet.Bubble.Height))
            {pet.Bubble.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save(Path.Combine(root,id+"-bubble.png"));}
        }
        var b=pet.Bubble;
        var original=Application.OpenForms.OfType<OriginalPhotoSurface>().FirstOrDefault(f=>f.Visible);
        if(original!=null)using(var image=original.Snapshot())image.Save(Path.Combine(root,id+"-original.png"));
        File.AppendAllText(Path.Combine(root,"frames.tsv"),String.Join("\t",new[]{id,clock.ElapsedMilliseconds.ToString(),pet.Left.ToString(),pet.Top.ToString(),pet.Visible?"1":"0",pet.Phase,
            token==null?"0":"1",token==null?"0":token.Left.ToString(),token==null?"0":token.Top.ToString(),b.Visible?"1":"0",b.Left.ToString(),b.Top.ToString(),original==null?"0":"1",original==null?"0":original.Left.ToString(),original==null?"0":original.Top.ToString()})+Environment.NewLine);
    }
    private void RecordCue(string cue,bool loop){File.AppendAllText(Path.Combine(root,"cues.tsv"),clock.ElapsedMilliseconds+"\t"+(cue??"stop")+"\t"+(loop?"1":"0")+Environment.NewLine);}
    public void Dispose(){Capture();pet.CueRequested-=RecordCue;timer.Dispose();}
}
