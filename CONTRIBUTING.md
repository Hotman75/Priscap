# Contributing

## Set up
You need Windows 10 or 11, the .NET SDK named in `global.json`, and Node.js 26.

```powershell
npm --prefix ui ci
dotnet build App.slnx
dotnet test --solution App.slnx
npm --prefix ui run test
npm --prefix ui run test:browser
```

To build on another drive, copy `build/Local.props.example` to `build/Local.props`.

## No printer needed
`tools/PrinterSim` runs simulated printers on your computer, and `tools/Cli` shows what the app sees:

```powershell
dotnet run --project tools/PrinterSim
dotnet run --project tools/Cli -- discover --loopback
```

## Share how your printer answers
`tools/Recorder` saves the answers of a real printer. It only reads: it never prints and never changes a setting.
It removes serial numbers, addresses, names and network details, and refuses a page that holds a field it does not know.
Read the files yourself before you share them.

## Rules
- `src/App` and the protocol libraries do not use any Windows API.
- The core returns message keys, never sentences. Texts live in `ui/locales`; `en.json` is the reference.
- Nothing is written to a printer without a click from the user.
- After a change in `src/Bridge`, run `dotnet run --project tools/BridgeGen -- ui/bridge/contract.generated.ts`.
- Dependencies must have a license compatible with MIT. After a change, run `node scripts/build-notices.mjs <NuGet packages folder>` in `ui`.
- The product name is only written in `build/Product.props`. Code says `PrinterApp`.

## Packages
```powershell
./packaging/portable/New-PortableArchive.ps1   # runs without installation
./packaging/installer/New-Installer.ps1 -Compiler <path of ISCC.exe>   # needs Inno Setup 7
./packaging/msix/New-DevPackage.ps1            # needs the Windows SDK
```
