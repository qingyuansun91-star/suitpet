using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SuitPet;

/// <summary>小米粥桶的全局状态：孙笑川靠它判断要不要狂奔。</summary>
public static class PorridgeState
{
    public static bool Exists;
    public static bool Dragging;
    public static double CX;
    public static double CY;
}

public partial class PorridgeWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int index, int value);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private bool _dragging;
    private Point _grabOffset;     // 屏幕坐标（DIP）

    public PorridgeWindow()
    {
        InitializeComponent();

        var bmp = new BitmapImage(new Uri("pack://application:,,,/assets/porridge.png", UriKind.Absolute));
        bmp.Freeze();
        Bucket.Source = bmp;

        double scale = 0.5;
        Width = bmp.PixelWidth * scale;
        Height = bmp.PixelHeight * scale;

        var wa = SystemParameters.WorkArea;
        // 出生在右下角，避免正好落在控制台底下抓不到
        Left = wa.Right - Width - 60;
        Top = wa.Bottom - Height - 60;

        SourceInitialized += (_, __) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            UpdateState();
        };

        LocationChanged += (_, __) => UpdateState();

        PreviewMouseLeftButtonDown += (_, e) =>
        {
            var screen = PointToScreen(e.GetPosition(this));
            var dpi = VisualTreeHelper.GetDpi(this);
            var pt = new Point(screen.X / dpi.DpiScaleX, screen.Y / dpi.DpiScaleY);
            _grabOffset = new Point(pt.X - Left, pt.Y - Top);
            _dragging = true;
            PorridgeState.Dragging = true;
            CaptureMouse();
            e.Handled = true;
        };

        PreviewMouseMove += (_, e) =>
        {
            if (!_dragging) return;
            var screen = PointToScreen(e.GetPosition(this));
            var dpi = VisualTreeHelper.GetDpi(this);
            var pt = new Point(screen.X / dpi.DpiScaleX, screen.Y / dpi.DpiScaleY);
            var wa = SystemParameters.WorkArea;

            double newLeft = Math.Clamp(pt.X - _grabOffset.X, wa.Left - Width * 0.35, wa.Right - Width * 0.65);
            double newTop = Math.Clamp(pt.Y - _grabOffset.Y, wa.Top - Height * 0.35, wa.Bottom - Height * 0.65);
            Left = newLeft;
            Top = newTop;
            UpdateState();
            e.Handled = true;
        };

        PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!_dragging) return;
            StopDrag();
            e.Handled = true;
        };

        // 鼠标被别的窗口抢走时也要收尾，否则 Dragging 会一直为 true（他就一直逃）
        LostMouseCapture += (_, __) => StopDrag();
    }

    private void StopDrag()
    {
        _dragging = false;
        PorridgeState.Dragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        UpdateState();
    }

    private void UpdateState()
    {
        PorridgeState.Exists = true;
        PorridgeState.CX = Left + Width / 2;
        PorridgeState.CY = Top + Height / 2;
    }

    protected override void OnClosed(EventArgs e)
    {
        PorridgeState.Exists = false;
        PorridgeState.Dragging = false;
        base.OnClosed(e);
    }
}
