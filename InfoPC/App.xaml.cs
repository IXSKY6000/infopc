using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms = System.Windows.Forms;

namespace InfoPC;

public partial class App : System.Windows.Application
{
    private readonly CancellationTokenSource _stop = new();
    private Mutex? _instance;
    private Forms.NotifyIcon? _tray;
    private Preferences? _preferences;
    private Task? _polling;
    private OverlayWindow? _overlay;
    private DashboardWindow? _dashboard;
    private Reading[] _readings = Reading.Empty;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args is ["--verify"])
        {
            Shutdown(WindowsSmokeCheck.Run());
            return;
        }

        _instance = new Mutex(false, @"Local\InfoPC.Tray", out bool created);
        if (!created)
        {
            Shutdown();
            return;
        }

        _preferences = Preferences.Load();
        _overlay = new OverlayWindow();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Ouvrir InfoPC", null, (_, _) => OpenDashboard());
        menu.Items.Add("Quitter", null, async (_, _) => await QuitAsync());
        using Stream iconStream = GetResourceStream(new Uri("Assets/InfoPC.ico", UriKind.Relative)).Stream;
        using var icon = new Icon(iconStream);
        _tray = new Forms.NotifyIcon
        {
            Text = "InfoPC",
            Icon = (Icon)icon.Clone(),
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => OpenDashboard();
        _polling = Task.Run(() => MonitorAsync(_stop.Token));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _stop.Cancel();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Icon?.Dispose();
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
        }

        _instance?.Dispose();
        base.OnExit(e);
    }

    private void OpenDashboard()
    {
        if (_dashboard is null)
        {
            _dashboard = new DashboardWindow(_preferences!, Refresh);
            _dashboard.Closed += (_, _) => _dashboard = null;
            _dashboard.UpdateReadings(_readings);
        }

        _dashboard.Show();
        if (_dashboard.WindowState == WindowState.Minimized)
            _dashboard.WindowState = WindowState.Normal;
        _dashboard.Activate();
    }

    private async Task MonitorAsync(CancellationToken token)
    {
        try
        {
            using var monitor = new HardwareMonitor();
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            do
            {
                var readings = monitor.Read();
                await Dispatcher.InvokeAsync(() =>
                {
                    _readings = readings;
                    Refresh();
                }, System.Windows.Threading.DispatcherPriority.Background, token);
            } while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Trace.WriteLine(exception);
        }
    }

    private void Refresh()
    {
        _dashboard?.UpdateReadings(_readings);
        _overlay?.Render(_preferences!.ActiveAlerts(_readings));
    }

    private async Task QuitAsync()
    {
        if (_stop.IsCancellationRequested)
            return;

        _stop.Cancel();
        if (_polling is not null)
            await _polling;
        Shutdown();
    }
}
