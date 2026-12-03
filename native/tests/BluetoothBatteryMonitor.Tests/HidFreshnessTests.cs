extern alias MonitorApp;
using Xunit;
using Device = MonitorApp::BluetoothBatteryMonitor.App.Models.BluetoothDeviceModel;
using Engine = MonitorApp::BluetoothBatteryMonitor.App.Services.Bluetooth.BluetoothBatteryEngine;
using Toast = MonitorApp::BluetoothBatteryMonitor.App.Services.Notification.ToastNotificationService;

public class HidFreshnessTests
{
    [Fact]
    public void UnpluggedReceiverBacksOffAndArrivalRestartsFastChecks()
    {
        var schedule = new Engine.MouseRecoverySchedule();
        var offline = new HashSet<string> { "mouse-a" };
        var reads = new List<long>();
        for (long now = 0; now <= 122000; now += 2000)
            if (schedule.ShouldRead(offline, now, false)) reads.Add(now);
        Assert.Equal(new long[] { 0, 2000, 6000, 14000, 30000, 62000, 122000 }, reads);
        Assert.True(schedule.ShouldRead(offline, 124000, true));
        Assert.True(schedule.ShouldRead(offline, 126000, false));
        Assert.False(schedule.ShouldRead(new(), 128000, false));
        Assert.True(schedule.ShouldRead(offline, 130000, false));
    }

    [Fact]
    public async Task TimedOutReadKeepsLastPublishedBatteryOfOtherMouse()
    {
        var other = new Device { Id="other", IsConnected=true, BatteryLevel=78 };
        var sleeping = new Device { Id="sleeping", IsConnected=false };
        int reads = 0;
        using var provider = new MonitorApp::BluetoothBatteryMonitor.App.Services.Bluetooth.PeripheralHidBatteryProvider(
            ct => ++reads == 1 ? Task.FromResult(new List<Device> { sleeping, other }) :
                Task.FromException<List<Device>>(new OperationCanceledException(ct)));
        var published = await provider.GetDevicesAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetDevicesAsync());
        var retained = published.Single(d => d.Id == "other");
        Assert.True(retained.IsConnected);
        Assert.Equal(78, retained.BatteryLevel);
    }

    [Fact]
    public void SourceSwitchUpdatesLabelAndRemovesOldRawValue()
    {
        using var engine = new Engine(new Toast());
        const string id="PeripheralHID:test-source";
        engine.MergeOrAddDevice(new Device {Id=id,Name="Mouse",ProviderSource="Peripheral HID · Razer HID",BatteryLevel=90,RawBatteryValue=230,IsConnected=true});
        var official=engine.MergeOrAddDevice(new Device {Id=id,Name="Mouse",ProviderSource="Peripheral HID · Razer Synapse 日志",BatteryLevel=89,BatterySourceNote="Synapse snapshot",IsConnected=true});
        Assert.Equal(89,official.BatteryLevel);
        Assert.Contains("Synapse",official.ProviderSource);
        Assert.Null(official.RawBatteryValue);
        var fallback=engine.MergeOrAddDevice(new Device {Id=id,Name="Mouse",ProviderSource="Peripheral HID · Razer HID",BatteryLevel=89,RawBatteryValue=227,BatterySourceNote="Log expired",IsConnected=true});
        Assert.DoesNotContain("Synapse",fallback.ProviderSource);
        Assert.Equal(227,fallback.RawBatteryValue);
        Assert.Equal("Log expired",fallback.BatterySourceNote);
    }
    [Fact]
    public void MissingHidReadingClearsCachedBatteryAndCanRecover()
    {
        using var engine = new Engine(new Toast());
        const string id = "PeripheralHID:test-mouse";
        var old = engine.MergeOrAddDevice(new Device { Id=id, Name="Mouse", ProviderSource="Peripheral HID · Razer HID", BatteryLevel=94, RawBatteryValue=240, IsConnected=true });
        var failed = engine.MergeOrAddDevice(new Device { Id=id, Name="Mouse", ProviderSource="Peripheral HID · Razer HID", BatteryLevel=null, IsConnected=false, BatteryReadError="unavailable" });
        Assert.Same(old, failed);
        Assert.Null(failed.BatteryLevel);
        Assert.Null(failed.RawBatteryValue);
        Assert.False(failed.IsConnected);
        var fresh = engine.MergeOrAddDevice(new Device { Id=id, Name="Mouse", ProviderSource="Peripheral HID · Razer HID", BatteryLevel=90, RawBatteryValue=230, IsConnected=true });
        Assert.Equal(90, fresh.BatteryLevel);
        Assert.Equal(230, fresh.RawBatteryValue);
        Assert.True(fresh.IsConnected);
        Assert.Null(fresh.BatteryReadError);
    }
}
