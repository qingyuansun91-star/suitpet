using System;
using System.Diagnostics;
using System.IO;

namespace SuitPet;

/// <summary>桌面快捷方式：首次运行自动建一个，也可以从控制台手动补建。</summary>
public static class Shortcuts
{
    public const string ShortcutName = "孙笑川桌宠";

    public static string DesktopPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ShortcutName + ".lnk");

    public static string ExePath
    {
        get
        {
            var p = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(p)) return p;
            try { return Process.GetCurrentProcess().MainModule!.FileName!; }
            catch { return Path.Combine(AppContext.BaseDirectory, "SuitPet.exe"); }
        }
    }

    /// <summary>创建桌面快捷方式；已存在且 force=false 时直接返回 true。</summary>
    public static bool Ensure(bool force)
    {
        try
        {
            var lnk = DesktopPath;
            if (!force && File.Exists(lnk)) return true;

            var exe = ExePath;
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return false;

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic sc = shell.CreateShortcut(lnk);
            sc.TargetPath = exe;
            sc.WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory;
            sc.IconLocation = exe + ",0";
            sc.Description = "孙笑川桌宠：满屏乱走、会说台词";
            sc.Save();

            return File.Exists(lnk);
        }
        catch
        {
            return false;
        }
    }
}
