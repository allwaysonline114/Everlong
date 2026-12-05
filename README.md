<p align="center">
  <img src="assets/everlong-logo.png" alt="Everlong Logo" width="320">
</p>

<p align="center">
  <b>Everlong · 本地运行的 Ubuntu VPS 开发环境部署与安全网关工作空间</b>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Everlong-0.4.28-3D63FF?style=for-the-badge" alt="Everlong 0.4.28">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-3D63FF?style=for-the-badge" alt="Windows 10 / 11 x64">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-3D63FF?style=for-the-badge" alt="MIT License"></a>
</p>

---

## 核心功能

| 模块 | 说明 |
| :--- | :--- |
| **一键 / 分步环境部署** | 工作用户、时区与语言本土化、XFCE 远程桌面、Chrome、Fcitx5 中文输入法、Claude Code / Git / tmux、SSH 安全通道；连接已配好前两项的服务器时自动解锁第 3–7 步 |
| **断线不中断** | 部署任务在 Ubuntu VPS 后台独立执行，网络波动重连后可自动恢复进度监控 |
| **远程桌面与 SSH 终端** | 内置隔离 RDP 桌面窗口与本地 OpenSSH 终端直连，支持分辨率动态调整与托盘守护 |
| **多目录挂载与守护** | 本机多组目录实时映射至服务器，支持断线重连、大文件传输与 CloudCLI 项目自动联动 |
| **CloudCLI 网页界面** | 一键部署并通过本地加密端口转发打开 CloudCLI，直观管理服务器项目与 Claude Code 对话 |
| **本机远程控制** | 经本机权限与管理员授权后建立回环隔离通道（随包校验微软数字签名 Win32-OpenSSH），默认关闭 |
| **出入口 IP 与开发模式** | 仅从服务器实测地址中选择并校验出入口 IP，失败自动回退；支持整机 SOCKS5 开发出口开关 |
| **只读上游版本探测** | 仅对上游开源版本执行只读比对与界面提醒，不自动下载或安装任何外部程序包 |

---

## 本地隔离与隐私边界

- **独立本机数据目录**：配置、加密凭据缓存、宿主指纹信任记录与 WebView2 运行数据统一保存在 `%LOCALAPPDATA%\Everlong`，与原版配置目录完全隔离。
- **零遥测与零外发**：关闭第三方启动统计、匿名诊断上报、反馈通道与推广外链，所有操作仅在本机与你的服务器之间进行。
- **无自动后台下载**：上游探测严格只读，发现新版本后仅作界面提示，由用户自行评估是否合并更新。

---

## 本地构建与 Windows 打包

环境要求：`.NET 10 SDK`、`Node.js 20+`、`Python 3.10+`、`Inno Setup 6`（如需生成安装包）。

1. **构建前端 3D / 主题资源**（输出 `web/everlong-tech.js`）：
   ```powershell
   cd frontend
   npm install
   npm run build
   ```
2. **生成 Windows x64 便携版**（内置微软官方 `OpenSSH-Win64.zip` 以支持开箱即用的本机远程控制）：
   ```powershell
   python tools/build_portable.py --dotnet "C:\Program Files\dotnet\dotnet.exe" --openssh-payload ".local\payloads\OpenSSH-Win64.zip"
   ```
3. **编译标准 Windows 安装程序**（输出 `dist\Everlong-0.4.28-Setup-x64.exe`）：
   ```powershell
   ISCC.exe tools\windows-installer.iss
   ```

---

## 相关文档

- [Windows 使用说明](docs/EVERLONG-WINDOWS.md)
- [上游同步与二开隔离指南](docs/UPSTREAM-SYNC.md)
- [全部文档索引](docs/README.md)
- [第三方组件许可声明](third_party/THIRD_PARTY_NOTICES.md)

## 开源许可

本项目基于 [MIT License](LICENSE) 开源；所包含的第三方组件遵循各自许可协议，详见 [THIRD_PARTY_NOTICES.md](third_party/THIRD_PARTY_NOTICES.md)。
