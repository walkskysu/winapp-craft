using System.Diagnostics;
using System.IO;
using System.Text;

namespace Craft;

public record InstalledApp(string Name, string Directory)
{
    public string Executable => Path.Combine(Directory, "release", "CraftApp.exe");
    public void Launch() => Process.Start(new ProcessStartInfo(Executable)
    {
        WorkingDirectory = Path.GetDirectoryName(Executable)!
    })?.Dispose();
}

public class Library(string root)
{
    public IEnumerable<InstalledApp> List()
    {
        Directory.CreateDirectory(root);
        foreach (var directory in Directory.GetDirectories(root))
        {
            var title = Path.Combine(directory, "title.txt");
            if (!File.Exists(title)) continue;
            var app = new InstalledApp(File.ReadAllText(title), directory);
            if (File.Exists(app.Executable)) yield return app;
        }
    }

    public async Task CreateAsync(string name, string request, Action<string> status)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request);
        var directory = Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "requirements.txt"), request);
            status("正在创建 WPF 工程…");
            await Run(directory, "dotnet", ["new", "wpf", "-n", "CraftApp", "-o", ".", "--no-restore"]);
            status("Codex 正在实现需求…");
            var prompt = "请在当前目录实现下面的 Windows 应用。使用已有的 C#/.NET WPF 工程 CraftApp.csproj，保持程序集名 CraftApp。\n" + request;
            string[] args = ["exec", "--sandbox", "workspace-write", "--skip-git-repo-check", "-"];
            var native = Environment.GetEnvironmentVariable("PATH")!.Split(Path.PathSeparator)
                .Select(path => Path.Combine(path.Trim('"'), "codex.exe")).FirstOrDefault(File.Exists);
            if (native != null)
                await Run(directory, native, args, prompt);
            else
                await Run(directory, Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    ["/d", "/c", "codex.cmd", .. args], prompt);
            status("正在编译应用…");
            await Run(directory, "dotnet", ["publish", "CraftApp.csproj", "-c", "Release", "-p:UseAppHost=true", "-o", "release"]);
            if (!File.Exists(new InstalledApp(name, directory).Executable))
                throw new IOException("构建未生成 CraftApp.exe");
            File.WriteAllText(Path.Combine(directory, "title.tmp"), name.Trim());
            File.Move(Path.Combine(directory, "title.tmp"), Path.Combine(directory, "title.txt"));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"开发失败，工程保存在 {directory}\n{ex.Message}", ex);
        }
    }

    private static async Task Run(string directory, string command, string[] args, string? input = null)
    {
        var start = new ProcessStartInfo(command)
        {
            WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            RedirectStandardInput = input != null,
            StandardInputEncoding = input == null ? null : new UTF8Encoding(false)
        };
        foreach (var argument in args) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (input != null)
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        await process.WaitForExitAsync();
        var output = await stdout + "\n" + await stderr;
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{Path.GetFileName(command)} 退出码 {process.ExitCode}\n{output[Math.Max(0, output.Length - 2000)..]}");
    }
}
