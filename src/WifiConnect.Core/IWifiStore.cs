// Describes what the app needs from the operating system, without saying how it is done.

namespace WifiConnect.Core;

public enum SaveResult
{
    Saved,
    AlreadyExists,
}

/// <summary>Access to the Wi-Fi networks saved in the operating system.</summary>
// An interface is a list of methods that a class promises to have. In C++ this would be an
// abstract class with only pure virtual functions; in Python, an ABC or Protocol. By convention
// the name starts with "I".
//
// Why it is here: the windows of the app only know IWifiStore. Windows support is one class that
// implements it. Linux support will be a second one, and the screens will not need to change.
public interface IWifiStore
{
    // A list that the caller can read but not modify.
    IReadOnlyList<string> ListNames();

    /// <summary>Reads a network with its password. May ask the user for permission.</summary>
    // Task<T> is "a T that will be ready later", like an awaitable in Python or std::future<T> in
    // C++. By convention the names of such methods end in "Async".
    Task<WifiNetwork> ReadAsync(string name);

    SaveResult Save(WifiNetwork network, bool overwrite);
}

/// <summary>A failure with a message that is suitable to show to the user.</summary>
// Our own exception type. ": Exception" is inheritance and "(message)" passes the text on to the
// base class, like super().__init__(message). The parameters right after the class name are a
// "primary constructor", a short way to write a simple constructor.
public class WifiStoreException(string message) : Exception(message);
