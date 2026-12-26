// Automated tests, written with xUnit (comparable to pytest). Run them with "dotnet test".
// They are also good examples of how the code is meant to be used.

namespace WifiConnect.Core.Tests;

public class WifiQrTextTests
{
    // Test data: every network in this list becomes a separate test. Some are awkward on purpose.
    // @"..." is a raw string, like r"..." in Python; inside it, "" stands for one double quote.
    public static TheoryData<WifiNetwork> Networks => new()
    {
        new WifiNetwork("Home", WifiSecurity.Wpa, "password123"),
        new WifiNetwork("Cafe", WifiSecurity.Open),
        new WifiNetwork("New router", WifiSecurity.Wpa3, "password123", Hidden: true),
        new WifiNetwork(@"a;b,c:d\e""f", WifiSecurity.Wpa, @"\;,:""\\;;P:x"),
        new WifiNetwork("Café 日本 📶", WifiSecurity.Wpa, "password123"),
        new WifiNetwork("\"quoted\"", WifiSecurity.Wpa, "\"password\""),
        new WifiNetwork(" spaces ", WifiSecurity.Wpa, " password "),
    };

    // [Theory] is a test with parameters (pytest.mark.parametrize); [Fact] is a test without them.
    // A test method often gets a whole sentence as its name, with underscores.
    [Theory, MemberData(nameof(Networks))]
    public void Survives_a_round_trip_through_a_QR_image(WifiNetwork network)
    {
        // Round trip: network -> text -> QR picture -> text -> network. We should get back what we put in.
        var modules = QrCodec.Encode(WifiQrText.Format(network));
        var (pixels, size) = Render(modules, inverted: false);

        Assert.True(WifiQrText.TryParse(QrCodec.Decode(pixels, size, size), out var result, out _));
        // This works because a record compares by content.
        Assert.Equal(network, result);
    }

    [Fact]
    public void Reads_light_on_dark_codes()
    {
        var (pixels, size) = Render(QrCodec.Encode("WIFI:S:Cafe;;"), inverted: true);
        Assert.Equal("WIFI:S:Cafe;;", QrCodec.Decode(pixels, size, size));
    }

    [Fact]
    public void Blank_image_has_no_code() =>
        Assert.Null(QrCodec.Decode(new byte[200 * 200 * 4], 200, 200));

    [Fact]
    public void Writes_the_standard_format() =>
        Assert.Equal(@"WIFI:T:WPA;S:My\;Net;P:pass\:word;;",
            WifiQrText.Format(new WifiNetwork("My;Net", WifiSecurity.Wpa, "pass:word")));

    [Theory]
    // Each [InlineData] line is one set of arguments for the test method below.
    [InlineData("WIFI:S:Home;T:WPA;P:password123;H:false;;", WifiSecurity.Wpa, "password123")]
    [InlineData("WIFI:T:SAE;S:Home;P:password123;R:1;;", WifiSecurity.Wpa3, "password123")]
    [InlineData("wifi:t:wpa;s:Home;p:password123", WifiSecurity.Wpa, "password123")]
    [InlineData("WIFI:S:Home;P:password123;;", WifiSecurity.Wpa, "password123")]
    [InlineData("WIFI:T:WPA;S:Home;P:\"ABCD1234\";;", WifiSecurity.Wpa, "ABCD1234")]
    [InlineData("WIFI:T:nopass;S:Home;P:;;", WifiSecurity.Open, null)]
    public void Reads_variants(string text, WifiSecurity security, string? password)
    {
        Assert.True(WifiQrText.TryParse(text, out var network, out _));
        Assert.Equal(new WifiNetwork("Home", security, password), network);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://example.com")]
    [InlineData("WIFI:")]
    [InlineData("WIFI:T:WPA;P:password123;;")]
    [InlineData("WIFI:T:WPA;S:Home;P:short;;")]
    [InlineData("WIFI:T:WPA;S:Home;;")]
    [InlineData("WIFI:T:WPA2-EAP;S:Work;P:password123;;")]
    [InlineData("WIFI:S:this name is much longer than 32 bytes;;")]
    public void Rejects_unusable_codes(string? text)
    {
        Assert.False(WifiQrText.TryParse(text, out _, out var error));
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Text_form_does_not_reveal_the_password() =>
        Assert.DoesNotContain("password123", new WifiNetwork("Home", WifiSecurity.Wpa, "password123").ToString());

    // Draws a QR code as a picture in memory. The return type is a tuple with named parts.
    private static (byte[] Pixels, int Size) Render(bool[,] modules, bool inverted)
    {
        const int scale = 6, quiet = 4;
        var count = modules.GetLength(0);
        var size = (count + quiet * 2) * scale;
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                int row = y / scale - quiet, column = x / scale - quiet;
                var dark = row >= 0 && column >= 0 && row < count && column < count && modules[row, column];
                var pixel = pixels.AsSpan((y * size + x) * 4, 4);
                pixel.Fill(dark != inverted ? (byte)0 : (byte)255);
                pixel[3] = 255; // opaque
            }
        return (pixels, size);
    }
}
