// Windows stores each Wi-Fi network as a piece of XML called a profile. This file translates
// between that XML and our WifiNetwork. It only handles text and never calls Windows, which makes
// it easy to test. Simplified, a profile looks like this:
//
//     <WLANProfile>
//       <name>Home</name>
//       <SSIDConfig><SSID><hex>486F6D65</hex><name>Home</name></SSID></SSIDConfig>
//       <connectionMode>auto</connectionMode>
//       <MSM><security>
//         <authEncryption><authentication>WPA2PSK</authentication>...</authEncryption>
//         <sharedKey><keyMaterial>the password</keyMaterial>...</sharedKey>
//       </security></MSM>
//     </WLANProfile>

using System.Text;
using System.Xml.Linq;

namespace WifiConnect.Core.Windows;

/// <summary>Converts between networks and Windows WLAN profile XML.</summary>
public static class WindowsProfile
{
    // "readonly" can be assigned once and never again. Unlike "const" it may be computed when the
    // program runs. Every XML tag below belongs to this XML namespace, hence all the "Ns + ...".
    private static readonly XNamespace Ns = "http://www.microsoft.com/networking/WLAN/profile/v1";

    // WifiNetwork -> XML.
    public static string ToXml(WifiNetwork network)
    {
        if (network.Validate() is { } problem)
            // "throw" is Python's "raise".
            throw new WifiStoreException(problem);

        // Each case gives a tuple of two values, which is unpacked into two variables, as in Python.
        // Throwing is allowed in place of a value.
        var (authentication, encryption) = network.Security switch
        {
            WifiSecurity.Open => ("open", "none"),
            WifiSecurity.Wpa => ("WPA2PSK", "AES"),
            WifiSecurity.Wpa3 => ("WPA3SAE", "AES"),
            _ => throw new WifiStoreException("WEP networks are insecure and cannot be saved with this app."),
        };

        // XElement builds a tree: first the tag name, then the content. It also escapes characters such
        // as "<" and "&". That matters, because the name and password come from a QR code made by a
        // stranger. Gluing strings together would let that person smuggle in extra XML tags.
        var security = new XElement(Ns + "security",
            new XElement(Ns + "authEncryption",
                new XElement(Ns + "authentication", authentication),
                new XElement(Ns + "encryption", encryption),
                new XElement(Ns + "useOneX", "false")));
        // "Password!" with an exclamation mark tells the compiler "I know this is not null here".
        // It does nothing at run time. Validate() has already checked it.
        if (network.Security != WifiSecurity.Open)
        {
            var rawKey = network.Security == WifiSecurity.Wpa && WifiNetwork.IsRawKey(network.Password!);
            security.Add(new XElement(Ns + "sharedKey",
                new XElement(Ns + "keyType", rawKey ? "networkKey" : "passPhrase"),
                new XElement(Ns + "protected", "false"),
                new XElement(Ns + "keyMaterial", network.Password)));
        }

        return new XElement(Ns + "WLANProfile",
            new XElement(Ns + "name", network.Ssid),
            new XElement(Ns + "SSIDConfig",
                new XElement(Ns + "SSID",
                    new XElement(Ns + "hex", Convert.ToHexString(Encoding.UTF8.GetBytes(network.Ssid))),
                    new XElement(Ns + "name", network.Ssid)),
                new XElement(Ns + "nonBroadcast", network.Hidden ? "true" : "false")),
            new XElement(Ns + "connectionType", "ESS"),
            new XElement(Ns + "connectionMode", "auto"),
            new XElement(Ns + "MSM", security)).ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Windows returns the password encrypted when the caller may not read it.</summary>
    // If we are not allowed to see a password, Windows gives no error. It returns the password in
    // encrypted form and sets <protected>true</protected>. So we have to look for that.
    public static bool IsKeyProtected(string xml) =>
        XDocument.Parse(xml).Descendants(Ns + "protected").Any(e => e.Value.Trim() is "true" or "1");

    // XML -> WifiNetwork.
    public static WifiNetwork FromXml(string xml)
    {
        var root = XDocument.Parse(xml).Root!;
        var config = root.Element(Ns + "SSIDConfig");
        // Every "?." passes null along if a tag is missing, so one check at the end is enough.
        var ssid = config?.Element(Ns + "SSID");
        var auth = root.Descendants(Ns + "authEncryption").FirstOrDefault();
        var authentication = auth?.Element(Ns + "authentication")?.Value;
        var encryption = auth?.Element(Ns + "encryption")?.Value;

        // Matches two values at once. Here "_" means "anything".
        var security = (authentication, encryption) switch
        {
            ("open", "none") => WifiSecurity.Open,
            ("open" or "shared", "WEP") => WifiSecurity.Wep,
            ("WPAPSK" or "WPA2PSK", _) => WifiSecurity.Wpa,
            ("WPA3SAE", _) => WifiSecurity.Wpa3,
            _ => throw new WifiStoreException(
                $"This network uses {authentication ?? "unknown"} security, which cannot be shared with a QR code."),
        };

        string? password = null;
        if (security != WifiSecurity.Open)
        {
            password = root.Descendants(Ns + "keyMaterial").FirstOrDefault()?.Value;
            if (string.IsNullOrEmpty(password))
                throw new WifiStoreException("Windows has no saved password for this network.");
        }

        return new WifiNetwork(
            ReadSsid(ssid),
            security,
            password,
            config?.Element(Ns + "nonBroadcast")?.Value.Trim() is "true" or "1");
    }

    // Officially a network name is just a series of bytes, so the hex form is the reliable one.
    // We read those bytes as UTF-8 and fall back to the readable <name> if there is no hex.
    private static string ReadSsid(XElement? ssid)
    {
        // A property pattern: "not null, and its Length is greater than 0". If so, call it "hex".
        if (ssid?.Element(Ns + "hex")?.Value is { Length: > 0 } hex)
        {
            // try/catch is Python's try/except.
            try
            {
                return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(Convert.FromHexString(hex));
            }
            catch (ArgumentException)
            {
                throw new WifiStoreException("This network's name uses an unsupported text encoding.");
            }
        }
        return ssid?.Element(Ns + "name")?.Value
            ?? throw new WifiStoreException("This network has no name.");
    }
}
