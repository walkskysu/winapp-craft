# WinApp Craft

Windows 上的 C# / WPF 应用开发与启动平台。

安装 .NET 11 SDK，将 Codex CLI 加入 PATH，并使用 `codex login` 登录。在仓库根目录运行 `dotnet run --project Platform`。

点击「开发应用」，填写名称和需求。平台创建 WPF 工程，将需求通过标准输入交给 Codex，然后使用 `dotnet publish` 编译。点击应用库中的名称即可启动应用。

每个工程保存在 `%LOCALAPPDATA%\WinAppCraft\Apps\<独立 ID>`，包括原始需求、源代码和 release 输出。同名应用可分别保存。生成失败时，对话框会显示工程位置和错误信息。

在 Windows 上运行 `npm.cmd test` 构建平台并执行测试。
