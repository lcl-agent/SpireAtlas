# 尖塔万象更新记录

这里按代码版本记录改动。可下载的正式版见 [GitHub Releases](https://github.com/lcl-agent/SpireAtlas/releases)。

## 7.5.0 · 侧栏导航与加载顺序 / Navigation and load order

- 有模组时，所有页面都保留收藏、分类和套装入口。切换「按用途 / 我的分组」只换左侧列表。点具体分类进入模组库，返回可恢复之前的页面和滚动位置。
- 角色统一从「角色搭配」进入。点「相关模组」查看该角色的组件，未归入角色的项目在「通用与未指定」。
- 「加载顺序」在主窗口内打开。当前页面单独高亮，底部显示「保存顺序」。离开前会询问是否放弃未保存的排序。
- 「原版启动」移到正常启动旁边。修改开关后，主按钮显示「应用并启动」。首次使用可直接浏览并选择游戏目录。
- 设置分为「游戏与工坊」和「更新与保护」。本地模组取消启动检查。旧版手动保存的来源继续可用，仓库建议需确认后保存，其他网站只保存链接。

### English

- Favorites, categories and sets stay in the sidebar across pages when available. Switching sidebar tabs keeps the current page open. Select a category to browse its mods, then go back to return to your previous view.
- Open **角色搭配** for character-specific mods. Choose **相关模组** on a character card or **通用与未指定** for shared and unassigned mods.
- Load order now has its own page, navigation highlight and Save button. Leaving with unsaved edits prompts for confirmation.
- The vanilla launch button sits beside Play. Pending switches change the main action to Apply and Play. First-time setup includes a game folder picker.
- Settings separate folders from updates and Workshop protection. Local mod checks are manual and limited to GitHub repositories you save. Previous manual links are preserved. Other sites are bookmarks only.

## 7.4.2

- 修复尖塔复盘更新后找不到 sts2.dll 的问题。更新前核对本机游戏和重放依赖，无法安全准备时保留原安装。
- 本地构建保留一个固定的上一版备份。测试程序及截图统一输出到 `out/tests`，不再混入源码目录。

## 7.4.1

- 本地模组检查复用近期结果，避免反复启动或点击造成重复请求。
- GitHub 限流时显示恢复时间，跨重启保留等待期限。检查失败保留上次成功结果，未查到版本时不再显示零更新。

## 7.4.0

- 本地模组更新窗口支持直接更新 SpireAdvisor 与尖塔复盘。点击「更新」确认后才下载。
- 匹配正式发布包，校验 SHA-256 和模组清单，仅提取对应模组目录，不执行安装脚本。
- 保留原启停状态和同名配置，旧版完整目录可从详情的「版本备份与恢复」找回。
- 其他来源继续提供版本检查或发布页入口。兼容性与前置版本仍需玩家核对。

## 7.3.1

- 修复旧版 .NET 默认协议导致 GitHub 连接失败的问题。本地模组与管理器更新共用 TLS 1.2。
- 区分连接超时、域名解析、证书及访问限制等问题。

## 7.3.0

- 增加本地模组更新窗口，支持手动批量查询、可选启动检查和自定义来源。
- 内置 SpireAdvisor 与尖塔复盘的正式发布仓库。版本无法比较时提示核对。

## 7.2.1

- 模组库按需创建可见行的控件，保留长列表多选与像素滚动位置。
- 运行日志单独展示 Skin Changer 候选。无法确认完整初始化顺序时，不开放整套还原。

## 7.2.0

- [Skin Changer 适配、排序草稿与日志恢复](packaging/releases/v7.2.0.md)
