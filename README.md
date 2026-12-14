# WinApp Craft

Windows 上的 C# / WPF 应用开发与启动平台。

安装 .NET 11 SDK，将 Codex CLI 加入 PATH，并使用 `codex login` 登录。安装 NSIS 3 后，在 Windows 上运行 `npm.cmd run build:installer`，然后双击 `dist\WinAppCraftSetup.exe`。安装时可以接受默认目录 `%LOCALAPPDATA%\WinAppCraft`，也可以选择其他目录。安装完成页可选择立即启动平台，以后也可通过开始菜单或安装目录下的 WinAppCraft.exe 打开。需要卸载时，在 Windows 设置的「已安装的应用」中选择 WinApp Craft；卸载会保留安装目录下已有的应用工程。

打开「关于」会自动检查 GitHub Releases，包括预发布版本。发现新版后点击「下载并重启升级」，平台会校验安装包、在当前安装目录更新并重新启动，保留已有应用。

点击「开发应用」，填写名称和需求。平台创建 WPF 工程，将需求通过标准输入交给 Codex。Codex 使用内建的 imagegen skill 按应用名称和用途生成 `CraftApp-icon.png`，平台将其转换为多尺寸 `CraftApp.ico`，再使用 `dotnet publish` 编译。应用库卡片、应用窗口标题栏和生成的 EXE 共用该图标。点击「启动」打开应用，或点击「编辑」输入新的功能需求。修改编译成功后，同一卡片即可启动新版。

每个工程保存在平台安装目录下的 `apps\<应用名>`，包括原始需求、源代码和编译后的 `release\CraftApp.exe`。目录名会处理 Windows 文件名限制，重名时依次加上“ (2)”、“ (3)”等后缀。旧版创建的工程仍可在原目录启动和编辑。生成失败时，对话框会显示工程位置和错误信息。开发时使用 `dotnet run --project Platform`，应用库位于平台构建输出目录下。

点击应用卡片上的「需求历史」，按提交顺序查看创建和修改需求，包括未成功的修改。工程目录下的 `requests.json` 保存提交时间和原文。旧工程的 `requirements.txt` 会作为一条旧版记录显示。

点击「删除」后，请核对应用名称和工程路径。确认后会永久删除整个工程目录，包括源码、需求历史、编译产物和目录中的用户数据。请先关闭应用并备份需要保留的文件。

安装 NSIS 3 后，在 Windows 上运行 `npm.cmd test` 构建平台并执行测试。

## 从源码构建并发布预发布版本

在装有 Git、Node.js（含 npm）、NSIS 3 和 .NET 11 SDK 的 Windows 电脑上打开 PowerShell。首次获取代码时运行：

```powershell
git clone https://github.com/walkskysu/winapp-craft.git
cd winapp-craft
```

已有本地仓库时，进入仓库目录，运行 `git switch main` 和 `git pull --ff-only origin main`。确认工作区干净，再编译并测试：

```powershell
npm.cmd run build:installer
npm.cmd test
```

两条命令都成功后，可在 `dist\WinAppCraftSetup.exe` 找到安装包。有标签推送权限的维护者可给刚刚验证的提交打标签。将示例值替换为尚未使用的、以 `v` 开头的版本标签：

```powershell
$tag = 'v0.2.0-rc.1'
git tag -a $tag -m "WinApp Craft $tag"
git push origin "refs/tags/$tag"
```

推送标签会触发 **Actions → Build release installer**。工作流在 Windows 上检出该标签，运行平台测试，重新构建安装包并测试首次安装、覆盖安装和卸载。全部通过后，打开 **Releases**，找到该标签对应的 **Pre-release**，从 **Assets** 下载 `WinAppCraftSetup.exe`。

如果已有同标签的 Release，重新运行工作流会替换同名附件，并保留原有发布状态。手动发布 Release 也会触发构建和上传。
