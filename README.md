# C盘清理 (DiskCacheCheck)

<p align="center">
  <img src="icon/preview_original.png" alt="C盘清理图标" width="96" />
</p>

一个**极轻、免安装、零配置、开源透明**的 Windows C 盘缓存清理小工具。  
基于 Windows 系统自带的 .NET Framework 4.x WinForms 编写，单文件体积仅 **~76 KB**，无需安装任何运行库，双击即可运行。

---

## ✨ 核心特点

- **安全透明**：仅扫描内置白名单中的可再生缓存与临时目录，**先扫描预览、再手动勾选、二次弹窗确认**后才执行清理。
- **零配置、大众友好**：自动隐藏电脑中未安装软件的空项（也可勾选「显示未安装软件的空项」查看全部）。
- **多重防误删保护**：
  - 提供「直接删除」与「移入回收站」双模式；移入回收站模式下自动禁用「回收站」项，防止刚移入的可还原文件被紧接着清空。
  - 遍历和删除时自动跳过符号链接 / 目录联接点（`ReparsePoint`），防止误伤目标目录。
  - 正在被其他程序占用的文件会自动跳过，不强制结束任何进程；若勾选了运行中的浏览器缓存，清理前会主动提示。
  - 支持随时点击「取消操作」安全中断扫描或清理。
- **细节完善**：支持高分屏 DPI（PerMonitorV2）清晰显示、右键打开/复制目标目录、普通权限启动并支持一键「以管理员身份重启」。

---

## 🛡️ 清理范围与安全边界

### 支持清理的项目（第三方软件未安装时自动隐藏）

| 分类 | 项目 | 说明 | 权限 |
| --- | --- | --- | --- |
| 系统基础 | 用户临时文件 (`%TEMP%`) | 软件安装、解压等产生的临时文件 | 普通 |
| 系统基础 | 系统临时文件 (`Windows\Temp`) | 系统级临时文件 | 需管理员 |
| 系统基础 | Windows 更新缓存 | 已下载的更新安装包 (`SoftwareDistribution\Download`) | 需管理员 |
| 系统基础 | Windows 传递优化缓存 | 系统更新 P2P 分发残留缓存 | 需管理员 |
| 系统基础 | 缩略图缓存 | 资源管理器 `thumbcache_*` | 普通 |
| 显卡着色器 | DirectX / NVIDIA / AMD / Intel | 游戏与图形程序编译的着色器缓存（自动重建） | 普通 |
| 常见浏览器 | Chrome / Edge / Brave / Firefox | 仅清缓存目录（`Cache`/`Code Cache`/`GPUCache`/`cache2`） | 普通 |
| 常用软件 | Adobe 媒体缓存 | Pr / Ae 等生成的 `Media Cache Files` | 普通 |
| 常用软件 | 剪映缓存与日志 | 素材缓存与运行日志 | 普通 |
| 常用软件 | 豆包缓存 | 内嵌浏览器内核缓存（不含聊天记录） | 普通 |
| 常用软件 | 网易云音乐缓存 | 试听与界面图片缓存（不动歌单和本地音乐） | 普通 |
| 常用软件 | Steam / Epic Games 网页缓存 | 客户端内嵌商店网页缓存（不动游戏与存档） | 普通 |
| 常用软件 | Discord / VS Code 缓存 | 仅清 Electron 缓存目录（不动账号、插件与配置） | 普通 |
| 系统排障 | 系统日志 / 错误报告 (WER) / 蓝屏转储 | 系统日志、崩溃上报与 `Minidump`/`MEMORY.DMP` | 需管理员 |
| 回收站 | 系统盘回收站 | **红字警示、默认不勾选**，需手动确认 | 普通 |

### 绝对不会触碰的内容

- 桌面、文档、下载、图片、视频等所有个人文件
- 微信、QQ 等聊天软件的聊天记录与附件
- 浏览器书签、密码、历史记录与登录状态
- 已安装软件本体、系统核心文件（如 `WinSxS`）、工程文件与游戏存档

---

## 📥 下载与使用

1. 前往本仓库右侧的 **[Releases](../../releases)** 页面下载最新版本的 `DiskCacheCheck.exe`。
2. 双击运行，等待几秒自动扫描完成。
3. 勾选想要清理的项目（或点击「全选安全项」），点击「开始清理选中项」并核对弹窗清单即可。
4. 如需清理标「需管理员」的系统项，点击右上角「以管理员身份重启」。

> **关于 Windows SmartScreen 提示**  
> 本工具为个人开源免费项目，未购买昂贵的商业代码签名证书。首次运行时 Windows 可能会弹出「Windows 已保护你的电脑 / 未知发布者」，点击「更多信息」→「仍要运行」即可。  
> 如果你不放心直接运行预编译程序，可以直接审阅单文件源码 [src/DiskCacheCheck.cs](src/DiskCacheCheck.cs)，并用下方命令自己编译。

---

## 🛠️ 一行命令自行编译

无需安装 Visual Studio 或 .NET SDK，使用 Windows 10 / 11 自带的 `csc.exe` 即可直接编译：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe `
  /nologo /target:winexe /optimize+ /codepage:65001 `
  /win32icon:icon\app.ico `
  /win32manifest:src\app.manifest `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /out:C盘清理.exe src\DiskCacheCheck.cs
```

如需重新生成原创图标 `icon\app.ico`：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File icon\generate_icon.ps1
```

---

## 📄 开源协议

本项目基于 [MIT License](LICENSE) 开源，源码与图标均 100% 原创。
