using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SuitPet;

public sealed class PetConfig
{
    public int Count { get; set; } = 1;
    public List<string>? Lines { get; set; }
    public List<ScriptEntry>? Script { get; set; }
    public double DefaultDelaySeconds { get; set; } = 15;
    public double DefaultHoldSeconds { get; set; } = 4;
    public double Speed { get; set; } = 75;
    public double Scale { get; set; } = 0.45;
    public int FrameMs { get; set; } = 110;
    public double BubbleMaxWidth { get; set; } = 360;
    public double FontSize { get; set; } = 15;
    public double MarginBottom { get; set; } = 6;
    public bool Shuffle { get; set; }
    public bool StartFacingRight { get; set; }
    /// <summary>语音片段所在目录；为空则用程序目录下的 voices。</summary>
    public string? VoicesDir { get; set; }

    /// <summary>是否已经自动建过桌面快捷方式（只建一次，避免删了又被塞回来）。</summary>
    public bool ShortcutCreated { get; set; }
}

public sealed class ScriptEntry
{
    public string Text { get; set; } = "";
    public double? Delay { get; set; }
    public double? Hold { get; set; }
}

public sealed record PetLine(string Text, double Delay, double Hold);

public static class ConfigStore
{
    public static readonly JsonSerializerOptions JsonOpt = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "pet.json");

    public static PetConfig Load()
    {
        try
        {
            if (!File.Exists(FilePath)) { var d = Defaults(); Save(d); return d; }
            var cfg = JsonSerializer.Deserialize<PetConfig>(File.ReadAllText(FilePath), JsonOpt) ?? Defaults();
            cfg.Count = Math.Clamp(cfg.Count, 1, 12);
            if (cfg.Scale <= 0.05 || cfg.Scale > 2) cfg.Scale = 0.45;
            if (cfg.Speed <= 0 || cfg.Speed > 600) cfg.Speed = 75;
            if (cfg.FrameMs < 30 || cfg.FrameMs > 2000) cfg.FrameMs = 110;
            if (cfg.DefaultDelaySeconds < 0.5) cfg.DefaultDelaySeconds = 15;
            if (cfg.DefaultHoldSeconds < 0.5) cfg.DefaultHoldSeconds = 4;
            if (cfg.Lines is { Count: > 500 }) cfg.Lines = cfg.Lines.Take(500).ToList();
            return cfg;
        }
        catch
        {
            return Defaults();
        }
    }

    public static void Save(PetConfig cfg) =>
        File.WriteAllText(FilePath, JsonSerializer.Serialize(cfg, JsonOpt));

    public static PetConfig Defaults() => new()
    {
        Count = 1,
        Lines = new List<string>
        {
            "今天也要好好干活。",
            "桌面上的东西是不是越来越多了？",
            "别点了，我不会消失的。",
            "要不要摸摸鱼？",
            "我这条领带是新的。",
        },
        // 留空 = 用程序目录下的 voices 文件夹（不要把本机路径写进配置）
        VoicesDir = null,
    };

    /// <summary>把配置展开成运行用的台词序列。</summary>
    public static List<PetLine> ToLines(PetConfig cfg)
    {
        var list = new List<PetLine>();
        if (cfg.Script is { Count: > 0 })
        {
            foreach (var s in cfg.Script.Where(s => !string.IsNullOrWhiteSpace(s.Text)))
                list.Add(new PetLine(s.Text, s.Delay ?? cfg.DefaultDelaySeconds, s.Hold ?? cfg.DefaultHoldSeconds));
        }
        else if (cfg.Lines is { Count: > 0 })
        {
            foreach (var t in cfg.Lines.Where(t => !string.IsNullOrWhiteSpace(t)))
                list.Add(new PetLine(t, cfg.DefaultDelaySeconds, cfg.DefaultHoldSeconds));
        }
        if (list.Count == 0) list.Add(new PetLine("……", 20, 3));
        return list;
    }
}
