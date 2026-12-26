// Windows cannot give extra rights to a program that is already running. So we start a second copy
// of ourselves as administrator, let that copy read ONE password, and have it send the answer back:
//
//     normal app                                 elevated copy
//     ReadXmlAsync()                             RunHelper()
//       1. creates a private named pipe
//       2. starts the copy (Windows asks "Yes/No")
//       3. waits                          <----  4. connects to the pipe
//       6. reads the answer               <----  5. reads the password and writes it to the pipe
//                                                7. exits
//
// A named pipe is a connection between two programs on the same computer; a bit like a local
// socket. The large, permanent part of the app never has administrator rights.

using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace WifiConnect.Core.Windows;

/// <summary>
/// Reads one profile with administrator rights. The app starts a second copy of itself, elevated,
/// which sends the profile back over a private named pipe and exits. Nothing is written to disk.
/// </summary>
[SupportedOSPlatform("windows")]
public static class ElevatedReader
{
    public const string Argument = "--read-profile";
    private const int ErrorCancelled = 1223;
    // The first character of the answer says whether the rest is a profile or an error message.
    private const char Success = '+';
    private const char Failure = '-';

    // PART 1: runs in the normal app.
    internal static async Task<string> ReadXmlAsync(string name)
    {
        // A random name, so that other programs cannot guess it in advance.
        var pipeName = $"WifiConnect-{Guid.NewGuid():N}";
        // "await using" is "using" for things whose cleanup is asynchronous (Python: "async with").
        await using var pipe = CreatePipe(pipeName);

        // { Name = value } after a constructor call sets properties straight away.
        // Verb "runas" is what makes Windows show the administrator prompt.
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        start.ArgumentList.Add(Argument);
        start.ArgumentList.Add(pipeName);
        // Base64 avoids any quoting problems with unusual network names.
        start.ArgumentList.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(name)));

        try
        {
            // Off the UI thread: starting an elevated process blocks until the prompt is answered.
            // Task.Run moves work to a background thread. The window would otherwise freeze here.
            using var process = await Task.Run(() => Process.Start(start));
        }
        // "when" makes this catch apply only if the condition holds. Clicking "No" at the prompt gives
        // error 1223, which we turn into a clear message. Other errors pass through.
        catch (Win32Exception e) when (e.NativeErrorCode == ErrorCancelled)
        {
            throw new WifiStoreException("Administrator approval is needed to read a saved password.");
        }

        // A CancellationToken is how C# asks a running operation to stop. This one fires by itself after
        // 20 seconds, in case the copy never answers.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            await pipe.WaitForConnectionAsync(timeout.Token);
            using var reader = new StreamReader(pipe, Encoding.UTF8);
            var reply = await reader.ReadToEndAsync(timeout.Token);
            // Patterns on a string: does it start with '+' or '-'? ".. var xml" catches the remainder.
            return reply switch
            {
                [Success, .. var xml] => xml,
                [Failure, .. var message] => throw new WifiStoreException(message),
                _ => throw new WifiStoreException("The password could not be read."),
            };
        }
        catch (OperationCanceledException)
        {
            throw new WifiStoreException("Reading the password took too long.");
        }
    }

    /// <summary>Entry point for the elevated copy of the app.</summary>
    // PART 2: runs in the elevated copy. Program.cs calls it instead of opening a window.
    public static int RunHelper(string pipeName, string encodedName)
    {
        // "." means this computer.
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
        pipe.Connect(10_000);

        string reply;
        try
        {
            var xml = WindowsWifiStore.ReadXml(Encoding.UTF8.GetString(Convert.FromBase64String(encodedName)));
            reply = WindowsProfile.IsKeyProtected(xml)
                ? Failure + "Windows did not allow this password to be read."
                : Success + xml;
        }
        // Errors go back over the pipe too, so the normal app can show them.
        catch (Exception e) when (e is WifiStoreException or FormatException)
        {
            reply = Failure + e.Message;
        }

        pipe.Write(Encoding.UTF8.GetBytes(reply));
        return 0;
    }

    // Decides who may use the pipe. Access rules in Windows refer to a SID, the unique ID of a user
    // or group. Accounts that are not listed here get no access.
    internal static NamedPipeServerStream CreatePipe(string pipeName)
    {
        // Administrators are included because the prompt may be answered with a different account.
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(
            WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance, 0, 0, security);
    }
}
