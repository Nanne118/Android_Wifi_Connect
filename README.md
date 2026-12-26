# Android Wifi Connect

Share Wi-Fi networks between a laptop and an Android phone with QR codes. No phone app is needed.

- **Share:** pick a network saved on the laptop and scan its QR code with the phone.
- **Receive:** open the phone's own Wi-Fi QR code, then scan it with the webcam or open an image of it.

Works on Windows. Linux is next; Bluetooth is planned for later. See [roadmap.md](roadmap.md).

## Run

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then:

```
dotnet run --project src/WifiConnect.App
```

Windows may ask for administrator approval when you share a network, because it protects saved passwords.
Passwords are never written to disk or logged by this app. A QR code contains the password in readable form,
so only show it to people you trust.

## Test

```
dotnet test
```

Set `WIFICONNECT_LIVE_TESTS=1` to also save, read and delete temporary test networks in Windows.

## Read the code

The source is commented for readers who are new to C#. Start with the [code guide](docs/code-guide.md), which has flow diagrams and a reading order.

## Limits

Enterprise (802.1X) networks cannot be shared. WEP networks can be shared but not saved.
