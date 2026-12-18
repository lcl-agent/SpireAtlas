![尖塔万象 · Spire Atlas](docs/atlas.svg)

# 尖塔万象 · 杀戮尖塔 2 模组管理器

简体中文　·　[English](README.en.md)　·　[完整使用指南](docs/guide.zh-CN.md)　·　[反馈问题](https://github.com/lcl-agent/SpireAtlas/issues/new/choose)

[![Release](https://img.shields.io/github/v/release/lcl-agent/SpireAtlas?label=release&color=e6b76e)](https://github.com/lcl-agent/SpireAtlas/releases/latest) [![Windows build](https://img.shields.io/github/actions/workflow/status/lcl-agent/SpireAtlas/windows.yml?branch=main&label=Windows%20build)](https://github.com/lcl-agent/SpireAtlas/actions/workflows/windows.yml) [![Downloads](https://img.shields.io/github/downloads/lcl-agent/SpireAtlas/total?color=54ae98)](https://github.com/lcl-agent/SpireAtlas/releases)

把 Steam 创意工坊和本地模组放在一个库里。开局前核对依赖，联机前发一条分享码，更新后用快照找回原来的开关。

**[下载 Windows 安装版 7.2.0](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SpireAtlas-7.2.0-Setup.exe)**　 ·　[免安装 ZIP](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SpireAtlas-7.2.0-Portable.zip)　 ·　[更新记录](https://github.com/lcl-agent/SpireAtlas/releases/latest)　 ·　[SHA-256](https://github.com/lcl-agent/SpireAtlas/releases/download/v7.2.0/SHA256SUMS.txt)

适用于 64 位 Windows 10 / 11 和 .NET Framework 4.8。中文界面，非官方工具。安装包未签名，请从本仓库下载。升级前先退出旧版。

**下载版为 7.2.0。** 下方截图和操作说明对应主分支 7.5.0。[查看 7.2.0 使用指南](https://github.com/lcl-agent/SpireAtlas/blob/v7.2.0/docs/guide.zh-CN.md) · [查看更新记录](CHANGELOG.md)

![模组库，左侧按用途筛选，右侧查看版本、作者与依赖](docs/images/library.png)

## 第一次使用

1. 双击安装包，或解压便携版并运行 `SpireManager.exe`。GitHub 的 Source code 是开发用源码。
2. 如果没有找到游戏，点「选择游戏目录」，选择包含 `SlayTheSpire2.exe` 的文件夹。以后可到「设置 → 游戏与工坊」更改目录。7.2.0 版的入口叫「设置与工具」。
3. 在模组库点击右侧开关，到「待应用」核对增减，点「应用并启动」。只想保存开关时点「应用更改」。7.2.0 版可先应用更改，再点「启动游戏」。

## 主分支 7.5.0

- **找模组**　打开角色搭配、加载顺序或设置时，左侧分类仍在原处。切换「按用途 / 我的分组」不会离开当前页。点具体分类进入列表，按 Alt+← 返回。
- **找角色**　在「角色搭配」点角色卡片的「相关模组」。通用模组和还没指定角色的项目在右侧「通用与未指定」。
- **调顺序**　打开「加载顺序」，拖动模组后点「保存顺序」。切页前可取消离开，继续编辑草稿。
- **查版本**　在「设置 → 更新与保护 → 管理发布来源」手动绑定 GitHub 仓库并检查。启动时不再查询本地模组版本。其他网站只保存链接。SpireAdvisor 和尖塔复盘在满足校验条件后可确认更新并保留旧版。[了解更新和恢复条件](docs/guide.zh-CN.md#本地模组更新)

## 玩家的三种常见问题

### 朋友装的模组和我一样吗？

复制分享码，让朋友粘贴对比。能看到缺项、来源、版本和将要切换的开关。缺工坊项目时可打开订阅页，双方无需交换整个模组文件夹。分享码不包含本机路径、备注或存档，也不核对文件内容或加载顺序。

![分享与快照，右侧可对比分享码和导出模组清单](docs/images/share.png)

### 为什么更新后外观叠在一起？

先在「运行日志」看上次实际加载了哪些模组，再检查工坊项目里的组件开关。在「角色搭配」中打开角色，点「检查资源覆盖」，可以按模组组合查看重合路径，直接跳转到相关模组。若启用了游戏内换肤工具，还要核对游戏内的选择。独立叠加的模型未必能通过排序解决。

**7.2 新增 · [Skin Changer](https://steamcommunity.com/sharedfiles/filedetails/?id=3787302680) 适配**　启用切换器后，「角色搭配」会显示「管理候选」。点击某套外观只切换该主体，其他主体与组件保持原样。实际穿哪套、是否使用原版，在游戏里决定。切换器需自行订阅，未安装时可继续使用原有搭配功能。

点模组详情里的「分类与搭配 → 包内资源」查看角色骨骼、卡图、图标等索引线索。角色搭配会优先显示手动选择的图片，其次显示模组自带的本地封面。分享码只包含组合信息。

| 调整加载顺序 | 按角色搭配组件 |
| --- | --- |
| [![加载顺序](docs/images/order.png)](docs/images/order.png) | [![角色搭配](docs/images/editor.png)](docs/images/editor.png) |
| 拖动排序、修正前置，和上次初始化顺序对照 | 单独切换外观、卡面和动画，先预览再应用 |

### 更新后进不去游戏，怎么退回去？

- **先定位**　从「运行日志」核对加载失败和主动跳过的项目。也可点「启动游戏」旁的「原版启动」，请 Steam 本次跳过模组，保留开关和未应用的改动。
- **恢复开关**　普通应用前自动保留最近 20 份开关快照。恢复前能看见具体差异。
- **恢复文件**　更新独立本地模组前，在详情里备份版本。恢复时会保留现有版本。工坊文件由 Steam 管理。

截图均使用演示数据。请只安装可信模组，单独备份重要存档。更多细节见[使用指南](docs/guide.zh-CN.md)。

## 工程

在 Windows PowerShell 中运行 `.\build.ps1` 构建，运行 `.\build.ps1 -Test` 执行隔离测试。参见[打包与源码索引](docs/guide.zh-CN.md#工程)、[设计取舍](REVIEW.md)和 [Windows 构建记录](https://github.com/lcl-agent/SpireAtlas/actions/workflows/windows.yml)。

本项目与 Mega Crit 无隶属关系。
