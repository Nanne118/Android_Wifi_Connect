# Code guide

How the program works, for someone who knows Python and C++ and is new to C#. The source files contain detailed comments; this page shows how they fit together.

The diagrams are written in Mermaid. GitHub shows them automatically. If the VS Code preview shows only text, install the extension "Markdown Preview Mermaid Support".

## The big picture

An arrow means "uses".

```mermaid
flowchart TD
    Program["Program.cs<br/>Main()"] --> App["App.axaml.cs<br/>chooses the Wi-Fi store"]
    App --> Main["MainWindow<br/>two tabs"]
    Main --> Share["ShareView<br/>laptop to phone"]
    Main --> Receive["ReceiveView<br/>phone to laptop"]

    Share --> QrView["QrView<br/>draws the QR code"]
    Receive --> Camera["CameraScanner<br/>webcam"]
    Receive --> Pixel["PixelImage<br/>picture as bytes"]
    Camera --> Pixel

    Share --> Text["WifiQrText<br/>network and QR text"]
    Receive --> Text
    Share --> Codec["QrCodec<br/>text and pixels"]
    Receive --> Codec
    Camera --> Codec

    Share --> Store["IWifiStore<br/>interface"]
    Receive --> Store
    Store -. "implemented by" .-> WinStore["WindowsWifiStore"]
    WinStore --> Api["WlanApi<br/>calls wlanapi.dll"]
    WinStore --> Profile["WindowsProfile<br/>network and XML"]
    WinStore --> Elevated["ElevatedReader<br/>administrator prompt"]
```

There are three projects:

| Project | Contents |
|---|---|
| `src/WifiConnect.Core` | The logic, without any user interface |
| `src/WifiConnect.App` | The windows, webcam and drawing |
| `tests/WifiConnect.Core.Tests` | Automated tests of the core |

## Sharing: laptop to phone

```mermaid
flowchart TD
    A["Click a network<br/>ShowSelection()"] --> B["Click Show QR code<br/>ToggleQrAsync()"]
    B --> C["WindowsWifiStore.ReadAsync()"]
    C --> D["WlanApi.ProfileXml()<br/>asks Windows for the profile"]
    D --> E{"Is the password<br/>protected?"}
    E -- "no" --> H["WindowsProfile.FromXml()<br/>XML to WifiNetwork"]
    E -- "yes" --> F{"Administrator prompt<br/>ElevatedReader"}
    F -- "approved" --> H
    F -- "refused" --> X["Show an error message"]
    H --> I["WifiQrText.Format()<br/>WifiNetwork to text"]
    I --> J["QrCodec.Encode()<br/>text to black and white modules"]
    J --> K["QrView.Render()<br/>draws them on the screen"]
    K --> L["The phone scans the code"]
```

## Receiving: phone to laptop

```mermaid
flowchart TD
    A["Click Start camera"] --> B["CameraScanner.OnFrame()<br/>for every picture"]
    B --> C["PixelImage.Load()<br/>picture to pixels"]
    C --> D["QrCodec.Decode()<br/>pixels to text"]
    D --> E{"QR code<br/>found?"}
    E -- "no: next picture" --> B
    E -- "yes" --> G["ShowScanned()"]
    F["Open image<br/>ReadImageAsync()"] --> G
    G --> H{"WifiQrText.TryParse()<br/>valid Wi-Fi code?"}
    H -- "no: show why,<br/>keep looking" --> B
    H -- "yes" --> I["Stop the camera and<br/>show the network"]
    I --> J["Click Save<br/>WindowsWifiStore.Save()"]
    J --> K{"Already<br/>saved?"}
    K -- "no" --> M["WlanApi.SetProfile()<br/>Windows stores it"]
    K -- "yes" --> L["Ask to replace it"]
    L -- "second click" --> M
```

## The administrator prompt

A running program cannot be given more rights, so the app briefly starts a second copy of itself.

```mermaid
sequenceDiagram
    participant App as Normal app
    participant Win as Windows
    participant Copy as Elevated copy
    App->>App: create a private pipe
    App->>Win: start a copy as administrator
    Win->>Win: ask the user for approval
    Win->>Copy: start, if approved
    Copy->>App: connect to the pipe
    Copy->>Win: read one profile
    Win-->>Copy: profile with password
    Copy-->>App: send it through the pipe
    Copy->>Copy: exit
```

## Suggested reading order

From easy to hard. Skip what you do not understand yet, and come back to it later.

1. `WifiNetwork.cs`: the data. Types, records, null, patterns.
2. `WifiQrText.cs`: working with text. Dictionaries, loops, `out` parameters.
3. `WifiQrTextTests.cs`: how that code is used and tested.
4. `IWifiStore.cs` and `WindowsWifiStore.cs`: interfaces and LINQ.
5. `WindowsProfile.cs`: tuples and XML.
6. `Program.cs`, `App.axaml.cs`, `MainWindow.axaml.cs`: how the app starts.
7. `ShareView.axaml` with `ShareView.axaml.cs`: events and `async`.
8. `QrCodec.cs` and `QrView.cs`: pixels and drawing.
9. `ReceiveView.axaml.cs`, `CameraScanner.cs`, `PixelImage.cs`: threads.
10. `WlanApi.cs` and `ElevatedReader.cs`: calling C code, and two cooperating processes.

## C# next to Python and C++

| C# | Python | C++ |
|---|---|---|
| `var x = 5;` | `x = 5` | `auto x = 5;` |
| `string? s` | `s: str \| None` | `std::optional<std::string>` |
| `a ?? b` | `a if a is not None else b` | none |
| `a?.Length` | `len(a) if a is not None else None` | none |
| `$"Hi {name}"` | `f"Hi {name}"` | `std::format("Hi {}", name)` |
| `x => x + 1` | `lambda x: x + 1` | `[](auto x) { return x + 1; }` |
| `List<int>` | `list[int]` | `std::vector<int>` |
| `Dictionary<string, int>` | `dict[str, int]` | `std::unordered_map<std::string, int>` |
| `items.Where(f).Select(g)` | `(g(x) for x in items if f(x))` | `items \| views::filter(f) \| views::transform(g)` |
| `foreach (var x in items)` | `for x in items:` | `for (auto& x : items)` |
| `using var f = ...;` | `with ... as f:` | a destructor (RAII) |
| `interface IStore` | `class Store(Protocol)` | a class with only pure virtual functions |
| `record Point(int X, int Y);` | `@dataclass(frozen=True)` | a `struct` with `operator==` |
| `throw` / `catch` | `raise` / `except` | `throw` / `catch` |
| `this` | `self` | `this` |

### Differences to watch for

- **Classes are references.** After `var b = a;` both names refer to the same object, as in Python. In C++ this would make a copy.
- **A `struct` is copied,** as in C++. In C#, `struct` and `class` really differ. `int`, `bool` and `Guid` are structs.
- **No `delete`.** The garbage collector frees memory. Use `using` for other things, such as files, handles and the camera.
- **No header files.** The order of classes and methods does not matter.
- **`==` on strings compares the text,** as in Python.
- **`'a'` is a `char` and `"a"` is a `string`,** as in C++.
