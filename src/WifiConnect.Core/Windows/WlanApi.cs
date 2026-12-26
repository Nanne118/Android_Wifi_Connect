// THE MOST C-LIKE FILE. Windows offers its Wi-Fi functions in wlanapi.dll, a C library. Calling a
// C function from C# is named P/Invoke (Platform Invoke); Python's version of it is ctypes. The
// declarations are at the bottom of this file, and the methods above them wrap the raw pointers and
// error codes, so that no other file has to deal with those.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace WifiConnect.Core.Windows;

/// <summary>Thin wrapper around the Windows Native Wi-Fi API.</summary>
[SupportedOSPlatform("windows")]
// IDisposable promises a Dispose() method for cleaning up. C# has a garbage collector for memory,
// but it knows nothing about a Windows handle. Callers write "using var api = new WlanApi();",
// and Dispose() then runs at the end of the block, even after an exception. That is Python's "with"
// or a destructor (RAII) in C++.
internal sealed class WlanApi : IDisposable
{
    // Error numbers from winerror.h, given names so the code below is readable.
    private const int ErrorAccessDenied = 5;
    private const int ErrorAlreadyExists = 183;
    private const int ErrorNotFound = 1168;
    private const int ErrorServiceNotActive = 1062;
    private const uint GetPlaintextKey = 4;

    // WLAN_INTERFACE_INFO: GUID, WCHAR[256], state. WLAN_PROFILE_INFO: WCHAR[256], flags.
    // Sizes in bytes of the C structs that Windows returns. A Windows WCHAR is 2 bytes, so
    // WCHAR[256] takes 512 bytes.
    private const int ListHeaderSize = 8;
    private const int InterfaceInfoSize = 16 + 512 + 4;
    private const int ProfileInfoSize = 512 + 4;

    // IntPtr is an integer as wide as a pointer; we use it for void* and for handles.
    // A private field starts with "_" by convention.
    private readonly IntPtr _handle;

    // The constructor: same name as the class, no return type. "out _" throws away an output that
    // we do not need.
    public WlanApi() => Check(WlanOpenHandle(2, IntPtr.Zero, out _, out _handle));

    // Returns the identifiers of the Wi-Fi adapters in this computer. A Guid is a 128-bit ID.
    public IReadOnlyList<Guid> Interfaces()
    {
        Check(WlanEnumInterfaces(_handle, IntPtr.Zero, out var list));
        try
        {
            // This is LINQ, the C# answer to Python's comprehensions:
            //   Range  = range(0, count), where count is the first integer in the memory block
            //   Select = apply a function to every element (map)
            //   ToList = run it and collect the results. Before this call nothing has happened yet, just as
            //            with a Python generator.
            // "list + ListHeaderSize + i * Size" is ordinary pointer arithmetic, counted in bytes.
            // Marshal copies data between C memory and C# objects.
            return Enumerable.Range(0, Marshal.ReadInt32(list))
                .Select(i => Marshal.PtrToStructure<Guid>(list + ListHeaderSize + i * InterfaceInfoSize))
                .ToList();
        }
        // "finally" always runs. Windows allocated this memory, so the garbage collector will not free
        // it; we have to, as with malloc and free.
        finally
        {
            WlanFreeMemory(list);
        }
    }

    // The same approach: walk through a C array and read the name at the start of each struct.
    public IReadOnlyList<string> ProfileNames(Guid adapter)
    {
        Check(WlanGetProfileList(_handle, adapter, IntPtr.Zero, out var list));
        try
        {
            return Enumerable.Range(0, Marshal.ReadInt32(list))
                .Select(i => Marshal.PtrToStringUni(list + ListHeaderSize + i * ProfileInfoSize)!)
                .ToList();
        }
        finally
        {
            WlanFreeMemory(list);
        }
    }

    /// <summary>Returns the profile XML, or null when this adapter does not have the profile.</summary>
    public string? ProfileXml(Guid adapter, string name)
    {
        // "ref" is like a C++ reference: Windows reads this variable and may also change it.
        // "out" is a reference that is only written.
        var flags = GetPlaintextKey;
        var error = WlanGetProfile(_handle, adapter, name, IntPtr.Zero, out var xml, ref flags, IntPtr.Zero);
        if (error == ErrorNotFound)
            return null;
        Check(error);
        try
        {
            return Marshal.PtrToStringUni(xml);
        }
        finally
        {
            WlanFreeMemory(xml);
        }
    }

    // The last output, a detailed reason code, is ignored with "out _".
    public SaveResult SetProfile(Guid adapter, string xml, bool overwrite)
    {
        var error = WlanSetProfile(_handle, adapter, 0, xml, null, overwrite, IntPtr.Zero, out _);
        if (error == ErrorAlreadyExists)
            return SaveResult.AlreadyExists;
        Check(error);
        return SaveResult.Saved;
    }

    public void DeleteProfile(Guid adapter, string name) =>
        Check(WlanDeleteProfile(_handle, adapter, name, IntPtr.Zero));

    public void Dispose() => WlanCloseHandle(_handle, IntPtr.Zero);

    // C functions report failure through a return value, which is easy to forget. Here every error
    // code becomes an exception, with a message a user can understand.
    private static void Check(int error)
    {
        if (error == 0)
            return;
        throw new WifiStoreException(error switch
        {
            ErrorAccessDenied => "Windows denied access to this Wi-Fi network.",
            ErrorServiceNotActive => "The Windows Wi-Fi service is not running.",
            _ => $"Windows reported a Wi-Fi error: {Marshal.GetPInvokeErrorMessage(error)} ({error})",
        });
    }

    // From here on: the declarations. "extern" means the body is somewhere else, namely in the DLL.
    // C# converts simple types itself. With CharSet.Unicode a C# string is passed as a
    // const wchar_t*. "in Guid" passes a pointer to read-only data, like const GUID& in C++.
    [DllImport("wlanapi.dll")]
    private static extern int WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);

    [DllImport("wlanapi.dll")]
    private static extern int WlanCloseHandle(IntPtr handle, IntPtr reserved);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr memory);

    [DllImport("wlanapi.dll")]
    private static extern int WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);

    [DllImport("wlanapi.dll")]
    private static extern int WlanGetProfileList(IntPtr handle, in Guid adapter, IntPtr reserved, out IntPtr list);

    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
    private static extern int WlanGetProfile(IntPtr handle, in Guid adapter, string name, IntPtr reserved,
        out IntPtr xml, ref uint flags, IntPtr access);

    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
    private static extern int WlanSetProfile(IntPtr handle, in Guid adapter, uint flags, string xml,
        string? security, bool overwrite, IntPtr reserved, out uint reason);

    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
    private static extern int WlanDeleteProfile(IntPtr handle, in Guid adapter, string name, IntPtr reserved);
}
