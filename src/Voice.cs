using System;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Collections.Generic;

internal sealed class Voice : IDisposable
{
    private SoundPlayer player;
    private Stream stream;
    private readonly Dictionary<string,SoundPlayer> players=new Dictionary<string,SoundPlayer>();
    private readonly Dictionary<string,MemoryStream> buffers=new Dictionary<string,MemoryStream>();
    internal event Action<string,bool> CueRequested;
    internal int Duration(string cue,int fallback)
    {
        using(var resource=typeof(Voice).Assembly.GetManifestResourceStream("reference."+cue+"-duration.txt"))
        {if(resource==null)return fallback;using(var reader=new StreamReader(resource)){int value;return Int32.TryParse(reader.ReadToEnd(),out value)?value:fallback;}}
    }
    internal void Prepare()
    {
        foreach(string cue in new[]{"ask","eat","chew","burp","laugh","steps","depart","return"}) {
            var resource=typeof(Voice).Assembly.GetManifestResourceStream("reference."+cue+".wav");
            if(resource==null)continue;
            var buffer=new MemoryStream();using(resource)resource.CopyTo(buffer);buffer.Position=0;
            var cached=new SoundPlayer(buffer);cached.Load();buffers[cue]=buffer;players[cue]=cached;
        }
    }
    internal bool Enabled = true;
    internal string RequestedCue { get; private set; }
    private const string Alias = "dragon_helper_cue";
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, IntPtr result, int length, IntPtr window);
    internal void Play(string cue, bool loop = false)
    {
        Stop();
        RequestedCue = cue;
        if(CueRequested!=null)CueRequested(cue,loop);
        if (!Enabled) return;
        try
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DragonFileHelperAssets");
            string wav = Path.Combine(root, cue + ".wav"), mp3 = Path.Combine(root, cue + ".mp3");
            if (File.Exists(wav)) { player = new SoundPlayer(wav); player.Load(); if (loop) player.PlayLooping(); else player.Play(); return; }
            if (File.Exists(mp3) && mciSendString("open \"" + mp3 + "\" type mpegvideo alias " + Alias, IntPtr.Zero, 0, IntPtr.Zero) == 0)
            { mciSendString("play " + Alias + (loop ? " repeat" : ""), IntPtr.Zero, 0, IntPtr.Zero); return; }
            SoundPlayer cached;
            if(players.TryGetValue(cue,out cached)){if(loop)cached.PlayLooping();else cached.Play();return;}
            stream = typeof(Voice).Assembly.GetManifestResourceStream("reference." + cue + ".wav");
            if (stream != null) { player = new SoundPlayer(stream); player.Load(); if (loop) player.PlayLooping(); else player.Play(); }
            // Missing original audio stays silent; never substitute TTS or synthetic laughter.
        }
        catch (Exception) { Stop(); }
    }
    internal void Stop()
    {
        RequestedCue = null;
        if(CueRequested!=null)CueRequested(null,false);
        foreach(var cached in players.Values)cached.Stop();
        mciSendString("close " + Alias, IntPtr.Zero, 0, IntPtr.Zero);
        if (player != null) { player.Stop(); player.Dispose(); player = null; }
        if (stream != null) { stream.Dispose(); stream = null; }
    }
    public void Dispose() { Stop();foreach(var cached in players.Values)cached.Dispose();foreach(var buffer in buffers.Values)buffer.Dispose();players.Clear();buffers.Clear(); }
}
