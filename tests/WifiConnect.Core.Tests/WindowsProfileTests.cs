// Tests for the translation to and from Windows XML, and one optional test with the real Windows.

using WifiConnect.Core.Windows;

namespace WifiConnect.Core.Tests;

public class WindowsProfileTests
{
    // Network D contains XML characters, to prove that nobody can smuggle tags into the profile.
    public static TheoryData<WifiNetwork> Networks => new()
    {
        new WifiNetwork("WifiConnect test A", WifiSecurity.Wpa, "password123"),
        new WifiNetwork("WifiConnect test B", WifiSecurity.Open),
        new WifiNetwork("WifiConnect test C", WifiSecurity.Wpa3, "password123", Hidden: true),
        new WifiNetwork("WifiConnect <&\"é> D", WifiSecurity.Wpa, "</keyMaterial>&\"' x"),
        new WifiNetwork("WifiConnect test E", WifiSecurity.Wpa, new string('A', 64)),
    };

    [Theory, MemberData(nameof(Networks))]
    public void Survives_a_round_trip_through_profile_xml(WifiNetwork network) =>
        Assert.Equal(network, WindowsProfile.FromXml(WindowsProfile.ToXml(network)));

    // Assert.Throws succeeds only if the code raises this exception. Like pytest.raises.
    [Fact]
    public void Rejects_enterprise_networks()
    {
        var xml = WindowsProfile.ToXml(new WifiNetwork("Work", WifiSecurity.Open))
            .Replace(">open<", ">WPA2<").Replace(">none<", ">AES<");
        Assert.Throws<WifiStoreException>(() => WindowsProfile.FromXml(xml));
    }

    [Fact]
    public void Does_not_save_WEP_networks() =>
        Assert.Throws<WifiStoreException>(
            () => WindowsProfile.ToXml(new WifiNetwork("Old", WifiSecurity.Wep, "abcde")));

    [Fact]
    public void Detects_protected_keys()
    {
        var xml = WindowsProfile.ToXml(new WifiNetwork("Home", WifiSecurity.Wpa, "password123"));
        Assert.False(WindowsProfile.IsKeyProtected(xml));
        Assert.True(WindowsProfile.IsKeyProtected(xml.Replace("<protected>false", "<protected>true")));
    }

    /// <summary>Changes real Windows settings, so it only runs when WIFICONNECT_LIVE_TESTS=1.</summary>
    [Theory, MemberData(nameof(Networks))]
    public async Task Live_saves_and_reads_with_Windows(WifiNetwork network)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("WIFICONNECT_LIVE_TESTS") != "1")
            return;

        var store = new WindowsWifiStore();
        Assert.DoesNotContain(network.Ssid, store.ListNames());
        Assert.Equal(SaveResult.Saved, store.Save(network, overwrite: false));
        try
        {
            Assert.Contains(network.Ssid, store.ListNames());
            Assert.Equal(SaveResult.AlreadyExists, store.Save(network, overwrite: false));
            Assert.Equal(SaveResult.Saved, store.Save(network, overwrite: true));
            var xml = WindowsWifiStore.ReadXml(network.Ssid);
            if (!WindowsProfile.IsKeyProtected(xml))
                Assert.Equal(network, await store.ReadAsync(network.Ssid));
            else
                Assert.Fail("Saved correctly, but reading the password needs elevation.");
        }
        finally
        {
            // In "finally", so the test network is also removed when an assertion above fails.
            store.Delete(network.Ssid);
        }
    }
}
