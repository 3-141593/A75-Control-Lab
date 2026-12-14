using System;
using System.IO;
using System.Media;
using System.Linq;
using NAudio.Wave;
using NAudio.Vorbis;

namespace WpfApp.Components;

internal sealed class A75NotificationSound : IDisposable
{
    internal const string WindowsFallback = "windows:system";
    internal static string Folder => Path.Combine(Program.APP_DIR, "Notification Sounds");
    private SoundPlayer? player;
    private Stream? audio;
    internal static void EnsureFolder() => Directory.CreateDirectory(Folder);
    internal static bool Supported(string path) => new[]{".wav",".mp3",".ogg",".oga",".flac",".m4a",".aac",".wma",".aiff",".aif"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    internal static string[] Files()
    {
        EnsureFolder();
        return Directory.EnumerateFiles(Folder).Where(Supported).OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private static MemoryStream Read(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            using var embedded = typeof(A75NotificationSound).Assembly.GetManifestResourceStream("A75.Confirmation.wav")
                ?? throw new IOException("Built-in chime missing.");
            var data = new MemoryStream(); embedded.CopyTo(data); data.Position=0; return data;
        }
        if(!Supported(path))throw new IOException("Unsupported audio format.");
        if(new FileInfo(path).Length>10*1024*1024)throw new IOException("Choose an audio file smaller than 10 MB.");
        // Decode short notification clips to PCM in memory, close the source
        // before playback, and retain SoundPlayer's known-good WAV output.
        // Vorbis has a dedicated decoder; Windows Media Foundation handles
        // MP3, FLAC, AAC, WMA and other installed codecs.
        string ext=Path.GetExtension(path).ToLowerInvariant();
        using WaveStream reader = ext switch {
            ".ogg" or ".oga" => new VorbisWaveReader(path),
            ".wav" => new WaveFileReader(path),
            ".aiff" or ".aif" => new AiffFileReader(path),
            _ => new MediaFoundationReader(path)
        };
        var pcm=new NAudio.Wave.SampleProviders.SampleToWaveProvider16(reader.ToSampleProvider());
        using var wav=new MemoryStream();
        using(var writer=new WaveFileWriter(wav,pcm.WaveFormat))
        {
            byte[] buffer=new byte[8192]; int total=0;
            int limit=Math.Min(20*1024*1024,pcm.WaveFormat.AverageBytesPerSecond*10);
            limit-=limit%pcm.WaveFormat.BlockAlign;
            while(total<limit)
            {
                int want=Math.Min(buffer.Length,limit-total);want-=want%pcm.WaveFormat.BlockAlign;
                if(want<=0)break;
                int n=pcm.Read(buffer,0,want);if(n==0)break;
                writer.Write(buffer,0,n);total+=n;
            }
            if(total==0)throw new IOException("Audio file contains no playable samples.");
        }
        return new MemoryStream(wav.ToArray());
    }
    internal static void Validate(string path)
    {
        if(path==WindowsFallback)return;
        using var stream=Read(path); using var test=new SoundPlayer(stream){LoadTimeout=1500}; test.Load();
    }
    internal void Play(string path)
    {
        Dispose();
        if(path==WindowsFallback) { SystemSounds.Asterisk.Play(); return; }
        audio=Read(path);
        player=new SoundPlayer(audio){LoadTimeout=1500};
        player.Load(); player.Play();
    }
    public void Dispose()
    {
        try { player?.Stop(); } catch { }
        player?.Dispose(); player=null; audio?.Dispose(); audio=null;
    }
}
