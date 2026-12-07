# DuckDNS Updater

A beautiful, modern **Windows 11** system-tray app that keeps your [DuckDNS](https://www.duckdns.org) dynamic hostname's IP address in sync automatically. Written in **C# / WPF** — no Java required. Pick the **portable** build below if you don't want to install the .NET runtime.

![Language](https://img.shields.io/badge/C%23-WPF-9cf) ![Target](https://img.shields.io/badge/.NET-10-blue) ![License](https://img.shields.io/badge/license-GPL--2.0-blue)

## Features

- **Dark, modern UI** — rounded corners, status cards, live update countdown, activity log
- **Several domains at once** — type `vidlab, audiolab` and every one is kept in sync (one token, one request); the DuckDNS card shows a ✓/✗ per domain
- **Instant refresh on launch**, then updates on your chosen interval (1–60 minutes)
- **Smart IP detection** — queries 4 public-IP providers, skips pointless updates when your IP hasn't changed
- **System tray** — right-click menu: Open / Force Update Now / Copy Domain / What's My IP? / Exit
- **One-click copy** — public IP and full domain (`myhostname.duckdns.org`) from the UI or tray
- **Start with Windows** option (registry-based)
- **Minimize to tray** when closing
- **Update notifications** toggle, masked token field with show/hide
- Settings stored in `%APPDATA%\DuckDnsUpdater\settings.json`

## Downloads

Two ready-to-run builds are produced by the GitHub Action (see `Releases`):

| Build | File(s) | Size | Requires |
|---|---|---|---|
| **compact** | `DuckDnsUpdater.exe` | ~380 KB | .NET 10 Desktop Runtime |
| **portable** | `DuckDnsUpdater.exe` + 5 WPF DLLs | ~76 MB | nothing — runs anywhere |

> The portable build bundles the .NET runtime. The 5 `.dll` files next to it (`wpfgfx_cor3.dll`, `PresentationNative_cor3.dll`, `D3DCompiler_47_cor3.dll`, `PenImc_cor3.dll`, `vcruntime140_cor3.dll`) are WPF's native components and cannot be embedded into a single file — keep them together with the exe.

## Usage

1. Run the app (double-click the exe).
2. Enter your **domain** (just the subdomain, e.g. `myhostname`; for several, separate them with commas: `myhostname, otherhost`) and **token** from [duckdns.org](https://www.duckdns.org).
3. Click **Save & Apply** — the app validates your credentials and updates DuckDNS immediately.
4. That's it. The app keeps your IP in sync in the background. Closing the window minimizes it to the tray.

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.

Easiest way — produces both builds in `bin\`:

```powershell
.\publish.ps1
```

Or manually:

```powershell
# compact (framework-dependent, single file)
dotnet publish -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o bin\compact-publish

# portable (self-contained)
dotnet publish -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o bin\portable-publish
```

## System tray

- Double-click the duck icon → open the app
- Right-click → Open / Force Update Now / Copy Domain / What's My IP? / Exit

## Troubleshooting

### My antivirus flags the app as a virus (Malwarebytes "machinelearning-anomalous")

This is a **false positive** on freshly-compiled .NET binaries. It most commonly affects the `bin\Release` build intermediates. Fix:

1. Open Malwarebytes → **Settings** → **Security** → **Exclusions** → **Add Exclusions**
2. Add the app folder as an exclusion (or just run the `compact-publish` / `portable-publish` outputs — they aren't flagged).
3. Restore any quarantined copies from Malwarebytes → **Quarantine** if needed.

### I can't reach my IP / DNS

The app shows a **STATUS** card with a clear error message, and the **ACTIVITY** log records every check. Update interval resets automatically after each run.

## Project layout

```
DuckDnsUpdater/
├── DuckDnsUpdater.csproj
├── publish.ps1            # one-command build for both outputs
├── Models/AppSettings.cs  # JSON config in %APPDATA%
├── Services/
│   ├── DuckDnsService.cs  # IP providers, DNS resolve, update API
│   └── TrayService.cs     # system tray icon + menu
├── MainWindow.xaml        # main UI
├── IpDialog.xaml          # "What's My IP?" copyable dialog
└── .github/workflows/     # CI: build + release on tag
```

## License

[GPL-2.0](LICENSE). This project is an original C#/WPF reimplementation of the concept behind [DuckDNS Client](https://github.com/JozefJarosciak/DuckDNSClient) and is released under the same license.