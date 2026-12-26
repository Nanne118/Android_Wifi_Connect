# Project

Knowledge specific to Android_Wifi_Connect.

## Goal

A Windows / Linux app to share Wi-Fi networks with, and receive them from, Android devices.

## Decisions

- **2026-12-26: QR sharing first.** Bluetooth and Shizuku are later phases. QR needs no phone app, and Android does not let normal apps read saved Wi-Fi passwords. See [roadmap.md](../roadmap.md).
- **2026-12-26: C# / .NET 10 with Avalonia.** One interface for Windows and Linux, with direct access to each system's Wi-Fi API.

## Platform details

- **Windows passwords:** Microsoft documents reading them as administrator-only, but a non-elevated process could read back profiles it had saved itself (tested on Windows 11, 2026-12-26). The app therefore tries normally first and elevates only if the key comes back protected. Windows reports no error in that case.
- **Raw WPA keys:** Windows returns 64-digit hex keys in uppercase, whatever was saved.
- **Webcams:** FlashCap lists each Windows camera once per capture API. The app uses DirectShow only, to avoid duplicates.
- **WPA3 QR codes (unverified):** the app writes `T:SAE`. The ZXing format reference does not mention WPA3, so this needs testing with a real phone.

## Development

- The .NET 10 SDK on the original development laptop is a per-user install in `%LOCALAPPDATA%\Microsoft\dotnet` and is not on `PATH`. The `dotnet` on `PATH` there has no SDK.
