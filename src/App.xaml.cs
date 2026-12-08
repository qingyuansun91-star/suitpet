using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;

namespace SuitPet;

public partial class App : Application
{
    private const string MutexName = @"Local\SuitPet.SingleInstance";
    private const string ShowEventName = @"Local\SuitPet.ShowConsole";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private Thread? _listener;
    private readonly List<PetWindow> _pets = new();
    private ConsoleWindow? _console;
    private PorridgeWindow? _porridge;
    private System.IO.FileSystemWatcher? _watcher;

    public bool HasPorridge => _porridge != null;

    public PetConfig CurrentConfig => _cfg;

    /// <summary>让第一只桌宠把这句话显示出来（控制台用）。</summary>
    public void ShowCaptionOnPets(string text)
    {
        if (_pets.Count > 0) _pets[0].ShowCaptionExternal(text);
    }

    /// <summary>召唤 / 收回小米粥桶。</summary>
    public void TogglePorridge()
    {
        if (_porridge != null)
        {
            _porridge.Close();
            _porridge = null;
            PorridgeState.Exists = false;
            PorridgeState.Dragging = false;
            return;
        }
        _porridge = new PorridgeWindow();
        _porridge.Closed += (_, __) =>
        {
            _porridge = null;
            PorridgeState.Exists = false;
            PorridgeState.Dragging = false;
        };
        _porridge.Show();
        _console?.RaiseToTop();   // 别让桶盖住控制台
    }
    private PetConfig _cfg = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(false, MutexName);
        bool owned;
        try
        {
            owned = _mutex.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            // 上一个实例崩溃时没释放，这里接手继续跑，而不是永远起不来
            owned = true;
        }

        if (!owned)
        {
            // 已经有实例在跑：只是把它的控制台叫出来，不再多开一只
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
            _mutex.Dispose();
            _mutex = null;
            Shutdown();
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        StartListener();
        StartWatcher();

        _cfg = ConfigStore.Load();

        // 首次运行：自动在桌面建一个带图标的快捷方式（只建一次，用户删了不会再塞回来）
        if (!_cfg.ShortcutCreated && Shortcuts.Ensure(force: false))
        {
            _cfg.ShortcutCreated = true;
            ConfigStore.Save(_cfg);
        }

        VoiceLibrary.Refresh(_cfg.VoicesDir);
        VoicePlayer.Preload(VoiceLibrary.Items);
        ApplyConfig();
        ShowConsole();
    }

    private void StartWatcher()
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(ConfigStore.FilePath)!;
            _watcher = new System.IO.FileSystemWatcher(dir, System.IO.Path.GetFileName(ConfigStore.FilePath))
            {
                NotifyFilter = System.IO.NotifyFilters.LastWrite | System.IO.NotifyFilters.Size,
                EnableRaisingEvents = true,
            };

            // 用 200ms 防抖代替在 UI 线程上 Sleep：编辑器存一次可能触发好几个事件
            var debounce = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(200),
            };
            debounce.Tick += (_, __) => { debounce.Stop(); ApplyConfig(); };

            _watcher.Changed += (_, __) => Dispatcher.BeginInvoke(new Action(() =>
            {
                debounce.Stop();
                debounce.Start();
            }));
        }
        catch { /* 监视失败不影响运行 */ }
    }

    private void StartListener()
    {
        _listener = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    if (!_showEvent!.WaitOne()) continue;
                    Dispatcher.Invoke(ShowConsole);
                }
                catch { break; }
            }
        })
        { IsBackground = true };
        _listener.Start();
    }

    public void ShowConsole()
    {
        if (_console == null || !_console.IsLoaded)
        {
            _console = new ConsoleWindow();
            _console.Closed += (_, __) => _console = null;
        }
        if (!_console.IsVisible) _console.Show();
        if (_console.WindowState == WindowState.Minimized) _console.WindowState = WindowState.Normal;
        _console.Activate();
    }

    /// <summary>按 pet.json 同步桌宠数量与外观（保存后立即调用）。</summary>
    public void ApplyConfig()
    {
        _cfg = ConfigStore.Load();
        VoiceLibrary.Refresh(_cfg.VoicesDir);
        VoicePlayer.Preload(VoiceLibrary.Items);
        int want = Math.Clamp(_cfg.Count, 1, 12);

        while (_pets.Count > want)
        {
            var p = _pets[^1];
            _pets.RemoveAt(_pets.Count - 1);
            p.Close();
        }

        foreach (var p in _pets) p.ApplyConfig(_cfg);

        while (_pets.Count < want)
        {
            var w = new PetWindow(_cfg, _pets.Count);
            _pets.Add(w);
            w.Show();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _watcher?.Dispose(); } catch { }
        try { _showEvent?.Dispose(); } catch { }
        try { VoicePlayer.StopAll(); } catch { }
        try { _mutex?.ReleaseMutex(); } catch { }
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
