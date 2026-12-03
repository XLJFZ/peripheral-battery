extern alias MonitorApp;
using System.IO;
using System.Runtime.CompilerServices;
using Xunit;
using Settings = MonitorApp::BluetoothBatteryMonitor.App.Models.AppSettings;
using Paths = MonitorApp::BluetoothBatteryMonitor.App.Models.ProfilePaths;
using Installer = MonitorApp::BluetoothBatteryMonitor.App.Services.Update.UpdateInstaller;

internal static class TestRunProfile
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var folder = Directory.CreateTempSubdirectory("peripheral-battery-tests-");
        Paths.TestRunRoot = folder.FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { folder.Delete(recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
    }
}

public class TestRunProfileTests
{
    [Fact]
    public void DefaultSettingsAndUpdaterUseRunDirectoryWithoutFixtureOverride()
    {
        Assert.Null(Settings.TestFolderOverride);
        string root = Assert.IsType<string>(Paths.TestRunRoot);
        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetTempPath()), Path.GetDirectoryName(root),
            StringComparer.OrdinalIgnoreCase);
        Assert.Equal(Path.Combine(root, "PeripheralBatteryNative"), Settings.SettingsFolder);
        Assert.Equal(Path.Combine(root, "PeripheralBattery"), Installer.StateFolder);
    }
}
