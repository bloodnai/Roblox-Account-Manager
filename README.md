<div align="center">

[![Release](https://img.shields.io/github/v/release/bloodnai/Roblox-Account-Manager)](https://github.com/bloodnai/Roblox-Account-Manager/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/bloodnai/Roblox-Account-Manager/total)](https://github.com/bloodnai/Roblox-Account-Manager/releases)
![License](https://img.shields.io/github/license/bloodnai/Roblox-Account-Manager)

<img src="logo.png" alt="Roblox Account Manager logo" width="256">

# Roblox Account Manager

A Windows app for switching between your own Roblox accounts.

## Features
- Add accounts by logging in on the Roblox website inside the app
- Launch Roblox as any saved account
- Right-click an account to set an alias or description
- Two layouts (Simple, Tiles)
- Optional multi-Roblox (more than one window at once)
- Themes and accent colors

## Requirements
- Windows 10 or 11 (64-bit)
- .NET Framework 4.7.2 or newer
- Microsoft Edge WebView2 Runtime

## Download
Get the latest zip from **Releases**, extract it all, and run `RobloxAccountManager.exe`.

## Build it yourself
With the .NET SDK installed: `dotnet build -c Release`

## Security
- On startup the app asks GitHub for the latest release number, to tell you if yours is outdated.
- Saved accounts are encrypted with Windows DPAPI for your Windows user and stored in `%APPDATA%\AccountManagerNew`. Other programs running as you could still decrypt them.
- The app uses your Roblox login cookie to start the game. Never send that cookie or `accounts.dat` to anyone.

## Disclaimer
This was HEAVILY inspired by [@ic3w0lf22's](https://github.com/ic3w0lf22) [Roblox Account Manager.](https://github.com/ic3w0lf22/Roblox-Account-Manager) If you are anti-AI, go check theirs out.
Not affiliated with or endorsed by Roblox. Multi-Roblox and third-party tools may stop working or go against Roblox's rules. Use at your own risk.
This code was made with Claude Sonnet 5.6, sorry!

</div>
