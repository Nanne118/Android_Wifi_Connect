# Learning C# with this project

For someone who knows Python and C++ and is new to C#. The [code guide](code-guide.md) has the flow diagrams, the full reading order and a table comparing the three languages.

## Read these first

Together they cover much of the basic C# used here.

1. [WifiNetwork.cs](../src/WifiConnect.Core/WifiNetwork.cs): the data
2. [WifiQrText.cs](../src/WifiConnect.Core/WifiQrText.cs): turning a network into QR text and back
3. [WifiQrTextTests.cs](../tests/WifiConnect.Core.Tests/WifiQrTextTests.cs): examples of that code in use

A good way to explore is to set a breakpoint in `TryParse` and step through a test. In VS Code this needs Microsoft's "C# Dev Kit" extension.

## Then: the quiz

Tell Claude **"quiz me"** after reading those three files.

- One question at a time, such as "what does this line do?" or "what breaks if we remove this?"
- Claude explains whatever is not clear, comparing it with Python or C++.
- Next topics: interfaces, `async` and threads.
- After that: write a small feature yourself.

## Progress

- [ ] Read the first three files
- [ ] Quiz 1: types, records, null, patterns, dictionaries, `out` parameters
- [ ] Quiz 2: interfaces and LINQ
- [ ] Quiz 3: events, `async` and threads
- [ ] Write a small feature
