// Plays both roles from ElevatedReader.cs in one program: the test creates the pipe, and the helper
// runs on a background thread. No administrator rights are needed.

using System.Text;
using WifiConnect.Core.Windows;

namespace WifiConnect.Core.Tests;

public class ElevatedReaderTests
{
    /// <summary>Runs the helper without elevation, to check that its replies arrive over the pipe.</summary>
    [Fact]
    public async Task Helper_reports_a_missing_network()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var name = $"WifiConnect-test-{Guid.NewGuid():N}";
        await using var pipe = ElevatedReader.CreatePipe(name);
        var helper = Task.Run(() =>
            OperatingSystem.IsWindows()
                ? ElevatedReader.RunHelper(name, Convert.ToBase64String(Encoding.UTF8.GetBytes(name)))
                : -1);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromSeconds(10));
        using var reader = new StreamReader(pipe);

        // '-' means "error", which is what we expect for a network that does not exist.
        Assert.StartsWith("-", await reader.ReadToEndAsync());
        Assert.Equal(0, await helper);
    }
}
