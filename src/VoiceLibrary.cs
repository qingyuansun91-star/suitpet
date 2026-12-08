using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NAudio.Wave;

namespace SuitPet;

/// <summary>一条语音：要么来自磁盘文件（Path），要么来自 exe 内置资源（Data）。</summary>
public sealed record Voice(string Title, string? Path, byte[]? Data)
{
    public string Key => Path ?? ("embed:" + Title);
}

/// <summary>
/// 语音库。优先级：
///   1. pet.json 里 VoicesDir 指定的目录（作者/用户自己的素材）
///   2. exe 同目录的 voices 文件夹
///   3. 都没有时，用内置在 exe 里的那套（保证下载即用）
/// 文件名（或内置清单里的 title）就是气泡里显示的台词。
/// </summary>
public static class VoiceLibrary
{
    private static readonly string[] Exts = { ".mp3", ".wav", ".m4a", ".aac", ".ogg" };
    private static readonly Regex Prefix = new(@"^\s*\d+\s*[_\-\.\s]*", RegexOptions.Compiled);

    public static List<Voice> Items { get; private set; } = new();
    public static string? Dir { get; private set; }
    public static bool UsingEmbedded { get; private set; }

    public static void Refresh(string? dir)
    {
        var roots = new List<string>();
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir)) roots.Add(dir);
        var local = Path.Combine(AppContext.BaseDirectory, "voices");
        if (Directory.Exists(local)) roots.Add(local);

        var list = new List<Voice>();
        string? usedDir = null;

        foreach (var r in roots)
        {
            try
            {
                foreach (var f in Directory.GetFiles(r).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    if (!Exts.Contains(Path.GetExtension(f).ToLowerInvariant())) continue;
                    var title = Prefix.Replace(Path.GetFileNameWithoutExtension(f), "").Trim();
                    if (title.Length == 0) title = Path.GetFileNameWithoutExtension(f);
                    list.Add(new Voice(title, f, null));
                }
            }
            catch { }
            if (list.Count > 0) { usedDir = r; break; }
        }

        UsingEmbedded = list.Count == 0;
        if (UsingEmbedded) LoadEmbedded(list);

        Items = list;
        Dir = usedDir;
    }

    /// <summary>把打包进 exe 的语音读出来（没有外部素材时的兜底）。</summary>
    private static void LoadEmbedded(List<Voice> list)
    {
        try
        {
            var asm = typeof(VoiceLibrary).Assembly;
            using var idx = asm.GetManifestResourceStream("SuitPet.voices.index.json");
            if (idx == null) return;

            using var sr = new StreamReader(idx, Encoding.UTF8);
            var entries = JsonSerializer.Deserialize<List<IndexEntry>>(sr.ReadToEnd(), ConfigStore.JsonOpt);
            if (entries == null) return;

            foreach (var e in entries)
            {
                if (string.IsNullOrWhiteSpace(e.file) || string.IsNullOrWhiteSpace(e.title)) continue;
                using var s = asm.GetManifestResourceStream("SuitPet.voices." + e.file);
                if (s == null) continue;
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                list.Add(new Voice(e.title, null, ms.ToArray()));
            }
        }
        catch { }
    }

    private sealed class IndexEntry
    {
        public string file { get; set; } = "";
        public string title { get; set; } = "";
    }

    public static Voice? PickRandom()
    {
        if (Items.Count == 0) return null;
        return Items[Random.Shared.Next(Items.Count)];
    }

    /// <summary>被粥桶追的时候喊的几句。</summary>
    private static readonly string[] PanicKeywords =
    {
        "我要去死了",
        "赶尽杀绝",
        "态度能不能好一点",
    };

    public static Voice? PickPanic()
    {
        var list = Items.Where(v => PanicKeywords.Any(k => v.Title.Contains(k))).ToList();
        if (list.Count == 0) return null;
        return list[Random.Shared.Next(list.Count)];
    }
}

/// <summary>
/// 用 NAudio 播放：每条语音在启动时就解码成 PCM 放进内存，
/// 点击时新建一个独立的输出流播它——所以同时点几下就真的同时响，互不打断。
/// （WPF 的 MediaPlayer 底层会限制并发，开不了多个，所以换掉了。）
/// </summary>
public static class VoicePlayer
{
    private sealed class Clip
    {
        public byte[] Pcm = Array.Empty<byte>();
        public WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
    }

    private const int MaxConcurrent = 10;

    private static readonly Dictionary<string, Clip> Clips = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<WaveOutEvent> Playing = new();

    private static readonly string LogPath = Path.Combine(AppContext.BaseDirectory, "voice.log");

    // 默认不写日志：只有设了 SUITPET_DEBUG=1 时才记录，且文件超过 256KB 就不再追加
    private static readonly bool DebugOn =
        Environment.GetEnvironmentVariable("SUITPET_DEBUG") == "1";

    private static void Log(string msg)
    {
        if (!DebugOn) return;
        try
        {
            var fi = new FileInfo(LogPath);
            if (fi.Exists && fi.Length > 256 * 1024) return;
            File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {msg}{Environment.NewLine}");
        }
        catch { }
    }

    public static void Preload(IEnumerable<Voice> voices)
    {
        foreach (var v in voices) Ensure(v);
    }

    private static Clip? Ensure(Voice v)
    {
        if (Clips.TryGetValue(v.Key, out var c)) return c;
        try
        {
            // 内置资源都是 mp3，用 Mp3FileReader(Stream)；
            // 外部文件可能是 wav/m4a，用 AudioFileReader(路径) 统一解码。
            WaveStream reader = v.Data != null
                ? new Mp3FileReader(new MemoryStream(v.Data))
                : new AudioFileReader(v.Path!);

            using (reader)
            {
                var ms = new MemoryStream();
                reader.CopyTo(ms);
                var clip = new Clip { Pcm = ms.ToArray(), Format = reader.WaveFormat };
                Clips[v.Key] = clip;
                Log($"READY {v.Title} ({clip.Pcm.Length / 1024}KB)");
                return clip;
            }
        }
        catch (Exception ex)
        {
            Log("ERR " + v.Title + " " + ex.Message);
            return null;
        }
    }

    public static void Play(Voice v)
    {
        var clip = Ensure(v);
        if (clip == null) return;

        try
        {
            lock (Playing)
            {
                while (Playing.Count >= MaxConcurrent)
                {
                    var old = Playing[0];
                    Playing.RemoveAt(0);
                    try { old.Stop(); old.Dispose(); } catch { }
                }
            }

            var raw = new RawSourceWaveStream(new MemoryStream(clip.Pcm), clip.Format);
            var wo = new WaveOutEvent();
            wo.Init(raw);
            wo.PlaybackStopped += (_, __) =>
            {
                try { wo.Dispose(); raw.Dispose(); } catch { }
                lock (Playing) { Playing.Remove(wo); }
            };
            lock (Playing) { Playing.Add(wo); }
            wo.Play();
            Log("PLAY " + v.Title + $" (共 {Playing.Count} 路同时播)");
        }
        catch (Exception ex)
        {
            Log("ERR play " + ex.Message);
        }
    }

    public static void StopAll()
    {
        lock (Playing)
        {
            foreach (var wo in Playing) { try { wo.Stop(); wo.Dispose(); } catch { } }
            Playing.Clear();
        }
    }
}
