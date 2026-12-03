using System.IO;

namespace BluetoothBatteryMonitor.App.Models;

internal static class ProfilePaths
{
    // Set once by the test assembly before any fixture can load or save settings.
    internal static string? TestRunRoot { get; set; }

    internal static string Roaming => Path.Combine(TestRunRoot ??
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PeripheralBatteryNative");

    internal static string Local => Path.Combine(TestRunRoot ??
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeripheralBattery");
}
