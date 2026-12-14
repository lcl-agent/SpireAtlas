![Spire Atlas · Mod manager for Windows](docs/atlas.svg)

# Spire Atlas · Slay the Spire 2 mod manager

[简体中文](README.md)　·　English　·　[Report a problem](https://github.com/lcl-agent/SpireAtlas/issues/new/choose)

[![Release](https://img.shields.io/github/v/release/lcl-agent/SpireAtlas?label=release&color=e6b76e)](https://github.com/lcl-agent/SpireAtlas/releases/latest) [![Windows build](https://img.shields.io/github/actions/workflow/status/lcl-agent/SpireAtlas/windows.yml?branch=main&label=Windows%20build)](https://github.com/lcl-agent/SpireAtlas/actions/workflows/windows.yml) [![Downloads](https://img.shields.io/github/downloads/lcl-agent/SpireAtlas/total?color=54ae98)](https://github.com/lcl-agent/SpireAtlas/releases)

Manage Steam Workshop components and local mods in one library. Preview switch changes, check dependencies and compare a planned co-op setup with a friend.

**[Windows installer 7.2.0](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SpireAtlas-7.2.0-Setup.exe)**　 ·　[Portable ZIP](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SpireAtlas-7.2.0-Portable.zip)　 ·　[Release notes](https://github.com/lcl-agent/SpireAtlas/releases/latest)　 ·　[SHA-256](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SHA256SUMS.txt)

**The app and installer are in Simplified Chinese.** Requires 64-bit Windows 10 or 11 and .NET Framework 4.8. Releases are unsigned. Download from this repository and close the previous version before updating.

![Mod library with filters, versions and dependency details](docs/images/library.png)

## First run

1. Run the installer or extract the portable ZIP and open `SpireManager.exe`.
2. If discovery fails, use **设置与工具 → 选择游戏目录** and select the folder containing `SlayTheSpire2.exe`.
3. Toggle mods in **模组库**. Review **待应用** and confirm **应用更改** before launching with **启动游戏**.

## Compare a co-op setup

Open **分享与快照**. Send a code with **复制当前分享码** or paste one with **粘贴分享码并对比**. Codes carry the game version and planned active mod IDs, sources and versions. Missing Workshop items link to their subscription pages. Check order, files and mod settings separately. Import previews a replacement plan and never downloads mods.

![Sharing, snapshots and launch checks](docs/images/share.png)

## Optional Skin Changer integration

Subscribe to [Skin Changer](https://steamcommunity.com/sharedfiles/filedetails/?id=3787302680) separately, wait for Steam and press F5. With the selector enabled, **角色搭配 → 管理候选** toggles one body at a time without disabling other candidates or changing their components. Choose the actual look in-game. **加载顺序** can propose moving the selector ahead of recognized skins. Review and save the draft explicitly. This integration does not read or write the selector’s private settings.

## Diagnose and recover

- **运行日志** compares the previous launch with your plan and separates explicit initialization errors from disabled mods.
- **包内资源** shows evidence from the local pack index. Manual classification takes precedence. The outfit editor can display a local cover shipped alongside a mod. Covers are never included in shared codes or releases.
- **检查资源覆盖** groups overlapping paths by the mods involved. Imported paths are flagged for review. An enabled skin can be a candidate for an in-game selector. Check the actual selection in-game. The scan cannot determine final rendering or code compatibility.
- **加载顺序** lets you reorder saved entries and check dependencies. **角色搭配** previews character-specific changes before applying them.
- Keep up to 20 automatic switch snapshots plus manual ones. Back up dedicated local mod folders with **版本备份与恢复** before replacing their files. Steam manages Workshop downloads. Back up important saves separately.
- **设置与工具 → 管理器更新** checks for stable releases. Startup checks are opt-in. Downloaded packages are checked against the release checksum and installed manually.

| Load order | Character sets |
| --- | --- |
| ![Load order](docs/images/order.png) | ![Character sets](docs/images/editor.png) |

Screenshots use sample data. Run `.\build.ps1` in Windows PowerShell to build, or `.\build.ps1 -Test` for fixture tests. [Detailed guide in Chinese](docs/guide.zh-CN.md). Unofficial project, unaffiliated with Mega Crit.
