# WinApp Craft

Windows 上的 C# / WPF 应用开发与启动平台。

安装 .NET 11 SDK，将 Codex CLI 加入 PATH，并使用 `codex login` 登录。在 Windows 上运行 `npm.cmd run build:installer`，然后双击 `dist\WinAppCraftSetup.exe`。安装程序将平台安装到当前用户的 `%LOCALAPPDATA%\WinAppCraft`，并创建开始菜单快捷方式。更新前请关闭平台，再运行安装程序。

点击「开发应用」，填写名称和需求。平台创建 WPF 工程，将需求通过标准输入交给 Codex，然后使用 `dotnet publish` 编译。点击应用库中的名称即可启动应用。

每个工程保存在平台安装目录下的 `apps\<独立 ID>`，包括原始需求、源代码和编译后的 `release\CraftApp.exe`。同名应用可分别保存。生成失败时，对话框会显示工程位置和错误信息。开发时使用 `dotnet run --project Platform`，应用库位于平台构建输出目录下。

在 Windows 上运行 `npm.cmd test` 构建平台并执行测试。

## 从源码构建并发布预发布版本

在装有 Git、Node.js（含 npm）和 .NET 11 SDK 的 Windows 电脑上打开 PowerShell。首次获取代码时运行：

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

推送标签会触发 **Actions → Build release installer**。工作流在 Windows 上检出该标签，运行平台测试，重新构建安装包并测试首次安装和覆盖安装。全部通过后，打开 **Releases**，找到该标签对应的 **Pre-release**，从 **Assets** 下载 `WinAppCraftSetup.exe`。

如果已有同标签的 Release，重新运行工作流会替换同名附件，并保留原有发布状态。手动发布 Release 也会触发构建和上传。
