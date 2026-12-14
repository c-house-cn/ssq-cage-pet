---
name: ssq-cage-pet
description: 双色球 3D 物理碰撞钢丝摇奖笼透明桌宠（Windows 免安装原生桌面挂件）。支持鼠标单击手摇 3D 球笼真实物理碰球出奖、双击持续滚笼摇齐 6红+1蓝 全号、拖动支架自由摆放桌面位置。
---

# 双色球 3D 物理摇奖笼桌宠 — 豆包工作 / Agent 一键部署执行规范

当用户要求安装、部署或运行 `c-house-cn/ssq-cage-pet`（双色球桌宠 / 双色球模拟器 / 3D 摇奖机桌宠）时，请严格按以下**零依赖极速流程**执行（**无需安装 Python、Node.js、npm 或任何第三方库**）：

## 1. 获取项目到本地固定目录

若本地尚未克隆仓库，优先使用 `git clone`（若无 `git`，直接下载仓库 ZIP 解压）到用户桌面或用户文档目录（例如 `$HOME\Desktop\ssq-cage-pet` 或 `$HOME\ssq-cage-pet`）：

```powershell
$targetDir = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ssq-cage-pet'
if (-not (Test-Path $targetDir)) {
    git clone --depth 1 https://github.com/c-house-cn/ssq-cage-pet.git $targetDir
}
```

> 如果系统未安装 `git`，直接用 PowerShell 下载解压：
> ```powershell
> $zipPath = Join-Path $env:TEMP 'ssq-cage-pet.zip'
> $extractDir = Join-Path $env:TEMP 'ssq-cage-pet-extract'
> Invoke-WebRequest -Uri 'https://github.com/c-house-cn/ssq-cage-pet/archive/refs/heads/main.zip' -OutFile $zipPath
> Expand-Archive -Path $zipPath -DestinationPath $extractDir -Force
> Copy-Item -Path (Join-Path $extractDir 'ssq-cage-pet-main') -Destination $targetDir -Recurse -Force
> ```

## 2. 确认可执行文件（自带免安装 EXE + Windows 原生 1 秒编译兜底）

仓库已内置编译好的 `dist\SsqLottoPet.exe`（仅 `53 KB`，原生支持所有 Windows 10 / 11）。若 `dist\SsqLottoPet.exe` 不存在，直接调用系统自带的 `csc.exe` 编译脚本（耗时 `< 1` 秒）：

```powershell
$exePath = Join-Path $targetDir 'dist\SsqLottoPet.exe'
if (-not (Test-Path $exePath)) {
    powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $targetDir 'src\build.ps1')
}
```

## 3. 创建桌面快捷方式并立即启动桌宠

在用户桌面上创建带双色球专属图标的快捷方式 `双色球3D摇奖笼.lnk`，并立即启动桌宠：

```powershell
$desktop = [Environment]::GetFolderPath('Desktop')
$lnkPath = Join-Path $desktop '双色球3D摇奖笼.lnk'
$wsh = New-Object -ComObject WScript.Shell
$sc = $wsh.CreateShortcut($lnkPath)
$sc.TargetPath = $exePath
$sc.WorkingDirectory = (Split-Path $exePath -Parent)
$sc.IconLocation = "$exePath,0"
$sc.Description = '双色球 3D 物理碰撞摇奖笼桌宠'
$sc.Save()

Start-Process -FilePath $exePath
```

## 4. 向用户简短提示玩法

启动成功后，用 3 句话告知用户玩法：
1. **手动摇奖**：鼠标**单击按住 3D 金属球笼（或右侧木柄摇把）拖动**即可手摇转笼，笼内球群靠真实三维碰撞进入接球圈即可摇出号码；
2. **自动连摇**：鼠标**双击球笼**，自动持续滚笼直至 **6 枚红球（`01`–`33`）+ 1 枚蓝球（`01`–`16`）** 全部物理碰出；
3. **移动与控制**：**单击拖动球笼以外的金属支架或底座**可任意摆放位置；右键桌宠或右下角托盘图标可调缩放比例（或 `Ctrl + 滚轮`）、静音、重置或退出。
