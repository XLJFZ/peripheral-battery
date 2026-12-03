extern alias MonitorApp;
using System;
using System.IO;
using Xunit;
using AppSettings = MonitorApp::BluetoothBatteryMonitor.App.Models.AppSettings;
using AutoUpdateCheckService = MonitorApp::BluetoothBatteryMonitor.App.Services.Update.AutoUpdateCheckService;

public class AutoUpdateCheckTests
{
    private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void DefaultsToWeeklyAndNormalizesUnknownValues()
    {
        Assert.Equal(AutoUpdateCheckService.Weekly, new AppSettings().AutoUpdateCheckFrequency);
        Assert.Equal(AutoUpdateCheckService.Weekly, AutoUpdateCheckService.Normalize("unexpected"));
        Assert.Equal(AutoUpdateCheckService.Startup, AutoUpdateCheckService.Normalize("startup"));
        Assert.Equal(AutoUpdateCheckService.Off, AutoUpdateCheckService.Normalize("off"));
    }

    [Fact]
    public void OffNeverChecksAndStartupAlwaysChecks()
    {
        Assert.False(AutoUpdateCheckService.ShouldCheck(new AppSettings { AutoUpdateCheckFrequency = "off" }, Now));
        Assert.True(AutoUpdateCheckService.ShouldCheck(new AppSettings { AutoUpdateCheckFrequency = "startup", AutoUpdateLastCheckUtc = Now }, Now));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(-1, true)]
    public void WeeklyChecksOnlyWhenDue(int daysSinceLastCheck, bool expected)
    {
        var settings = new AppSettings
        {
            AutoUpdateCheckFrequency = "weekly",
            AutoUpdateLastCheckUtc = Now.AddDays(-daysSinceLastCheck)
        };

        Assert.Equal(expected, AutoUpdateCheckService.ShouldCheck(settings, Now));
    }

    [Fact]
    public void WeeklyWithoutPreviousCheckIsDue()
    {
        Assert.True(AutoUpdateCheckService.ShouldCheck(new AppSettings(), Now));
    }
    [Fact]
    public async System.Threading.Tasks.Task OffDoesNotSendRequest()
    {
        var settings = new AppSettings { AutoUpdateCheckFrequency = "off" };
        var result = await AutoUpdateCheckService.CheckIfDueAsync(settings,
            () => throw new Exception("Unexpected request"), Now, Path.GetTempPath());
        Assert.Null(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async System.Threading.Tasks.Task UpdateCheckPreservesProfileBytesAndRetriesOnlyWhenDue(bool failed)
    {
        var folder = Directory.CreateTempSubdirectory();
        AppSettings.TestFolderOverride = folder.FullName;
        try
        {
            string profile = Path.Combine(folder.FullName, "settings.json");
            string state = Path.Combine(folder.FullName, "updates");
            File.WriteAllText(profile, """{"LowBatteryThreshold":25}""");
            const string edited = """{ "LowBatteryThreshold": 35, "FutureSetting": [2,1] }""";
            int requests = 0;
            System.Threading.Tasks.Task<MonitorApp::BluetoothBatteryMonitor.App.Services.Update.UpdateCheckResult> Check()
            {
                requests++;
                File.WriteAllText(profile, edited);
                return System.Threading.Tasks.Task.FromResult(new MonitorApp::BluetoothBatteryMonitor.App.Services.Update.UpdateCheckResult(
                    false, "0.4.0", "0.4.0", null, null, null, failed ? "offline" : null));
            }
            await AutoUpdateCheckService.CheckIfDueAsync(AppSettings.Load(), Check, Now, state);
            Assert.Equal(edited, File.ReadAllText(profile));
            await AutoUpdateCheckService.CheckIfDueAsync(AppSettings.Load(), Check, Now.AddDays(1), state);
            Assert.Equal(failed ? 2 : 1, requests);
            Assert.Equal(edited, File.ReadAllText(profile));
            Assert.False(File.Exists(profile + ".bak"));
        }
        finally
        {
            AppSettings.TestFolderOverride = null;
            folder.Delete(true);
        }
    }
}
