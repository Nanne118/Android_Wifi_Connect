// START HERE. This file defines what "a Wi-Fi network" is for the rest of the program.
//
// "using" is like Python's "import": it makes the names inside a namespace available.
// It does not copy text into this file the way #include does in C++.

using System.Text;

// A namespace groups related names, like a Python package or a C++ namespace.
// Ending the line with ";" applies it to the whole file, so no extra { } level is needed.
namespace WifiConnect.Core;

// Like "enum class" in C++: a fixed set of named values, always written as WifiSecurity.Open.
// "public" means other projects (the app, the tests) can use it. "internal" would limit it
// to this project.
public enum WifiSecurity
{
    Open,
    Wep,
    /// <summary>WPA/WPA2 personal, including mixed WPA2/WPA3 networks.</summary>
    Wpa,
    /// <summary>WPA3 personal (SAE).</summary>
    Wpa3,
}

// A "record" is a class meant for holding data, much like @dataclass(frozen=True) in Python.
// From this one line the compiler generates:
//   - a constructor with these four parameters,
//   - a read-only property for each parameter (network.Ssid, network.Password, ...),
//   - == that compares the contents instead of the object identity.
//
// "sealed" means nothing can inherit from it (C++: "final").
// "string?" means "a string or null". A plain "string" promises not to be null, and the
// compiler warns when that promise might be broken. Think of Optional[str] in Python.
// "= null" and "= false" are default arguments, as in Python and C++.
public sealed record WifiNetwork(string Ssid, WifiSecurity Security, string? Password = null, bool Hidden = false)
{
    /// <summary>Returns a user-facing problem description, or null when the network is valid.</summary>
    // "/// <summary>" above is a documentation comment, like a docstring. Your editor shows it
    // when you hover over the name.
    //
    // Returning a message instead of throwing keeps validation cheap: a bad QR code in front of
    // the camera is a normal situation here, not an exceptional one.
    public string? Validate()
    {
        // "var" lets the compiler work out the type (here: int), like "auto" in C++. The type is still
        // fixed at compile time, unlike a Python variable.
        // We count bytes and not characters, because the Wi-Fi standard limits names to 32 bytes and
        // a character such as é takes two bytes in UTF-8.
        var length = Encoding.UTF8.GetByteCount(Ssid);
        // "is" tests a value against a pattern. Python: length == 0 or length > 32.
        if (length is 0 or > 32)
            return "The network name must be between 1 and 32 bytes long.";
        // A string is a sequence of char. Any() asks whether at least one element passes the test.
        // We hand it the function char.IsControl itself, without (). Python: any(map(is_control, ssid)).
        if (Ssid.Any(char.IsControl))
            return "The network name contains unsupported control characters.";

        // "a ?? b" means: a, unless a is null, then b.
        var password = Password ?? "";
        // A case can have an extra condition after "when". The first case that fits wins.
        // As in C++ you need "break" or "return", but C# refuses to compile an accidental fall-through.
        switch (Security)
        {
            case WifiSecurity.Wep when password.Length == 0:
                return "This network needs a password.";
            case WifiSecurity.Wpa when IsRawKey(password):
                return null;
            case WifiSecurity.Wpa or WifiSecurity.Wpa3:
                if (password.Length is < 8 or > 63)
                    return "The password must be between 8 and 63 characters long.";
                // "c => ..." is a lambda. Python: lambda c: ...   C++: [](char c) { return ...; }
                // The space and "~" are the first and last printable ASCII characters.
                if (password.Any(c => c is < ' ' or > '~'))
                    return "The password contains unsupported characters.";
                break;
        }
        return null;
    }

    /// <summary>A WPA key can be given as 64 hex digits instead of a passphrase.</summary>
    // "static" means it belongs to the type and not to one object: WifiNetwork.IsRawKey(text).
    // "=>" after a method header is shorthand for a body that is a single return statement.
    public static bool IsRawKey(string password) =>
        password.Length == 64 && password.All(char.IsAsciiHexDigit);

    // Keeps the password out of logs and exception messages.
    // ToString() is Python's __str__. "override" replaces the version we inherited. The one that a
    // record generates would print every property, including the password, so we write our own.
    // $"..." is an interpolated string: exactly Python's f"...".
    public override string ToString() => $"{Ssid} ({Security})";
}
