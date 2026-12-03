using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace InfoPC;

public partial class OverlayWindow : Window
{
    private const int ExtendedStyle = -20;
    private const int TransparentToClicks = 0x20;
    private const int ToolWindow = 0x80;
    private const int NoActivate = 0x08000000;
    private static readonly IntPtr TopmostWindow = new(-1);
    private const uint MoveWithoutResizeOrActivation = 0x0001 | 0x0010;

    private Reading[] _shown = [];

    public OverlayWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        int styles = GetWindowLong(handle, ExtendedStyle);
        SetWindowLong(handle, ExtendedStyle, styles | TransparentToClicks | ToolWindow | NoActivate);
    }

    internal void Render(IEnumerable<Reading> alerts)
    {
        Reading[] active = alerts.ToArray();
        if (active.Length == 0)
        {
            if (IsVisible)
                Hide();
            _shown = active;
            return;
        }

        if (!_shown.SequenceEqual(active))
        {
            _shown = active;
            Rows.ItemsSource = active;
        }

        if (!IsVisible)
        {
            Opacity = 0;
            Show();
            PositionOverlay();
            Opacity = 1;
        }
        else
        {
            PositionOverlay();
        }
    }

    private void PositionOverlay()
    {
        var handle = new WindowInteropHelper(this).Handle;
        IntPtr foreground = GetForegroundWindow();
        var area = (foreground != IntPtr.Zero ? Screen.FromHandle(foreground) : Screen.PrimaryScreen)?.WorkingArea;
        if (area is null)
            return;

        // A move between monitors can synchronously change the DPI and the window width.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            UpdateLayout();
            if (!GetWindowRect(handle, out Rect bounds))
                return;

            DpiScale dpi = VisualTreeHelper.GetDpi(this);
            int x = area.Value.Right - (bounds.Right - bounds.Left) - (int)Math.Round(16 * dpi.DpiScaleX);
            int y = area.Value.Top + (int)Math.Round(16 * dpi.DpiScaleY);
            // A borderless fullscreen app can move itself above an already-topmost alert.
            if (!SetWindowPos(handle, TopmostWindow, x, y, 0, 0, MoveWithoutResizeOrActivation) ||
                (bounds.Left == x && bounds.Top == y))
                return;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
