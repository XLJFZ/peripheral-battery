using System;
using System.Linq;
using System.Threading;
using System.Windows;
using BluetoothBatteryMonitor.App.Services.Api;
using BluetoothBatteryMonitor.App.Services.Audio;
using BluetoothBatteryMonitor.App.Services.Bluetooth;
using BluetoothBatteryMonitor.App.Services.Notification;
using BluetoothBatteryMonitor.App.Services.System;
using BluetoothBatteryMonitor.App.Services.Localization;
using BluetoothBatteryMonitor.App.Services.Tray;
using BluetoothBatteryMonitor.App.ViewModels;
using BluetoothBatteryMonitor.App.Views;
using BluetoothBatteryMonitor.App.Models;
using BluetoothBatteryMonitor.App.Helpers;
using BluetoothBatteryMonitor.App.Services;

namespace BluetoothBatteryMonitor.App;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\PeripheralBattery_AppMutex";
    private const string EventName = @"Local\PeripheralBattery_ShowFlyoutEvent";
    private const string SettingsEventName = @"Local\PeripheralBattery_ShowSettingsEvent";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showEventHandle;
    private EventWaitHandle? _settingsEventHandle;
    private Thread? _eventListenThread;

    private BluetoothBatteryEngine? _engine;
    private ToastNotificationService? _notificationService;
    private AudioEndpointManager? _audioEndpointManager;
    private SmartAudioRouter? _smartAudioRouter;
    private LocalRestApiServer? _apiServer;
    private MainViewModel? _mainViewModel;
    private FlyoutWindow? _flyoutWindow;
    private TrayIconManager? _trayIconManager;

    protected override async void OnStartup(StartupEventArgs e)
    {
        int autoHideProbe=Array.IndexOf(e.Args,"--auto-hide-probe");
        if(autoHideProbe>=0 && e.Args.Length>autoHideProbe+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.RealtimeGlassProbe.RunAutoHide(e.Args[autoHideProbe+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[autoHideProbe+1]+"-error.txt",ex.ToString());Shutdown(1);}return;
        }
        int recoveryProbe=Array.IndexOf(e.Args,"--glass-recovery-probe");
        if(recoveryProbe>=0 && e.Args.Length>recoveryProbe+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.RealtimeGlassProbe.RunRecovery(e.Args[recoveryProbe+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[recoveryProbe+1]+"-error.txt",ex.ToString());Shutdown(1);}return;
        }
        int realtimeProbe=Array.IndexOf(e.Args,"--realtime-glass-probe");
        if(realtimeProbe>=0 && e.Args.Length>realtimeProbe+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.RealtimeGlassProbe.Run(e.Args[realtimeProbe+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[realtimeProbe+1]+"-error.txt",ex.ToString());Shutdown(1);}return;
        }
        int glassPreview=Array.IndexOf(e.Args,"--glass-preview");
        if(glassPreview>=0 && e.Args.Length>glassPreview+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.GlassPreview.Run(e.Args[glassPreview+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[glassPreview+1]+"-error.txt",ex.ToString());Shutdown(1);}return;
        }
        int layoutProbe=Array.IndexOf(e.Args,"--layout-probe");
        if(layoutProbe>=0 && e.Args.Length>layoutProbe+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.LayoutProbe.Run(e.Args[layoutProbe+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[layoutProbe+1]+"-error.txt",ex.ToString());Shutdown(1);}return;
        }
        int settingsProbe=Array.IndexOf(e.Args,"--settings-probe");
        if(settingsProbe>=0 && e.Args.Length>settingsProbe+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.LayoutProbe.RunSettingsFooter(e.Args[settingsProbe+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[settingsProbe+1]+"-error.txt",ex.ToString());Shutdown(1);}return;
        }
        int rateTest=Array.IndexOf(e.Args,"--rate-self-test");
        if(rateTest>=0 && e.Args.Length>rateTest+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await Services.GamePollingService.VerifyAsync(e.Args[rateTest+1]);Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[rateTest+1],ex.ToString());Shutdown(1);}return;
        }
        int updateSelfTest = Array.IndexOf(e.Args, "--update-selftest");
        if (updateSelfTest >= 0 && e.Args.Length > updateSelfTest + 1)
        {
            base.OnStartup(e); ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try { await Services.Update.UpdateSelfTest.Run(e.Args[updateSelfTest + 1]); Shutdown(0); }
            catch (Exception ex)
            {
                await global::System.IO.File.WriteAllTextAsync(e.Args[updateSelfTest + 1],
                    global::System.Text.Json.JsonSerializer.Serialize(new { success = false, error = ex.ToString() }));
                Shutdown(1);
            }
            return;
        }
        int uiSmokeIndex=Array.IndexOf(e.Args,"--ui-smoke");
        if(uiSmokeIndex>=0 && e.Args.Length>uiSmokeIndex+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try { await UiPackageSmoke.RunAsync(e.Args[uiSmokeIndex+1]);Shutdown(0); }
            catch(Exception ex)
            {
                await global::System.IO.File.WriteAllTextAsync(e.Args[uiSmokeIndex+1],
                    global::System.Text.Json.JsonSerializer.Serialize(new{success=false,error=ex.ToString()}));
                Shutdown(1);
            }
            return;
        }
        int probeIndex=Array.IndexOf(e.Args,"--diagnose");
        if(probeIndex>=0 && e.Args.Length>probeIndex+1)
        {
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{await global::System.Threading.Tasks.Task.Run(()=>DeviceProbe.RunAsync(e.Args[probeIndex+1]));Shutdown(0);}
            catch(Exception ex){await global::System.IO.File.WriteAllTextAsync(e.Args[probeIndex+1],ex.ToString());Shutdown(1);}
            return;
        }
        // Automated screenshot capture mode
        if (e.Args.Any(a => a.Equals("--capture-screenshots", StringComparison.OrdinalIgnoreCase) ||
                            a.Equals("--screenshot", StringComparison.OrdinalIgnoreCase)))
        {
            base.OnStartup(e);
            ScreenshotCaptureService.RunAndExit();
            return;
        }

        // 1. Single Instance Check
        // Retries for a few seconds on purpose: an in-app update relaunches this process while
        // the previous copy is still shutting down, and a one-shot probe would lose that race
        // and leave the user with no tray icon after the upgrade.
        _singleInstanceMutex = Helpers.SingleInstanceLock.Acquire(MutexName);

        if (_singleInstanceMutex == null)
        {
            // Signal the already running instance to bring the Flyout window to foreground
            try
            {
                NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);
                string signal = e.Args.Contains("--settings", StringComparer.OrdinalIgnoreCase) ? SettingsEventName : EventName;
                using var existingEvent = EventWaitHandle.OpenExisting(signal);
                existingEvent.Set();
                Thread.Sleep(100);
            }
            catch
            {
                // Exit silently if event handle cannot be opened
            }

            Shutdown();
            return;
        }

        // Primary instance: create wait handle to listen for signals from secondary instances
        try
        {
            _showEventHandle = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _settingsEventHandle = new EventWaitHandle(false, EventResetMode.AutoReset, SettingsEventName);
            _eventListenThread = new Thread(ListenForShowSignals)
            {
                IsBackground = true
            };
            _eventListenThread.Start();
        }
        catch
        {
            // Continue if EventWaitHandle cannot be initialized
        }

        base.OnStartup(e);

        // Prevent app from exiting when windows are closed (runs in system tray)
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Global Exception Handlers
        DispatcherUnhandledException += (s, args) =>
        {
            args.Handled = true;
            MessageBox.Show(
                $"A critical error occurred and the application will be closed:\n\n{args.Exception.Message}\n\nDetails:\n{args.Exception}",
                "Bluetooth Battery Monitor - Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        };

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            var ex = args.ExceptionObject as Exception;
            MessageBox.Show(
                $"An unexpected critical error occurred:\n\n{ex?.Message}\n\nDetails:\n{ex}",
                "Bluetooth Battery Monitor - Critical Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        };

        // 2. Initialize System Services, Theme, and Localization
        var initialSettings = AppSettings.Load();
        ThemeManager.Initialize();
        FlyoutDensity.Apply(initialSettings.FlyoutDensity);
        LocalizationService.Initialize(initialSettings.Language);

        // 3. Audio Endpoint Manager & Smart Audio Router
        _audioEndpointManager = new AudioEndpointManager();
        _smartAudioRouter = new SmartAudioRouter(_audioEndpointManager);

        // 4. Battery Telemetry Engine & Notifications
        _notificationService = new ToastNotificationService();
        _engine = new BluetoothBatteryEngine(_notificationService, null, _audioEndpointManager);
        _engine.DevicesUpdated += (s, devices) =>
        {
            _smartAudioRouter?.OnDevicesUpdated(devices, AppSettings.Load());
        };

        // Report how the last in-app update ended, then drop stale installers in the background.
        ReportPendingUpdate();
        _ = global::System.Threading.Tasks.Task.Run(() => Services.Update.UpdateInstaller.PruneStaleDownloads());
        // 5. ViewModel & Windows
        _mainViewModel = new MainViewModel(_engine, _audioEndpointManager);
        _flyoutWindow = new FlyoutWindow(_mainViewModel);
        MainWindow = _flyoutWindow;
        // Live review uses real devices and a temporary material override, without saving it.
        bool glassLive = e.Args.Any(a => a.Equals("--glass-live", StringComparison.OrdinalIgnoreCase));
        if(glassLive) ThemeManager.ApplyTheme(ThemeManager.AppearanceGlass);

        // 6. System Tray Manager
        _trayIconManager = new TrayIconManager(_mainViewModel, _flyoutWindow);
        _trayIconManager.Initialize();

        // 7. Local REST / JSON API Server (Default: http://127.0.0.1:23253/devices)
        var appSettings = initialSettings;
        _apiServer = new LocalRestApiServer(() => _engine.CurrentDevices, _audioEndpointManager, appSettings.RestApiPort);
        if (appSettings.EnableRestApi)
        {
            _apiServer.Start();
        }

        AppSettings.SettingsChanged += (s, settings) =>
        {
            LocalizationService.ApplyLanguage(settings.Language);
            _smartAudioRouter?.OnDevicesUpdated(_engine?.CurrentDevices ?? Array.Empty<BluetoothDeviceModel>(), settings);

            if (_apiServer != null)
            {
                if (!settings.EnableRestApi)
                {
                    if (_apiServer.IsRunning)
                    {
                        _apiServer.Stop();
                    }
                }
                else
                {
                    if (!_apiServer.IsRunning || _apiServer.Port != settings.RestApiPort)
                    {
                        _apiServer.Restart(settings.RestApiPort);
                    }
                }
            }
        };

        AppSettings.SettingsChanged += (sender, settings) => Dispatcher.Invoke(() => _trayIconManager?.UpdateTrayIcon());
        // 8. Start Engine
        _ = global::System.Threading.Tasks.Task.Run(() => _engine.Start());
        Services.GamePollingService.Instance.Start();
        _ = CheckForUpdatesAtStartupAsync();

        if (e.Args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
        {
            MainViewModel.OpenSettingsWindow();
            return;
        }
        _flyoutWindow.DisableAutoClose = e.Args.Any(a => a.Equals("--pin", StringComparison.OrdinalIgnoreCase));
        _flyoutWindow.ShowInTaskbar = _flyoutWindow.DisableAutoClose;

        // Show flyout on initial launch unless --minimized is specified
        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
                                              a.Equals("-m", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            _flyoutWindow.ShowFlyout();
        }
    }

    private async global::System.Threading.Tasks.Task CheckForUpdatesAtStartupAsync()
    {
        try
        {
            var result = await Services.Update.AutoUpdateCheckService.CheckIfDueAsync(
                AppSettings.Load(), () => new Services.Update.UpdateCheckService().CheckForUpdatesAsync(),
                DateTime.UtcNow, Services.Update.UpdateInstaller.StateFolder);
            if (result?.HasUpdate == true && AppSettings.Load().EnableNotifications &&
                Services.Update.AutoUpdateCheckService.Normalize(AppSettings.Load().AutoUpdateCheckFrequency)
                    != Services.Update.AutoUpdateCheckService.Off)
                Notify(LocalizationService.GetString("Update_Title"),
                    LocalizationService.GetString("Update_AutoAvailable", result.LatestVersion));
        }
        catch { /* An offline check must never interrupt startup. */ }
    }

    /// <summary>
    /// A silent install is fire-and-forget, so an aborted upgrade used to look exactly like
    /// "the app just closed". Report both outcomes once, at the next start.
    /// </summary>
    private void ReportPendingUpdate()
    {
        var state = Services.Update.UpdatePendingUpdate.Reconcile(
            Services.Update.UpdateCheckService.GetCurrentVersion(), out var pending);

        if (pending == null || state == Services.Update.PendingUpdateState.None) return;

        if (state == Services.Update.PendingUpdateState.Completed)
        {
            Notify(LocalizationService.GetString("Update_CompletedTitle"),
                   LocalizationService.GetString("Update_CompletedBody", pending.ToVersion));
            return;
        }

        // Failure stays visible in the settings banner; the toast only fires once.
        if (pending.Notified) return;

        Notify(LocalizationService.GetString("Update_FailedTitle"),
               LocalizationService.GetString("Update_FailedBody", pending.ToVersion));
        Services.Update.UpdatePendingUpdate.MarkNotified(pending);
    }

    private void Notify(string title, string message)
    {
        try { _notificationService?.ShowMessage(title, message); }
        catch { }
    }

    private void ListenForShowSignals()
    {
        var handles = new WaitHandle[] { _showEventHandle!, _settingsEventHandle! };
        while (true)
        {
            try
            {
                int signal = WaitHandle.WaitAny(handles);
                Dispatcher.Invoke(() =>
                {
                    if (signal == 1) MainViewModel.OpenSettingsWindow();
                    else _flyoutWindow?.ShowFlyout();
                });
            }
            catch
            {
                break;
            }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _apiServer?.Dispose();
        _smartAudioRouter?.Dispose();
        _audioEndpointManager?.Dispose();
        _trayIconManager?.Dispose();
        Services.GamePollingService.Instance.Dispose();
        _engine?.Dispose();
        _singleInstanceMutex?.Dispose();
        _showEventHandle?.Dispose();
        _settingsEventHandle?.Dispose();

        base.OnExit(e);
    }
}
