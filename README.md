<img src="assets/wt-trim.svg" width="80" alt="WT Trim">

# WT Trim

[![Download](https://img.shields.io/badge/Download-Windows_x64-blue?style=for-the-badge)](https://github.com/soft-go-ru/wt-trim/releases/latest/download/WTTrimSetup.exe)

A lightweight Windows utility that copies terminal contents
without trailing whitespace and empty lines.

Supports Windows Terminal and Visual Studio Code.

## Features

- Copy the entire terminal buffer with Ctrl + Shift + C.
- No manual text selection required.
- Remove trailing whitespace from each line.
- Remove trailing empty lines.
- Preserve empty lines inside the text.
- Support elevated Windows Terminal sessions.
- Automatic startup with Windows.
- Automatic VS Code extension installation in all existing profiles.
- Automatic updates and uninstallation.
- No third-party runtime dependencies.

## Installation

1. Download WTTrimSetup.exe.
2. Run the installer.
3. Confirm the Windows UAC prompt.
4. Press Ctrl + Shift + C inside your terminal.

No manual configuration is required for standard installations.

## Supported terminals

| Terminal                         | Supported |
| -------------------------------- | --------- |
| Windows Terminal                 | Yes       |
| Windows Terminal (Administrator) | Yes       |
| Visual Studio Code               | Yes       |

## System requirements

- Windows x64.
- .NET Framework 4.x.
- Administrator privileges for installation.
- Visual Studio Code 1.85 or later (optional).

## Size

| Component            | Size    |
| -------------------- | ------- |
| Application          | 7.5 KB  |
| VS Code extension    | 2 KB    |
| Standalone installer | 79.5 KB |

## Building from source

Build requirements:

- PowerShell 7.
- .NET Framework C# compiler.
- Node.js and npm.

Run:

```powershell
.\build.ps1
```

The installer is generated in the dist directory
and automatically copied to the Desktop.

## Limitations

- Custom VS Code keybindings may override the copy shortcut.
- Non-standard VS Code installations and profiles created after installation
  are not currently supported.
- The installer is not digitally signed.

## Developer

[Soft-Go](https://github.com/soft-go-ru)

## License

[MIT License](LICENSE)
