# Roadmap: Android Wifi Connect

Share saved Wi-Fi networks between a Windows or Linux laptop and an Android phone, in both directions, over Bluetooth or QR code.

Status: QR sharing works in both directions between Windows and a Samsung Galaxy phone (tested 2026-12-26). Linux (phase 2) is next. Bluetooth and Shizuku are postponed. Last updated 2026-12-26.

## 1. Goals

- List the Wi-Fi networks saved on the laptop and choose which to share.
- Send networks to the phone, and receive networks from it.
- QR codes for one network at a time: shown on screen, or scanned with the webcam.
- Later: Bluetooth, for transferring several networks at once.
- Work offline, with no account or cloud service.

**Not in version 1:** Bluetooth, Shizuku, a phone app, enterprise Wi-Fi (802.1X/EAP), automatic background sync, iOS, macOS.

## 2. What the platforms allow

| Action | Possible? | Condition |
|---|---|---|
| Windows: read saved passwords | Yes | Administrators only, by default [1] |
| Windows: add a network | Yes | Default permissions let all users add an all-user profile [2] |
| Linux: read and add networks | Yes, through NetworkManager's D-Bus API [3][4] | May show an authorization prompt; to be tested per distribution |
| Android: add networks | Yes, Android 11+ | The user approves a system dialog [5] |
| Android: read saved passwords | **Not with a normal app** | Needs Shizuku or root (below) |
| Bluetooth transfer | Yes | Needs our own app on the phone |
| QR transfer | Yes | Works with the phone's built-in Wi-Fi sharing and scanning; no app needed |

### The main constraint: getting passwords out of Android

Android restricts the call that returns saved networks with their passwords to system apps. Since Android 11 the `shell` user may also use it, and [Shizuku](https://shizuku.rikka.app/guide/setup/) lets an app borrow that access without root [6]. Without root, Shizuku has to be started again after every phone reboot [7].

For now, the phone's own Wi-Fi share QR code is scanned with the laptop webcam, one network at a time. This needs no phone app. Bulk export through Shizuku is a later, optional phase.

## 3. Design

This is the full design. Version 1 contains only the desktop app's Wi-Fi store, QR generator and webcam scanner.

```
 Laptop (Windows / Linux)                     Android phone
 +---------------------------+                +---------------------------+
 | Desktop app               |   Bluetooth    | Companion app             |
 |  - Wi-Fi store (per OS)   | <--RFCOMM----> |  - Add networks (dialog)  |
 |  - Bluetooth client       |                |  - Read networks (Shizuku)|
 |  - QR generator           |                |  - Bluetooth server       |
 |  - Webcam scanner         | <--QR code---> |                           |
 +---------------------------+                +---------------------------+
                                  QR also works with the built-in
                                  Android Wi-Fi screens, without the app
```

### Technology

| Part | Choice | Why |
|---|---|---|
| Desktop app | C# on .NET 10 (LTS, supported to November 2028 [8]) with Avalonia 12 | One UI for both systems, and direct access to the Windows and Linux system APIs |
| Windows Wi-Fi | Native Wi-Fi API (`wlanapi`) | Avoids parsing `netsh` output, which changes with the system language |
| Linux Wi-Fi | NetworkManager over D-Bus | Used by most desktop distributions |
| Bluetooth, Windows | RFCOMM through Winsock or WinRT | Winsock can find our service by its ID [9] |
| Bluetooth, Linux | BlueZ over D-Bus (`RegisterProfile`, `ConnectProfile`) [10] | Avoids relying on 32feet.NET, whose Linux support looks incomplete |
| Webcam | FlashCap | Has an Avalonia sample for Windows and Linux |
| QR codes | ZXing.Net | Generates and reads QR codes |
| Phone app | Kotlin with Jetpack Compose, Android 11+ | Direct access to Bluetooth, Wi-Fi and Shizuku |

**Alternatives considered**

- *Flutter:* one codebase for all three systems, but the Bluetooth, Wi-Fi and Shizuku parts would still be native code for each platform.
- *Python with Qt:* quick to prototype, but harder to package and to integrate with Windows Bluetooth.
- *Bluetooth Low Energy:* works, but small packets add complexity with no benefit for this use.

### Bluetooth

- The phone is always the server and the laptop always the client, on both operating systems. Networks still travel both ways over the connection, and each platform needs only one role.
- Devices pair through the normal system Bluetooth settings.
- Messages are length-prefixed JSON with a version number: `hello`, `list`, `request`, `networks`, `result`, `error`.
- The network list shows names and security types only. Passwords are sent only for networks the user selected.

### Shared network format

SSID (as bytes, since names are not always valid text), security type (open, WPA2, WPA2/WPA3, WPA3), password, and hidden flag. WEP can be read but shows a warning.

### QR format

The standard `WIFI:T:WPA;S:name;P:password;;` text, with `\ ; , " :` escaped [11]. The reference has no WPA3 type. The app reads and writes `T:SAE` for WPA3; whether the phone accepts it still has to be tested.

### Security

- Accept only paired devices over an encrypted Bluetooth connection.
- The receiver confirms every import. The phone also confirms every export.
- Never write passwords to logs, crash reports or temporary files. Do not store them in the app.
- Hide passwords and QR codes until the user asks to see them.
- On Windows the main app runs without administrator rights. It first tries to read a password normally, which works for networks it saved itself. Otherwise a second, elevated copy of the app asks for approval, returns that one network over a private pipe, and exits.
- Treat all received data as untrusted: limit sizes, validate fields, and escape text placed in Windows profile XML.
- Known Bluetooth risk: another app on the phone could imitate our service. Phase 4 decides whether to add a one-time key exchanged by QR code.

## 4. Phases

Each phase ends with something that can be tested.

### Phase 1: QR sharing on Windows (goal reached)

- [x] Shared network format and automated tests
- [x] List saved networks and read a selected password
- [x] Show a network as a QR code
- [x] Scan a QR code with the webcam, or open an image of one
- [x] Save a scanned network to Windows, asking before replacing one
- [x] Phone scans a code from the laptop
- [x] Webcam scans the phone's own Wi-Fi share code
- [ ] Administrator prompt checked with a network the app did not save
- [ ] WPA3 code checked with the phone

**Done when:** one network goes each way between laptop and phone. Reached on 2026-12-26; the two open checks above remain.

### Phase 2: QR sharing on Linux (next)
- [ ] NetworkManager list, read and add, with its permission prompts checked
- [ ] Webcam support tested
- [ ] Clear message when NetworkManager is not in use

**Done when:** the Phase 1 test passes on Linux.

### Phase 3: Release of the QR version
- [ ] Security review
- [ ] Windows installer and Linux package (format to be chosen)
- [ ] User guide

**Done when:** a clean install works on each system using only the guide.

### Phase 4 (later): Bluetooth, laptop to phone
- [ ] Test RFCOMM between the phone and an unpackaged Windows app, and through BlueZ on Linux
- [ ] Confirm the maximum number of networks per Android "add networks" dialog (reported as five, not verified)
- [ ] Android app with Bluetooth permissions and service
- [ ] Message protocol, with the same test files used by both apps
- [ ] Bluetooth client on Windows and Linux
- [ ] Save received networks through the Android dialog, with a result per network
- [ ] Decide on the one-time key

**Done when:** ten networks selected on the laptop are saved on the phone.

### Phase 5 (later): Bluetooth, phone to laptop, with Shizuku
- [ ] Test that Shizuku returns saved networks with passwords on the target Samsung phone
- [ ] Shizuku setup guide and status in the phone app
- [ ] Select and send saved networks
- [ ] Preview on the laptop, with duplicates marked
- [ ] QR guidance when Shizuku is not running

**Done when:** several saved networks go from phone to laptop in one transfer.

### Other ideas
Encrypted backup file, comparing both devices to find missing networks, enterprise Wi-Fi, NFC tags.

## 5. Risks

| Risk | Effect | Response |
|---|---|---|
| Shizuku access is blocked on Samsung or by an Android update | No bulk export from the phone | Test before starting Phase 5; QR stays available |
| Shizuku stops after each reboot | Extra step for the user | Show its status and explain how to restart it |
| Linux differs between distributions | Prompts or missing services | Support one distribution first |
| Bluetooth needs separate code per system | More work and testing | One small interface, one role per platform |
| WPA3 QR codes differ between phones | Scan fails | Test in Phase 1, and change the written form if needed |
| Android developer verification expands beyond its first four countries, planned for 2027 onward [12] | Extra steps to install the APK | Installing through ADB remains possible; a free limited account covers up to 20 devices |

## 6. Decisions

- **Decided:** QR sharing first. Bluetooth and Shizuku come later.
- **Open:** which Linux distribution comes first, and on which machine? This is needed for Phase 2.
- **Open:** personal use or public release? This affects Phase 3.

## 7. Sources

1. [Microsoft: WlanGetProfile](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlangetprofile)
2. [Microsoft: WlanSetProfile](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlansetprofile)
3. [NetworkManager: Settings.Connection](https://networkmanager.dev/docs/api/latest/gdbus-org.freedesktop.NetworkManager.Settings.Connection.html)
4. [NetworkManager: Settings](https://networkmanager.dev/docs/api/latest/gdbus-org.freedesktop.NetworkManager.Settings.html)
5. [Android: Save networks](https://developer.android.com/develop/connectivity/wifi/wifi-save-network-passpoint-config)
6. [WiFiList: reading saved networks through Shizuku](https://github.com/zacharee/WiFiList). See also [WiFi Password Manager](https://github.com/Khh-vu/wifi-password-manager) (MIT), a useful reference that was updated in November 2026.
7. [Shizuku user manual](https://shizuku.rikka.app/guide/setup/)
8. [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
9. [Microsoft: Bluetooth and connect](https://learn.microsoft.com/en-us/windows/win32/bluetooth/bluetooth-and-connect)
10. BlueZ: [ProfileManager](https://github.com/bluez/bluez/blob/master/doc/org.bluez.ProfileManager.rst), [Device](https://github.com/bluez/bluez/blob/master/doc/org.bluez.Device.rst)
11. [ZXing: Barcode contents](https://github.com/zxing/zxing/wiki/Barcode-Contents)
12. [Android developer verification](https://developer.android.com/developer-verification)

Also used: [FlashCap](https://www.nuget.org/packages/FlashCap), [Avalonia](https://www.nuget.org/packages/Avalonia), [32feet.NET](https://github.com/inthehand/32feet), [Android Bluetooth connections](https://developer.android.com/develop/connectivity/bluetooth/connect-bluetooth-devices).
