# Nailong File Helper · 奶龙文件助手

一个 Windows 透明桌宠：把文件拖给奶龙，它会走到原图标旁边询问；你确认后，文件才会进入回收站，随后播放吞入、咀嚼、打嗝、大笑和跑走返回动作。

[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4)](https://github.com/Ylj123456-web/nailong-file-helper/releases/latest)
[![Release](https://img.shields.io/github/v/release/Ylj123456-web/nailong-file-helper)](https://github.com/Ylj123456-web/nailong-file-helper/releases/latest)
[![Code License: MIT](https://img.shields.io/badge/code-MIT-green)](LICENSE)

**[下载最新版](https://github.com/Ylj123456-web/nailong-file-helper/releases/latest)** · [使用指南](docs/USAGE.md) · [更新记录](CHANGELOG.md) · [反馈问题](https://github.com/Ylj123456-web/nailong-file-helper/issues)

<p align="center"><img src="docs/images/burp.gif" width="224" alt="奶龙张嘴打嗝的动作预览"></p>

## 下载与安装

面向 **Windows 10 / 11，64 位系统**。运行成品无需 Python、Node.js、API Key 或联网账号。

| 下载文件 | 适合谁 | 使用方法 |
| --- | --- | --- |
| `Nailong-File-Helper-1.7.0-Setup.exe` | 希望安装并创建快捷方式 | 双击安装，启动桌面上的「小龙文件助手」 |
| `Nailong-File-Helper-1.7.0-Windows.zip` | 希望解压直接用 | 解压后双击 `DragonFileHelper.exe` |
| `Nailong-File-Helper-1.7.0-Source.zip` | 希望修改或自行编译 | 源码、构建脚本和处理后的内置资源 |
| `SHA256SUMS.txt` | 核验下载文件 | 用 `Get-FileHash` 对照 SHA-256 |

到 [Releases](https://github.com/Ylj123456-web/nailong-file-helper/releases/latest) 的 **Assets** 下载上述文件。仅想使用软件，选安装版或便携版即可。

安装到当前用户的 `%LocalAppData%\Programs\DragonFileHelper`，创建桌面与开始菜单快捷方式，不申请管理员权限。升级前先从托盘退出旧版，再运行安装包。发行程序目前未做代码签名。

## 它能做什么

- **原位指认**：拖拽只告诉桌宠选中了哪个文件，原文件及图标不被移动或重排。
- **就近确认**：奶龙带着脚步声走向原位置，指向文件，旁边显示「是它吗？」小卡片，不打开大窗口。
- **确认后处理**：点击「是的就是它」才移到回收站；「不对，搞错了」保留文件。批量文件逐个确认。
- **连续动作**：吞入 → 鼓腮咀嚼 → 张嘴打嗝 → 大笑 → 滑稽跑出屏幕 → 回到原停留位置。
- **本机运行**：托盘控制、声音开关、位置保存和文件处理记录，无在线服务依赖。

![奶龙在原照片旁确认](docs/images/confirmation.png)

预览中的双色图片是测试生成的文件。完整带音效演示可在 Release 下载 `demo.mp4`；截图与演示不是帧率测量结果。

## 操作

| 操作 | 效果 |
| --- | --- |
| 将一个可见文件图标拖到奶龙上 | 记住原位置，走过去询问 |
| 点击「是的就是它」 | 复核文件，移到回收站并播放动作 |
| 点击「不对，搞错了」 | 取消当前文件 |
| 卡片右上角 × / Esc | 停止本批处理 |
| 左键拖动奶龙 | 调整桌宠停留位置 |
| 双击奶龙 | 打开可选的文件助手界面 |
| 右键奶龙或托盘 | 查看记录、停止批次、退出等 |

**直接拖给桌宠一律使用回收站。** 只有在可选主界面明确勾选永久删除，并在气泡中确认两次，才会永久删除；该操作不能从回收站恢复。关闭主界面会收起到托盘，退出程序请用右键菜单。

## 文件、隐私与边界

- 支持本机固定磁盘的普通文件；不处理文件夹、系统文件、链接及链接目录中的文件。
- 确认期间文件的长度或时间信息发生变化，会停止本次操作。
- 原位置优先通过 Windows 桌面图标接口获取，单文件拖拽也会使用本次鼠标按下位置。位置无法可靠取得时停止，不猜测位置、不生成替代图片来确认。
- 程序用本地鼠标钩子在内存中保留当前拖拽起点；不记录键盘，不保存点击历史，不录制桌面。
- 设置和处理记录在 `%LocalAppData%\DragonFileHelper`；记录含本机文件路径，仅在本机保存。记录不是文件备份，恢复请使用 Windows 回收站。

多显示器、不同 DPI、资源管理器布局和权限可能影响原位置识别。当前验证覆盖 150% 缩放、测试窗口的真实鼠标/OLE 拖拽、取消与文件变化保护；不能据此保证所有桌面布局都完全相同。

## 动画与素材

角色从参考视频抠取并处理成透明图集，声音来自参考片段及另行提供的录音，没有合成配音。走路、跑动使用过渡帧；1.7 新增独立的原片张嘴打嗝动作，212 帧覆盖完整音效，修复旧版提前定格。

这是个人非官方项目，**代码使用 MIT，角色图像、录音和视频不在 MIT 授权范围内**。素材权利归各自权利人；公开仓库不表示获得官方授权，也不授予使用角色 IP 的额外权利。具体来源、后处理和限制见 [素材说明](docs/ASSET-SOURCES.md) 与 [素材权利说明](assets/NOTICE.md)。手机拍屏素材的清晰度有限，部分鼓腮、呼吸、回弹及回程为后处理补做。

## 从源码构建

Windows 自带 .NET Framework 编译器用于编译 C# WinForms 应用；需要 Python 3.10+ 和 Pillow 生成图标。

```powershell
git clone https://github.com/Ylj123456-web/nailong-file-helper.git
cd nailong-file-helper
python -m pip install Pillow
python tools/verify_assets.py
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

产物为 `dist\DragonFileHelper.exe` 与 `dist\DragonFileHelper-Setup.exe`。所有已处理的构建资源随源码提供，普通编译无需原参考视频。

```powershell
# 安装到当前用户并创建快捷方式
powershell -ExecutionPolicy Bypass -File .\install-local.ps1
# 核验文件处理与真实拖拽（会短暂移动鼠标，只用新建 QA 文件）
powershell -ExecutionPolicy Bypass -File .\test.ps1
# 仅测量打嗝、跑动的动画提交间隔，不选择或删除文件
powershell -ExecutionPolicy Bypass -File .\test.ps1 -AnimationOnly
# 生成发行包
python tools/package_release.py
```

完整测试请在交互式桌面运行，不适合无桌面的 CI。素材提取工具另外需要 `requirements-dev.txt` 中的依赖及 FFmpeg；原始私人视频、MP3 和旧版中间资源不随仓库提供，相关工具仅记录处理过程。详见 [验证说明](docs/VALIDATION.md)。

## 开发与反馈

```text
src/                 WinForms 桌宠、透明窗口、文件处理和音频
assets/reference/    构建用透明图集、音频与来源记录
tests/               交互检查、真实拖拽和动画时序检查
tools/               资源处理、校验和发行包工具
docs/                使用、验证、素材来源及预览
.github/workflows/   Windows 构建与标签发行
```

提交问题时请说明 Windows 版本、屏幕数量/缩放、软件版本、触发步骤，以及声音还是动作出现异常；无需提供私人文件。贡献前请阅读 [CONTRIBUTING.md](CONTRIBUTING.md)。

README 的下载、操作、构建和素材说明结构参考了 [mmexile/nailong-pet](https://github.com/mmexile/nailong-pet) 与 [Diyeego/naiwa-pet](https://github.com/Diyeego/naiwa-pet) 的同类项目说明；未把这些仓库的代码或素材打包进本项目。
