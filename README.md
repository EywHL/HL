[![直接下载 HL Windows x64](https://img.shields.io/badge/Download-HL%20Windows%20x64-2ea44f?style=for-the-badge)](https://github.com/EywHL/HL/releases/latest/download/HL-Windows-x64.zip)

# HL

HL 是一款面向 Windows 的便携工具箱。通过首页卡片查看电脑状态，用快捷键搜索文件、截图取字，也可以在本机处理图片和文档。

## 快速开始

1. 下载 [HL 便携版（Windows x64）](https://github.com/EywHL/HL/releases/latest/download/HL-Windows-x64.zip)。
2. 将整个压缩包解压到可写目录，保留程序旁的 DLL 和 Licenses 文件夹。
3. 打开 **HL.exe**。在「设置 → 外观」中选择配色、背景和卡片间距。

支持 Windows 10 和 Windows 11 的 64 位系统，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 运行时。图片取字使用 Windows OCR，需要相应的识别语言包。

## 功能

| 模块 | 常用操作 |
| --- | --- |
| 硬件与性能 | 查看硬件概览和传感器曲线、运行性能测试、配置监控小窗 |
| 文件搜索 | 双击 Ctrl 或按 Ctrl + Alt + 空格搜索应用和文件，右键定位文件 |
| 截图 | 选取窗口或区域、滚动长截图、标注、提取文字 |
| 图片处理 | 拖动裁剪、调整尺寸、转换格式、拼接与分割 |
| 文档互转 | 在 19 种格式间转换，支持多文件合并或分别导出 |
| 桌面工具 | 管理窗口、查看网卡、测试网络和检查键鼠输入 |

传感器读数和应用帧率取决于设备、驱动和系统权限。转换复杂文档时请保留原稿，并核对排版、表格及识别结果。

## 功能详解

**硬件与性能：** 首页及 CPU、GPU、内存、硬盘和外设页面集中展示电脑状态，可查看传感器曲线、运行性能测试，并配置监控小窗的内容与布局。<br><br>**文件搜索：** 双击 Ctrl 或按 Ctrl + Alt + 空格唤起搜索，查找应用和文件；结果可右键定位文件。<br><br>**截图与取字：** 选取窗口或区域截图，也可滚动截长图；截图后可标注或提取文字。文字识别使用 Windows OCR，需要相应的语言包。<br><br>**图片处理：** 裁剪、调整尺寸、旋转或翻转图片，调整透明度、添加文字水印、转换格式；另有拼接、分割和颜色工具。<br><br>**文档互转：** 在 19 种格式间转换，可将多个文件合并或分别导出。<br><br>**桌面工具：** 管理窗口、查看网卡、测试网络和检查键鼠输入；还可使用电池与调校、磁盘管理及 Windows 隐藏功能等工具。

## 软件界面

**图片编辑**<br>![图片编辑界面](HL-image-edit.png)<br><br>**文档互转**<br>![文档互转界面](HL-document-conversion.png)

## 从源码构建

在 Windows x64 上克隆仓库或解压源码，用 PowerShell 进入项目根目录后运行以下命令。

```powershell
Set-Location .\work\HL
.\restore.ps1
.\compile.ps1
```

首次构建需要从 NuGet 获取依赖。生成的程序位于项目根目录下的 `outputs\HL`。构建细节见源码中的 `构建说明.txt`，第三方依赖的许可文件位于源码的 `ThirdParty` 和便携版的 `Licenses` 目录。

