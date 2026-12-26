// Translates between a WifiNetwork and the text stored inside a Wi-Fi QR code, for example:
//
//     WIFI:T:WPA;S:My\;Network;P:secret123;;
//
// T = type, S = SSID (name), P = password, H = hidden. Characters with a special meaning,
// such as ";" inside a name, get a backslash in front.

using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace WifiConnect.Core;

/// <summary>Reads and writes the "WIFI:T:WPA;S:name;P:password;;" text used in Wi-Fi QR codes.</summary>
// A static class cannot be instantiated. It is only a container for functions. C# has no
// free-standing functions as Python and C++ do, so helper functions live in a class like this.
public static class WifiQrText
{
    // "const" is a compile-time constant, like constexpr in C++.
    private const string Prefix = "WIFI:";

    // WifiNetwork -> QR text.
    public static string Format(WifiNetwork network)
    {
        // This is a switch *expression*: it produces a value, like "match" used as a value.
        // "_" is the default case. nameof(network) gives the text "network", but it keeps working
        // when somebody renames the parameter.
        var type = network.Security switch
        {
            WifiSecurity.Open => "nopass",
            WifiSecurity.Wep => "WEP",
            WifiSecurity.Wpa => "WPA",
            WifiSecurity.Wpa3 => "SAE",
            _ => throw new ArgumentOutOfRangeException(nameof(network)),
        };

        // Strings are immutable, as in Python, so every + makes a new copy. A StringBuilder is an
        // editable buffer (C++: std::ostringstream). Append() returns the builder itself, which is why
        // the calls can be chained.
        var text = new StringBuilder(Prefix).Append("T:").Append(type).Append(";S:").Append(Escape(network.Ssid));
        if (network.Security != WifiSecurity.Open)
            text.Append(";P:").Append(Escape(network.Password ?? ""));
        if (network.Hidden)
            text.Append(";H:true");
        return text.Append(";;").ToString();
    }

    // QR text -> WifiNetwork. This is the usual C# "Try" pattern: return true or false for success
    // and hand the results back through "out" parameters. An "out" parameter is like a C++
    // reference (T&) that the function is required to assign. In Python you would return a tuple.
    //
    // [NotNullWhen(true)] is an attribute: extra information for the compiler. It says "if this
    // returns true, network is not null", so callers do not get a needless null warning.
    public static bool TryParse(string? text, [NotNullWhen(true)] out WifiNetwork? network, out string error)
    {
        network = null;
        if (text is null || !text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            error = "This is not a Wi-Fi QR code.";
            return false;
        }

        // AsSpan(n) is a view of the text from position n, without copying it (C++: std::string_view).
        var fields = ReadFields(text.AsSpan(Prefix.Length));
        // The same Try pattern on a dictionary. "out var ssid" declares the variable on the spot.
        // "||" stops as soon as the left side is true, so ssid is only used if it was found.
        if (!fields.TryGetValue("S", out var ssid) || ssid.Length == 0)
        {
            error = "This QR code has no network name.";
            return false;
        }

        fields.TryGetValue("P", out var password);
        fields.TryGetValue("T", out var type);
        WifiSecurity security;
        // "?." means: if type is null, the whole expression is null; otherwise call the method.
        // "Invariant" avoids language rules. In Turkish, for instance, an uppercase "i" is "İ".
        switch (type?.ToUpperInvariant())
        {
            case null or "" or "NOPASS":
                // Some generators leave the type out even though there is a password.
                security = string.IsNullOrEmpty(password) ? WifiSecurity.Open : WifiSecurity.Wpa;
                break;
            case "WEP":
                security = WifiSecurity.Wep;
                break;
            case "WPA" or "WPA2" or "WPA/WPA2":
                security = WifiSecurity.Wpa;
                break;
            case "SAE" or "WPA3":
                security = WifiSecurity.Wpa3;
                break;
            default:
                error = $"Networks of type \"{type}\" are not supported.";
                return false;
        }

        // Compare text without regard to upper or lower case.
        var hidden = fields.TryGetValue("H", out var h) && h.Equals("true", StringComparison.OrdinalIgnoreCase);
        // Outer quotes are only removed in the one case where they carry no information (see Unquote).
        var result = new WifiNetwork(
            Unquote(ssid),
            security,
            security == WifiSecurity.Open ? null : Unquote(password ?? ""),
            hidden);

        // "{ }" is the pattern "anything that is not null". So this line means: call Validate(), and
        // if it returned a message, store it in "problem" and enter the block.
        // Python: if (problem := result.validate()) is not None:
        if (result.Validate() is { } problem)
        {
            error = problem;
            return false;
        }
        network = result;
        error = "";
        return true;
    }

    // Puts a backslash before every special character.
    private static string Escape(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            // Single quotes are one char and double quotes a string, as in C++.
            if (c is '\\' or ';' or ',' or '"' or ':')
                result.Append('\\');
            result.Append(c);
        }
        return result.ToString();
    }

    // A small hand-written parser. It walks through the characters once and remembers whether it
    // is reading a key (key is null) or a value (key is filled).
    //
    // Why not simply text.Split(';')? Because an escaped "\;" must not end a field.
    //
    // Dictionary<string, string> is a Python dict with fixed types; the <> work like C++ templates.
    // The comparer passed to it makes "s" and "S" the same key.
    private static Dictionary<string, string> ReadFields(ReadOnlySpan<char> text)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var value = new StringBuilder();
        string? key = null;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            // Backslash: take the next character literally. "++i" moves to it first, as in C++.
            if (c == '\\' && i + 1 < text.Length)
            {
                value.Append(text[++i]);
            }
            // The first ":" ends the key. Later ones belong to the value.
            else if (c == ':' && key is null)
            {
                key = value.ToString();
                value.Clear();
            }
            // ";" ends the field. TryAdd keeps the first value if a key occurs twice.
            else if (c == ';')
            {
                if (key is not null)
                    fields.TryAdd(key, value.ToString());
                key = null;
                value.Clear();
            }
            else
            {
                value.Append(c);
            }
        }
        // Tolerate a missing final separator.
        if (key is not null)
            fields.TryAdd(key, value.ToString());
        return fields;
    }

    // Quotes are only defined for values that would otherwise look like hex. Any other
    // quotes are kept, because they may really be part of the name or password.
    // [^1] is the last element and [1..^1] is a slice: Python's [-1] and [1:-1].
    // "condition ? a : b" is the same as in C++ (Python: a if condition else b).
    private static string Unquote(string value) =>
        value.Length > 2 && value[0] == '"' && value[^1] == '"' && value[1..^1].All(char.IsAsciiHexDigit)
            ? value[1..^1]
            : value;
}
