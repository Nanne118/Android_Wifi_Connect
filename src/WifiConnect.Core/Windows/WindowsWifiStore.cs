// The Windows version of IWifiStore. It combines the other files in this folder: WlanApi talks to
// Windows, WindowsProfile translates the XML, and ElevatedReader handles the administrator prompt.

using System.Runtime.Versioning;

namespace WifiConnect.Core.Windows;

// Lets the compiler warn if this class is used without first checking that we run on Windows.
[SupportedOSPlatform("windows")]
// ": IWifiStore" means "implements that interface". It is the same notation as inheritance.
public sealed class WindowsWifiStore : IWifiStore
{
    public IReadOnlyList<string> ListNames()
    {
        using var api = new WlanApi();
        // SelectMany applies a function that returns a list to each adapter, and joins all the lists into
        // one. Python: [name for adapter in interfaces for name in profile_names(adapter)].
        // Then: remove duplicates, sort, and make a list.
        return api.Interfaces().SelectMany(api.ProfileNames)
            .Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // "async" and "await" work as in Python. At "await" this method pauses without blocking the
    // window, and continues when the result is there.
    //
    // First try it the normal way. Only if Windows keeps the password secret do we ask for
    // administrator rights, so the user sees as few prompts as possible.
    public async Task<WifiNetwork> ReadAsync(string name)
    {
        var xml = ReadXml(name);
        if (WindowsProfile.IsKeyProtected(xml))
            xml = await ElevatedReader.ReadXmlAsync(name);
        return WindowsProfile.FromXml(xml);
    }

    public SaveResult Save(WifiNetwork network, bool overwrite)
    {
        var xml = WindowsProfile.ToXml(network);
        using var api = new WlanApi();
        return api.SetProfile(FirstAdapter(api), xml, overwrite);
    }

    public void Delete(string name)
    {
        using var api = new WlanApi();
        api.DeleteProfile(FirstAdapter(api), name);
    }

    internal static string ReadXml(string name)
    {
        using var api = new WlanApi();
        // Try each adapter until one knows this network. Select is lazy, so FirstOrDefault stops the
        // search at the first hit. It returns null if there is none, and then "??" throws.
        return api.Interfaces().Select(adapter => api.ProfileXml(adapter, name)).FirstOrDefault(xml => xml is not null)
            ?? throw new WifiStoreException("This network is no longer saved in Windows.");
    }

    // [var first, ..] is a list pattern: "at least one element; call it first and ignore the rest".
    private static Guid FirstAdapter(WlanApi api) =>
        api.Interfaces() is [var first, ..] ? first : throw new WifiStoreException("No Wi-Fi adapter was found.");
}
