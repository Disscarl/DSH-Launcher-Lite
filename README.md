# DSH Launcher Lite · DSH 桌面启动器

面向 Windows 的 DeepSeek Harness（DSH，`@deepseek-ai/dsh`）桌面启动器。通过图形界面一键启动 / 停止 DSH 的 Web 控制台，并以无边框的独立桌面窗口打开，免去手动敲命令。

## 功能特性

- **一键启动 / 停止** `dsh web` 服务，默认监听 `http://127.0.0.1:3080`
- **两种启动方式**
  - `npx` 模式 —— 免本地安装，首次运行自动下载
  - 源码模式 —— 直接使用本地 DSH 源码目录运行
- **独立桌面窗口** —— 使用 Edge / Chrome 的 `--app` 模式打开，无浏览器地址栏；未安装时回退到系统默认浏览器
- **实时日志** —— 右侧面板实时显示 `dsh web` 的命令行输出（stdout / stderr）
- **服务就绪探测** —— 启动后自动探测 HTTP 就绪，就绪后自动打开窗口；若服务已在运行则直接重开窗口
- **深色主题** —— 自绘圆角按钮、日志控制台与主题滚动条，标题栏跟随系统深 / 浅色
- **配置持久化** —— 记住启动方式与 DSH 目录，重启后自动恢复
- **日志水印** —— 日志区右下角可自定义水印（`watermark.png`）

## 环境要求

- Windows 10 / 11（需 .NET Framework 4.x 运行时，系统通常已自带）
- [Node.js](https://nodejs.org/)（含 `npx`，用于启动 `dsh web`）
- 可选：Microsoft Edge 或 Google Chrome（获得 `--app` 独立窗口体验）

## 快速开始

1. 下载或编译得到 `DSHLauncher.exe`（见「从源码编译」）
2. 双击运行 `DSHLauncher.exe`
3. 在左侧选择启动方式：
   - **npx 启动**：无需任何本地安装，首次运行会自动下载 DSH
   - **源码目录启动**：选择包含 `apps\cli\src\bin.ts` 的 DSH 源码目录
4. 点击「启动DSH / 重新打开窗口」，等待服务就绪后会自动打开独立窗口
5. 需要停止时点击「关闭DSH」

## 启动方式说明

### npx 模式（默认）

等价于在命令行执行：

```bash
npx -y @deepseek-ai/dsh web --no-open --port 3080
```

首次运行会下载 DSH 包，耗时可能较长，请耐心等待。

### 源码模式

等价于在 DSH 源码根目录执行：

```bash
node --import tsx/esm apps/cli/src/bin.ts web --no-open --port 3080
```

启动器按以下顺序解析 DSH 源码根目录（判定标准：目录下存在 `apps\cli\src\bin.ts`）：

1. 环境变量 `DSH_ROOT`
2. `DSHLauncher.ini` 中保存的路径
3. 从 `DSHLauncher.exe` 所在目录向上逐级查找（最多 6 层）

## 配置说明

配置保存在 `DSHLauncher.ini`，优先读取 exe 同目录，其次读取 `%APPDATA%\DSHLauncher\DSHLauncher.ini`。

格式（两行）——npx 模式：

```
npx
```

源码模式：

```
source
D:\path\to\deepseek-harness
```

- 第一行：`npx` 或 `source`（旧版格式中第一行直接是源码路径，同样兼容）
- 第二行（仅 source 模式）：DSH 源码根目录的绝对路径

界面上的「更改DSH目录...」会自动改写该配置。

## 从源码编译

本项目为**单文件 WinForms 程序**，无需工程文件。在「Visual Studio 开发人员命令提示符」或已安装 .NET Framework 4.x SDK 的环境中执行：

```powershell
csc /target:winexe /out:DSHLauncher.exe /win32icon:whale-gray.ico /resource:watermark.png,DSHLauncher.watermark.png DSHLauncher.cs
```

参数说明：

- `/win32icon:whale-gray.ico` —— 应用图标
- `/resource:watermark.png,DSHLauncher.watermark.png` —— 将水印图以 `DSHLauncher.watermark.png` 的资源名嵌入（源码按该名称读取）
- 如需更换水印，替换 `watermark.png` 后重新编译即可

编译完成后可用无头自检验证控件树能否正常构建：

```powershell
DSHLauncher.exe --smoke
```

成功后会在 `%TEMP%\dshlauncher-smoke.txt` 写入 `OK <时间>`。

## 项目结构

```
dsh-launcher/
├── DSHLauncher.cs     # 全部源码（单文件）
├── DSHLauncher.ini    # 运行配置（含本机路径，已加入 .gitignore）
├── watermark.png      # 日志区水印（编译时嵌入）
├── whale-gray.ico     # 应用图标
└── .gitignore
```

## 常见问题

**Q：点击启动提示「未找到 Node.js」？**

请先安装 [Node.js](https://nodejs.org/) 并确保 `node` / `npx` 已加入 PATH。

**Q：npx 模式启动很慢，或未在 30 秒内就绪？**

首次运行需下载 DSH 包。若长时间未就绪，可在终端手动运行 `npx -y @deepseek-ai/dsh web` 排查网络或下载问题。

**Q：源码模式提示「未配置有效的 DSH 目录」？**

点击左下角「更改DSH目录...」，选择包含 `apps\cli\src\bin.ts` 的 DSH 源码目录。

**Q：直接关闭启动器窗口，`dsh web` 还在运行？**

是的，直接关闭窗口不会停止服务。请先点击「关闭DSH」按钮再退出。

**Q：如何查看崩溃信息？**

未捕获的异常会写入 `%TEMP%\dshlauncher-crash.log`。
