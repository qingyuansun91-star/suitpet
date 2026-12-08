using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SuitPet;

public partial class ConsoleWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private PetConfig _cfg;

    /// <summary>把控制台重新提到所有置顶窗口之上（桌宠、粥桶都写着 TOPMOST）。</summary>
    public void RaiseToTop()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        RaiseToTop();
    }

    public ConsoleWindow()
    {
        InitializeComponent();
        _cfg = ConfigStore.Load();

        CountSlider.Value = Math.Clamp(_cfg.Count, 1, 12);
        DelaySlider.Value = Math.Clamp(_cfg.DefaultDelaySeconds, 1, 120);
        HoldSlider.Value = Math.Clamp(_cfg.DefaultHoldSeconds, 1, 30);
        SpeedSlider.Value = Math.Clamp(_cfg.Speed, 10, 300);
        ScaleSlider.Value = Math.Clamp(_cfg.Scale, 0.2, 1.2);
        LinesBox.Text = string.Join(Environment.NewLine, (_cfg.Lines ?? new()).Where(l => !string.IsNullOrWhiteSpace(l)));

        CountSlider.ValueChanged += (_, __) => RefreshLabels();
        DelaySlider.ValueChanged += (_, __) => RefreshLabels();
        HoldSlider.ValueChanged += (_, __) => RefreshLabels();
        SpeedSlider.ValueChanged += (_, __) => RefreshLabels();
        ScaleSlider.ValueChanged += (_, __) => RefreshLabels();
        RefreshLabels();

        SaveBtn.Click += (_, __) => Save();
        CloseBtn.Click += (_, __) => Close();
        if (ExitPanelBtn != null) ExitPanelBtn.Click += (_, __) => Close();
        if (ShortcutBtn != null)
        {
            ShortcutBtn.Click += (_, __) =>
            {
                bool ok = Shortcuts.Ensure(force: true);
                StatusText.Text = ok ? "桌面图标已创建" : "创建失败";
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                t.Tick += (_, __) => { t.Stop(); StatusText.Text = ""; };
                t.Start();
            };
        }
        QuitBtn.Click += (_, __) => Application.Current.Shutdown();

        // 自绘标题栏：按住拖窗口
        TitleBar.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        };

        var app = Application.Current as App;
        PorridgeBtn.Content = app?.HasPorridge == true ? "收回小米粥" : "召唤100℃小米粥";
        PorridgeBtn.Click += (_, __) =>
        {
            (Application.Current as App)?.TogglePorridge();
            PorridgeBtn.Content = (Application.Current as App)?.HasPorridge == true ? "收回小米粥" : "召唤100℃小米粥";
        };

        // 语音列表
        VoiceLibrary.Refresh((Application.Current as App)?.CurrentConfig.VoicesDir);
        FillVoices();
        PlayVoiceBtn.Click += (_, __) => PlaySelected();
        ReloadVoiceBtn.Click += (_, __) =>
        {
            VoiceLibrary.Refresh((Application.Current as App)?.CurrentConfig.VoicesDir);
            FillVoices();
        };
    }

    private void FillVoices()
    {
        VoiceBox.Items.Clear();
        foreach (var v in VoiceLibrary.Items) VoiceBox.Items.Add(v.Title);
        if (VoiceBox.Items.Count > 0) VoiceBox.SelectedIndex = 0;
        PlayVoiceBtn.IsEnabled = VoiceBox.Items.Count > 0;
        VoiceBox.ToolTip = VoiceLibrary.Dir ?? "（没找到语音目录）";
    }

    private void PlaySelected()
    {
        int i = VoiceBox.SelectedIndex;
        if (i < 0 || i >= VoiceLibrary.Items.Count) return;
        var v = VoiceLibrary.Items[i];
        VoicePlayer.Play(v);
        (Application.Current as App)?.ShowCaptionOnPets(v.Title);
    }

    private void RefreshLabels()
    {
        CountText.Text = ((int)CountSlider.Value).ToString();
        DelayText.Text = ((int)DelaySlider.Value) + "s";
        HoldText.Text = ((int)HoldSlider.Value) + "s";
        SpeedText.Text = ((int)SpeedSlider.Value).ToString();
        ScaleText.Text = ScaleSlider.Value.ToString("0.00");
    }

    private void Save()
    {
        var cfg = ConfigStore.Load();
        cfg.Count = (int)CountSlider.Value;
        cfg.DefaultDelaySeconds = (int)DelaySlider.Value;
        cfg.DefaultHoldSeconds = (int)HoldSlider.Value;
        cfg.Speed = (int)SpeedSlider.Value;
        cfg.Scale = Math.Round(ScaleSlider.Value, 2);

        var lines = LinesBox.Text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
        if (lines.Count == 0) lines.Add("……");

        // 控制台是按「一行一句」编辑的，会覆盖掉 pet.json 里手写的 Script（逐句节奏）
        cfg.Lines = lines;
        cfg.Script = null;

        ConfigStore.Save(cfg);
        _cfg = cfg;
        StatusText.Text = "已保存";
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        timer.Tick += (_, __) => { timer.Stop(); StatusText.Text = ""; };
        timer.Start();

        (Application.Current as App)?.ApplyConfig();
    }
}
