# Go BACnet Workbench

A Windows desktop application for discovering BACnet devices, inspecting objects,
editing properties, and troubleshooting building automation networks.

**[Download the Windows installer](https://github.com/cplymill/go-bacnet-workbench/releases/latest)**

Windows is the primary supported application. The installer includes the runtime
and compiled BACnet engine; Go and .NET are not required to use it.

To update Windows, close Workbench and run the newer MSI. For Apple Silicon
and Intel downloads, installation and release-specific limitations, see the
[Mac installation guide](docs/MAC_PREVIEW.md).

Start with the [user guide](docs/USER_GUIDE.md) for discovery, property editing,
watches, snapshots and exports. The [product specification](docs/SPECIFICATION.md)
lists supported controls, platform differences and limits.

![Go BACnet Workbench on Windows reading a device's objects and properties](docs/images/windows-explorer.png)

Actual Windows 0.2.19 application connected to a device.

## Windows quick start

1. In connection settings, choose the BACnet transport and network interface.
2. Select **Connect and discover**, then choose a device and a point in the
   left-hand list.
3. Use **Explorer** for properties, **Watch & trends** for sampling and
   **Snapshots** for baseline comparison.

## Source and licensing

The application source, including its stdio adapter, is available under
[Apache License 2.0](LICENSE.txt). Apache permits commercial use and provides the
application without warranty, subject to applicable law.

The **Go BACnet Stack implementation is proprietary and is not included in this
repository or its Git history**. Official downloads contain its compiled engine
under the separate [engine binary license](ENGINE-LICENSE.txt). That license
permits use with Workbench and redistribution of the unmodified engine with
Workbench, including modified Workbench applications; it does not grant a general
SDK or integration license. Third-party components retain their own licenses.
See [NOTICE](NOTICE).

## Building the application interface

Install the .NET 10 SDK. Obtain the compiled engine from the official release or
your installed Windows application. Keep its license and third-party notices with
redistributed builds. On Windows:

```powershell
./desktop/build-public.ps1 -EngineDirectory "$env:LOCALAPPDATA/Programs/Go BACnet Workbench"
./bin/public-win-x64/GoBACnetWorkbench.exe
```

The public build compiles the interface and copies the supplied engine and notices.
It does not need or download proprietary stack source. You can also build the Mac
interface with `dotnet publish desktop/CrossPlatform/Workbench.CrossPlatform.csproj
-c Release -r osx-arm64 --self-contained true`; assembling an application bundle
requires the matching Mac engine and its release resources.

The Go adapter source imports the proprietary stack's public Go API. Rebuilding
that adapter requires a separately licensed stack development checkout; the
relative replacement in `go.mod` documents the maintainer's dependency, not an
included SDK. Ordinary application contributors can modify the C# interface and
use the official compiled engine.

See [Contributing](CONTRIBUTING.md) for local checks and release workflow. The
[v0.2.35 release notes](https://github.com/cplymill/go-bacnet-workbench/releases/tag/v0.2.35) identify the shipped
packages. The [v0.2.35 verification record](docs/releases/0.2.35.json) lists
their SHA-256 checksums, the source commit and the checks run on each platform.
