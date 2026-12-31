![Spire Atlas · Mod manager for Windows](docs/atlas.svg)

# Spire Atlas · Slay the Spire 2 mod manager

[简体中文](README.md)　·　English　·　[Report a problem](https://github.com/lcl-agent/SpireAtlas/issues/new/choose)

[![Release](https://img.shields.io/github/v/release/lcl-agent/SpireAtlas?label=release&color=e6b76e)](https://github.com/lcl-agent/SpireAtlas/releases/latest) [![Windows build](https://img.shields.io/github/actions/workflow/status/lcl-agent/SpireAtlas/windows.yml?branch=main&label=Windows%20build)](https://github.com/lcl-agent/SpireAtlas/actions/workflows/windows.yml) [![Downloads](https://img.shields.io/github/downloads/lcl-agent/SpireAtlas/total?color=54ae98)](https://github.com/lcl-agent/SpireAtlas/releases)

Manage Steam Workshop components and local mods in one library. Preview switch changes, check dependencies and compare a planned co-op setup with a friend.

**[Windows installer 7.2.0](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SpireAtlas-7.2.0-Setup.exe)**　 ·　[Portable ZIP](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SpireAtlas-7.2.0-Portable.zip)　 ·　[Release notes](https://github.com/lcl-agent/SpireAtlas/releases/latest)　 ·　[SHA-256](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SHA256SUMS.txt)

**The app and installer are in Simplified Chinese.** Requires 64-bit Windows 10 or 11 and .NET Framework 4.8. Releases are unsigned. Download from this repository and close the previous version before updating.

**The downloads above are for 7.2.0.** Instructions below cover source version 7.7.3. Some screenshots show earlier versions. [7.2.0 quick start](https://github.com/lcl-agent/SpireAtlas/blob/v7.2.0/README.en.md) · [Changelog](CHANGELOG.md)

![Mod library with filters, versions and dependency details](docs/images/library.png)

## First run

1. Run the installer or extract the portable ZIP and open `SpireManager.exe`.
2. If discovery fails, use **选择游戏目录** and select the folder containing `SlayTheSpire2.exe`. You can change it in **设置 → 游戏与工坊** (**设置与工具** in 7.2.0).
3. Toggle mods in **模组库**. Review **待应用**, then choose **应用并启动** to apply and play or **应用更改** to save without launching. In 7.2.0, apply changes first, then click **启动游戏**.

## Features in source version 7.7.3

- **Browse mods** from any page. Switch between **按用途** (purpose) and **我的分组** (custom groups) without leaving the page. Open a parent group and click a section heading to collapse or expand its mods. Press Alt+Left to return.
- **Review changes** in **待应用**. Expand each section to see which mods will be enabled, disabled or left unchanged while their old manifests are archived. The confirmation dialog flags items hidden by filters or collapsed sections.
- **Check for overlapping resources** with **检查资源**. Select a flagged mod in the library to see related mods, affected resources and file paths.
- **Customize outfits** in **角色搭配**. Expand **配件** to toggle matching Workshop components without creating a set. Existing custom sets remain under **我的分组 → 手动套装**.
- **Edit load order** in **加载顺序**. Drag a row and choose **保存顺序** to save. If you navigate away with unsaved changes, cancel the prompt to keep editing.
- **Check local versions** under **设置 → 更新与保护 → 管理发布来源**. Save the GitHub repositories you trust, then run a manual check. Local mods are no longer checked at startup. Other sites are bookmarks only. SpireAdvisor and Spire Review support confirmed updates with rollback when the package and local requirements pass validation.

## Compare a co-op setup

Open **分享与快照**. Send a code with **复制当前分享码** or paste one with **粘贴分享码并对比**. Codes carry the game version and planned active mod IDs, sources and versions. Missing Workshop items link to their subscription pages. Check order, files and mod settings separately. Import previews a replacement plan and never downloads mods.

![Sharing, snapshot history and mod list export](docs/images/share.png)

## Optional Skin Changer integration

Subscribe to [Skin Changer](https://steamcommunity.com/sharedfiles/filedetails/?id=3787302680) separately, wait for Steam and press F5. With the selector enabled, **角色搭配 → 管理候选** toggles one body at a time without disabling other candidates or changing their components. Choose the actual look in-game. **加载顺序** can propose moving the selector ahead of recognized skins. Review and save the draft explicitly. This integration does not read or write the selector’s private settings.

## Diagnose and recover

- **运行日志** compares the previous launch with your plan and separates explicit initialization errors from disabled mods.
- **原版启动** beside Play asks Steam to skip mods for one launch. Saved switches and pending edits stay intact.
- **分类与搭配 → 包内资源** shows evidence from the local pack index. Manual classification takes precedence.
- Click a cover in **角色搭配** to compare outfits. Arrow keys change the right image while the left stays fixed. Browsing leaves your plan untouched. A Workshop preview can represent several components.
- Opening the outfit page or selecting a mod can fetch a missing preview from Steam by Workshop item ID. Local and custom images take priority. Choose **设置 → 游戏与工坊 → 搭配封面 → 仅用本地与缓存** to use local and cached files only. Shared codes and releases exclude these images.
- Choose **检查资源** in the library. Review differing files first. Path matches alone may be inconclusive. Select a mod to inspect it, **查看路径** to browse every path, or **检查详情** for skipped packs and engine metadata. The scan cannot determine final rendering or code compatibility.
- **加载顺序** lets you reorder saved entries and check dependencies. **角色搭配** previews character-specific changes before applying them.
- Keep up to 20 automatic switch snapshots plus manual ones. Back up dedicated local mod folders with **版本备份与恢复** before replacing their files. Steam manages Workshop downloads. Back up important saves separately.
- **设置 → 更新与保护 → 管理器更新** checks for stable releases. Startup checks are opt-in. Downloaded packages are checked against the release checksum and installed manually.

| Load order | Character sets |
| --- | --- |
| ![Load order](docs/images/order.png) | ![Character sets](docs/images/editor.png) |

Screenshots use sample data. Run `.\build.ps1` in Windows PowerShell to build, or `.\build.ps1 -Test` for fixture tests. [Detailed guide in Chinese](docs/guide.zh-CN.md). Unofficial project, unaffiliated with Mega Crit.
