using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using BluetoothBatteryMonitor.App.Models;

namespace BluetoothBatteryMonitor.App.Services.Update;

/// <summary>Checks at launch when due; never downloads or installs automatically.</summary>
public static class AutoUpdateCheckService
{
    public const string Weekly = "weekly";
    public const string Startup = "startup";
    public const string Off = "off";

    public static string Normalize(string? value) => value switch
    {
        Startup => Startup,
        Off => Off,
        _ => Weekly
    };

    public static bool ShouldCheck(AppSettings settings, DateTime nowUtc, DateTime? lastSuccessfulCheck = null)
    {
        var frequency = Normalize(settings.AutoUpdateCheckFrequency);
        if (frequency == Off) return false;
        if (frequency == Startup) return true;
        var last = lastSuccessfulCheck ?? settings.AutoUpdateLastCheckUtc;
        return !last.HasValue || last.Value > nowUtc || nowUtc - last.Value >= TimeSpan.FromDays(7);
    }

    internal static async Task<UpdateCheckResult?> CheckIfDueAsync(
        AppSettings settings, Func<Task<UpdateCheckResult>> check, DateTime nowUtc, string stateFolder)
    {
        string path = Path.Combine(stateFolder, "last-update-check.utc");
        DateTime? last = null;
        try
        {
            if (DateTime.TryParseExact(File.ReadAllText(path), "O", CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var timestamp) && timestamp.Kind == DateTimeKind.Utc)
                last = timestamp;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (!ShouldCheck(settings, nowUtc, last)) return null;
        var result = await check();
        if (string.IsNullOrEmpty(result.ErrorMessage))
        {
            try
            {
                Directory.CreateDirectory(stateFolder);
                File.WriteAllText(path, nowUtc.ToString("O", CultureInfo.InvariantCulture));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return result;
    }
}
