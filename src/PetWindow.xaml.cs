using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SuitPet;

public partial class PetWindow : Window
{
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

    private static List<BitmapImage>? _framesCache;
    private static readonly object FramesLock = new();

    private readonly List<BitmapImage> _frames;
    private PetConfig _cfg;
    private List<PetLine> _lines;

    private double _spriteW, _spriteH;
    private double _fx, _fy;          // 双脚落点（DIP）
    private double _tx, _ty;          // 当前随机目标
    private double _aimIn;            // 距离下次换目标的秒数
    private int _dir = -1;
    private bool _paused;
    private bool _panicking;
    private int _slideSign;
    private double _panicSayIn;

    private int _frameIndex;
    private int _lineIndex;
    private double _phaseLeft;
    private bool _showing;
    private DateTime _lastTick = DateTime.UtcNow;
    private int _dbgSec = -1;
    private readonly Random _rnd = new();
    private readonly double _delayOffset;

    private readonly DispatcherTimer _animTimer = new();
    private readonly DispatcherTimer _tickTimer = new();
    private readonly DispatcherTimer _topTimer = new();

    private static readonly bool DebugOn = Environment.GetEnvironmentVariable("SUITPET_DEBUG") == "1";

    public PetWindow(PetConfig cfg, int index)
    {
        InitializeComponent();

        _cfg = cfg;
        _lines = ConfigStore.ToLines(cfg);
        _frames = LoadFrames();
        _delayOffset = index * 3.0;

        SizeToContent = SizeToContent.Manual;
        ApplySizing();

        SourceInitialized += (_, __) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            ForceTopmost();
        };

        SizeChanged += (_, __) => Place();

        _animTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(30, _cfg.FrameMs));
        _animTimer.Tick += (_, __) =>
        {
            _frameIndex = (_frameIndex + 1) % _frames.Count;
            PetImage.Source = _frames[_frameIndex];
        };
        _animTimer.Start();

        _tickTimer.Interval = TimeSpan.FromMilliseconds(30);
        _tickTimer.Tick += (_, __) => OnTick();
        _tickTimer.Start();

        _topTimer.Interval = TimeSpan.FromSeconds(2);
        _topTimer.Tick += (_, __) => ForceTopmost();
        _topTimer.Start();

        MouseLeftButtonUp += (_, e) => { OnPetClick(); e.Handled = true; };
        MouseRightButtonUp += (_, e) => { ShowMenu(); e.Handled = true; };

        Loaded += (_, __) =>
        {
            var wa = SystemParameters.WorkArea;
            _fx = wa.Left + wa.Width / 2 + _rnd.Next(-200, 200);
            _fy = wa.Bottom - _cfg.MarginBottom - _rnd.Next(0, 120);
            _dir = _cfg.StartFacingRight ? 1 : -1;
            SetFacing(_dir > 0);
            Place();
            AimAtRandomPoint();
            _lastTick = DateTime.UtcNow;
            _phaseLeft = FirstDelay() + _delayOffset;
        };
    }

    // ---------------- 资源 ----------------
    private static List<BitmapImage> LoadFrames()
    {
        lock (FramesLock)
        {
            if (_framesCache != null) return _framesCache;
            var list = new List<BitmapImage>();
            for (int i = 0; ; i++)
            {
                try
                {
                    var bmp = new BitmapImage(new Uri($"pack://application:,,,/assets/f{i:00}.png", UriKind.Absolute));
                    bmp.Freeze();
                    list.Add(bmp);
                }
                catch { break; }
            }
            _framesCache = list;
            return list;
        }
    }

    private void ApplySizing()
    {
        _spriteW = _frames[0].PixelWidth * _cfg.Scale;
        _spriteH = _frames[0].PixelHeight * _cfg.Scale;
        PetImage.Width = _spriteW;
        PetImage.Height = _spriteH;
        Width = Math.Max(_spriteW + 8, _cfg.BubbleMaxWidth);
        Bubble.MaxWidth = _cfg.BubbleMaxWidth;
        BubbleText.FontSize = _cfg.FontSize;
        PetImage.Source ??= _frames[0];
        _animTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(30, _cfg.FrameMs));
        Reflow();
    }

    /// <summary>
    /// 自己算窗口高度（身子 + 气泡），一次定好，避免 SizeToContent 先撑开再被拉回，
    /// 那样气泡出现时人物会"往下一沉"。
    /// </summary>
    private void Reflow()
    {
        double bubbleH = 0;
        if (Bubble.Visibility == Visibility.Visible)
        {
            double wrapWidth = Math.Max(60, _cfg.BubbleMaxWidth - 36);
            BubbleText.Measure(new Size(wrapWidth, double.PositiveInfinity));
            bubbleH = BubbleText.DesiredSize.Height + 18 + 14; // 上下内边距 + 外边距
        }
        Height = Math.Ceiling(_spriteH + bubbleH);
        Place();
    }

    public void ApplyConfig(PetConfig cfg)
    {
        _cfg = cfg;
        _lines = ConfigStore.ToLines(cfg);
        ApplySizing();
        Place();
        if (_lineIndex >= _lines.Count) _lineIndex = 0;
    }

    // ---------------- 位置：以双脚为锚点 ----------------
    private void Place()
    {
        if (double.IsNaN(Height) || Height <= 0) return;
        Left = _fx - Width / 2;
        Top = _fy - Height;
    }

    private void SetFacing(bool faceRight)
    {
        PetImage.RenderTransform = new ScaleTransform(faceRight ? -1 : 1, 1);
    }

    private (double l, double r, double t, double b) Bounds()
    {
        var wa = SystemParameters.WorkArea;
        double halfW = _spriteW / 2;
        return (wa.Left + halfW,
                wa.Right - halfW,
                wa.Top + _spriteH + 4,
                wa.Bottom - _cfg.MarginBottom);
    }

    private void AimAtRandomPoint()
    {
        var (l, r, t, b) = Bounds();

        // 尽量别把目标点选在粥桶附近，否则他会一直想往那边走
        for (int i = 0; i < 12; i++)
        {
            double x = l + _rnd.NextDouble() * Math.Max(1, r - l);
            double y = t + _rnd.NextDouble() * Math.Max(1, b - t);
            if (PorridgeState.Exists)
            {
                double dx = x - PorridgeState.CX;
                double dy = (y - _spriteH * 0.5) - PorridgeState.CY;
                if (Math.Sqrt(dx * dx + dy * dy) < 560) continue;
            }
            _tx = x; _ty = y;
            _aimIn = 3.5 + _rnd.NextDouble() * 5.0;
            return;
        }

        _tx = l + _rnd.NextDouble() * Math.Max(1, r - l);
        _ty = t + _rnd.NextDouble() * Math.Max(1, b - t);
        _aimIn = 2.0;
    }

    // ---------------- 主循环 ----------------
    private void OnTick()
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min((now - _lastTick).TotalSeconds, 0.1);
        _lastTick = now;

        if (!IsLoaded || Width <= 0 || _spriteW <= 0) return;

        if (!_paused)
        {
            var (l, r, t, b) = Bounds();

            // 粥桶：拖动着靠近 -> 恐慌半径大；静止放着 -> 半径小一点，但也不靠近
            bool panic = false;
            double nx = 0, ny = 0;
            if (PorridgeState.Exists)
            {
                double px = _fx - PorridgeState.CX, py = _fy - PorridgeState.CY;
                double pd = Math.Sqrt(px * px + py * py);
                double radius = (PorridgeState.Dragging ? 430 : 280) + (_panicking ? 120 : 0);
                if (pd < radius)
                {
                    panic = true;
                    nx = pd > 0.01 ? px / pd : 1.0;
                    ny = pd > 0.01 ? py / pd : 0.0;
                }
            }

            if (panic != _panicking)
            {
                _panicking = panic;
                _slideSign = 0;
                int ms = Math.Max(25, panic ? _cfg.FrameMs / 2 : _cfg.FrameMs);
                _animTimer.Interval = TimeSpan.FromMilliseconds(ms);
            }

            if (panic)
            {
                // 被追着跑的时候隔一会儿喊一句（"我要去死了"那几句）。
                // 计时器不在状态切换时清零，否则在边界来回切换会疯狂重复。
                _panicSayIn -= dt;
                if (_panicSayIn <= 0)
                {
                    _panicSayIn = 3.2;
                    var pv = VoiceLibrary.PickPanic();
                    if (pv != null)
                    {
                        VoicePlayer.Play(pv);
                        ShowCaption(pv.Title, 2.4);
                    }
                }
            }

            if (panic)
            {
                // 恐慌：直接按"远离桶"的速度跑。撞墙不会停，而是沿墙滑，
                // 所以被逼到角落也照样能溜走。
                double step = _cfg.Speed * 12.0 * dt;
                double bx = _fx, by = _fy;
                _fx = Math.Clamp(_fx + nx * step, l, r);
                _fy = Math.Clamp(_fy + ny * step, t, b);
                double moved = Math.Sqrt(Math.Pow(_fx - bx, 2) + Math.Pow(_fy - by, 2));

                if (moved < step * 0.45)
                {
                    double tx = -ny, ty = nx;                 // 沿墙切线
                    if (_slideSign == 0)
                    {
                        // 选"跑完离桶更远"的那一侧
                        double c1x = Math.Clamp(_fx + tx * step, l, r);
                        double c1y = Math.Clamp(_fy + ty * step, t, b);
                        double c2x = Math.Clamp(_fx - tx * step, l, r);
                        double c2y = Math.Clamp(_fy - ty * step, t, b);
                        double d1 = Math.Pow(c1x - PorridgeState.CX, 2) + Math.Pow(c1y - PorridgeState.CY, 2);
                        double d2 = Math.Pow(c2x - PorridgeState.CX, 2) + Math.Pow(c2y - PorridgeState.CY, 2);
                        _slideSign = d1 >= d2 ? 1 : -1;
                    }
                    double nsx = Math.Clamp(_fx + tx * _slideSign * step, l, r);
                    double nsy = Math.Clamp(_fy + ty * _slideSign * step, t, b);
                    if (Math.Abs(nsx - _fx) + Math.Abs(nsy - _fy) < step * 0.2)
                        _slideSign = -_slideSign;             // 那边也堵住了就换向
                    _fx = nsx; _fy = nsy;
                }

                if (_fx > bx + 0.5) SetFacing(true);
                else if (_fx < bx - 0.5) SetFacing(false);

                Place();
            }
            else
            {
                double dx = _tx - _fx, dy = _ty - _fy;
                double dist = Math.Sqrt(dx * dx + dy * dy);

                _aimIn -= dt;
                if (dist < 14 || _aimIn <= 0)
                {
                    AimAtRandomPoint();
                    dx = _tx - _fx; dy = _ty - _fy;
                    dist = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
                }

                double step = _cfg.Speed * dt;
            if (dist > 0.01)
            {
                // 靠近粥桶时把行进方向"掰弯"，绕开它，
                // 而不是走到边界被硬挡住又掉头（那样看着像撞空气墙）。
                double dirx = dx / dist, diry = dy / dist;
                if (PorridgeState.Exists)
                {
                    double bx0 = _fx - PorridgeState.CX, by0 = _fy - PorridgeState.CY;
                    double bd = Math.Sqrt(bx0 * bx0 + by0 * by0);
                    double comfort = PorridgeState.Dragging ? 520 : 400;
                    if (bd < comfort && bd > 0.01)
                    {
                        double w = (comfort - bd) / comfort;      // 越近权重越大
                        double ax = bx0 / bd, ay = by0 / bd;      // 背离桶的方向
                        double nxs = dirx * (1 - w) + ax * w * 1.8;
                        double nys = diry * (1 - w) + ay * w * 1.8;
                        double len = Math.Sqrt(nxs * nxs + nys * nys);
                        if (len > 0.001) { dirx = nxs / len; diry = nys / len; }
                        // 贴着边界绕会一直蹭，干脆趁机换一个远离桶的目标
                        if (bd < comfort * 0.7) _aimIn = Math.Min(_aimIn, 0.6);
                    }
                }
                _fx += dirx * step;
                _fy += diry * step;
            }

            // 撞边夹住 + 换目标（朝屏幕内）
            bool hit = false;
            if (_fx < l) { _fx = l; hit = true; }
            if (_fx > r) { _fx = r; hit = true; }
            if (_fy < t) { _fy = t; hit = true; }
            if (_fy > b) { _fy = b; hit = true; }
            if (hit) AimAtRandomPoint();

            // 朝向跟着水平速度走（垂直移动时保持原朝向，避免抽搐）
            if (Math.Abs(dx) > 0.15 * dist)
            {
                int want = dx > 0 ? 1 : -1;
                if (want != _dir) { _dir = want; SetFacing(_dir > 0); }
            }

            Place();

            if (DebugOn && DateTime.UtcNow.Second != _dbgSec)
            {
                _dbgSec = DateTime.UtcNow.Second;
                try
                {
                    File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "pet-debug.log"),
                        $"[{DateTime.Now:HH:mm:ss}] fx={_fx:F0} fy={_fy:F0} tx={_tx:F0} ty={_ty:F0} dir={_dir}{Environment.NewLine}");
                }
                catch { }
            }
            }
        }

        // 台词节奏
        _phaseLeft -= dt;
        if (_phaseLeft <= 0)
        {
            if (_showing)
            {
                Bubble.Visibility = Visibility.Collapsed;
                _showing = false;
                Reflow();
                _lineIndex = NextIndex();
                _phaseLeft = _lines[_lineIndex].Delay;
            }
            else if (_lines.Count > 0)
            {
                ShowLine(_lineIndex);
            }
        }
    }

    private int NextIndex()
    {
        if (_lines.Count <= 1) return 0;
        if (_cfg.Shuffle) return _rnd.Next(_lines.Count);
        return (_lineIndex + 1) % _lines.Count;
    }

    private double FirstDelay() => _lines.Count > 0 ? _lines[0].Delay : 15;

    private void ShowLine(int index)
    {
        if (index < 0 || index >= _lines.Count) return;
        ShowCaption(_lines[index].Text, Math.Max(0.5, _lines[index].Hold));
    }

    /// <summary>只负责把一句话显示在气泡里。</summary>
    private void ShowCaption(string text, double hold)
    {
        BubbleText.Text = text;
        Bubble.Visibility = Visibility.Visible;
        _showing = true;
        _phaseLeft = Math.Max(0.5, hold);
        Reflow();
    }

    /// <summary>给控制台用：直接显示某句台词。</summary>
    public void ShowCaptionExternal(string text) => ShowCaption(text, 4.0);

    /// <summary>点他：随机播一条语音，气泡显示那句话；没有语音就退回纯文本。</summary>
    private void OnPetClick()
    {
        var v = VoiceLibrary.PickRandom();
        if (v == null)
        {
            SayRandom();
            return;
        }
        VoicePlayer.Play(v);
        ShowCaption(v.Title, 3.8);
    }

    private void SayRandom()
    {
        if (_lines.Count == 0) return;
        _lineIndex = _rnd.Next(_lines.Count);
        ShowLine(_lineIndex);
    }

    private void ShowMenu()
    {
        var menu = new ContextMenu();

        var say = new MenuItem { Header = "说一句" };
        say.Click += (_, __) => SayRandom();

        var console = new MenuItem { Header = "打开控制台…" };
        console.Click += (_, __) => (Application.Current as App)?.ShowConsole();

        var pause = new MenuItem { Header = _paused ? "继续走动" : "暂停走动" };
        pause.Click += (_, __) => { _paused = !_paused; };

        var quit = new MenuItem { Header = "全部退出" };
        quit.Click += (_, __) => Application.Current.Shutdown();

        menu.Items.Add(say);
        menu.Items.Add(console);
        menu.Items.Add(pause);
        menu.Items.Add(new Separator());
        menu.Items.Add(quit);

        menu.PlacementTarget = this;
        menu.IsOpen = true;
    }

    private void ForceTopmost()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        // 已经是置顶状态就不再重复提升：否则每 2 秒会把自己抬到其它置顶窗口
        // （比如控制台）上面，编辑台词时被它挡住。
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        if ((ex & WS_EX_TOPMOST) != 0) return;

        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
    }
}
