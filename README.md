# WinApp Craft

Windows 上的 C# / WPF 应用开发与启动平台。

安装 .NET 11 SDK，将 Codex CLI 加入 PATH，并使用 `codex login` 登录。在 Windows 上运行 `npm.cmd run build:installer`，然后双击 `dist\WinAppCraftSetup.exe`。安装程序将平台安装到当前用户的 `%LOCALAPPDATA%\WinAppCraft`，并创建开始菜单快捷方式。更新前请关闭平台，再运行安装程序。

点击「开发应用」，填写名称和需求。平台创建 WPF 工程，将需求通过标准输入交给 Codex，然后使用 `dotnet publish` 编译。点击应用库中的名称即可启动应用。

每个工程保存在平台安装目录下的 `apps\<独立 ID>`，包括原始需求、源代码和编译后的 `release\CraftApp.exe`。同名应用可分别保存。生成失败时，对话框会显示工程位置和错误信息。开发时使用 `dotnet run --project Platform`，应用库位于平台构建输出目录下。

在 Windows 上运行 `npm.cmd test` 构建平台并执行测试。
