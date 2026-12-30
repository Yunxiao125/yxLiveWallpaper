# yxLiveWallpaper

轻量级原生 C# WPF（.NET Framework 4.8）+ 进程内直连 `libmpv` 的 Windows 动态桌面壁纸、动态锁屏与循环背景音乐应用。

## 直接下载安装使用（普通用户推荐）

前往 [Releases 页面](https://github.com/Yunxiao125/yxLiveWallpaper/releases/latest) 下载最新版本：

- `yxLiveWallpaper Setup 3.5.0.exe`：Windows 安装包（自动创建桌面与开始菜单快捷方式，带卸载程序）
- `yxLiveWallpaper 3.5.0.exe`：单文件便携版（无需安装，双击即用；启动新版本会自动创建/更新桌面快捷方式）

> 运行环境：Windows 10 / 11（64 位），系统自带 `.NET Framework 4.8`。首次运行会自动解压内置 `libmpv-2.dll` 至 `%LocalAppData%\yxLiveWallpaper\bin`。

## 主要功能

- **桌面动态 / 静态壁纸**：支持本地 `MP4 / WEBM / MKV / MOV / AVI / WMV / GIF / PNG / JPG / BMP / WEBP`，嵌入桌面图标下层，多显示器适配，D3D11 Flip 流畅渲染且切换无黑帧闪烁。
- **独立全屏动态锁屏**：支持为壁纸和锁屏分别设置不同媒体，居中显示时间、日期、农历与城市天气，支持可选 PIN 解锁、空闲自动跳转时间预设（永久不跳 / 1~60 分钟 / 自定义）以及全局快捷键（默认 `Ctrl+Alt+L` / 底层热键接管）。
- **单进程低内存设计**：采用 `libmpv-2.dll` 进程内集成，任务管理器中只显示单个 `yxLiveWallpaper` 进程，典型 4K 60fps 壁纸占用约 220~300 MB 内存。
- **系统静态锁屏设置**：支持截取当前视频/图片帧设为 Windows 系统锁屏图（需管理员授权）。
- **背景音乐播放**：支持上传单首音频或整个文件夹（`mp3 / wav / m4a / wma / aac / flac / ogg`），支持上一曲/下一曲、列表循环 / 单曲循环 / 随机播放。
- **设置历史记录**：带系统原生缩略图、重名自动去重（保留最新一条），支持一键恢复为桌面壁纸或动态锁屏。
- **模块化界面与外观定制**：左侧导航双分页（模块 / 外观），提供 3 套主题配色、4 套内置字体、独立字体晕光颜色及自定义左上角 Logo 图标。

- **视频转码保存（与程序同级 `wallpapers` 目录）**：桌面壁纸与动态锁屏均支持选择本地视频后直接转码为原画 WebM / 高清 GIF / 超清 WebP，自动保存至程序同级 `wallpapers` 目录并立即设为壁纸或锁屏（自动识别 `yunxiao` conda 环境、`PATH`、`DownKyi` 等路径的 `ffmpeg`）。
- **壁纸放映 / 锁屏放映（多图轮播 + 切入特效）**：桌面壁纸与动态锁屏均支持一次性多选上传多张图片（如 10 张左右），独立开启「🎞️ 壁纸放映」与「🎞️ 锁屏放映」，自由设定切换间隔（`5秒 / 10秒 / 15秒 / 30秒 / 1分钟 / 5分钟` 或自定义秒数）与 7 种切入特效（`淡入淡出 / 缩放融入 / 左滑切入 / 上滑切入 / 柔光擦除 / 中心扩散 / 随机特效`）。

## 从源码编译打包

在仓库根目录打开 PowerShell 运行（依赖 `.NET Framework 4.8` 自带 `csc.exe`，可选 NSIS 打包安装程序）：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

- **产物 (`dist/`)**:
  - `yxLiveWallpaper Setup 3.5.0.exe`: Windows 安装包（支持桌面与开始菜单快捷方式、卸载程序）
  - `yxLiveWallpaper 3.5.0.exe`: 单文件便携版（无需安装，双击即用；每次构建或新版本启动都会自动创建/更新桌面快捷方式；内置单进程 `libmpv-2.dll`，任务管理器合并为单一进程显示）
