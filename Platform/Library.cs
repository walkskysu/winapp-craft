using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Craft;

public record FeatureRequest(DateTimeOffset? SubmittedAt, string Kind, string Text);

public record InstalledApp(string Name, string Directory)
{
    public FeatureRequest[] History()
    {
        var file = Path.Combine(Directory, "requests.json");
        if (File.Exists(file))
            return JsonSerializer.Deserialize<FeatureRequest[]>(File.ReadAllText(file))
                ?? throw new InvalidDataException("需求记录格式错误");

        // Older projects used free-form text with no reliable entry boundaries.
        var legacy = Path.Combine(Directory, "requirements.txt");
        return File.Exists(legacy) ? [new(null, "旧版需求", File.ReadAllText(legacy))] : [];
    }

    internal static void SaveHistory(string directory, FeatureRequest[] entries)
    {
        var file = Path.Combine(directory, "requests.json");
        var temp = file + "." + Guid.NewGuid().ToString("N");
        File.WriteAllText(temp, JsonSerializer.Serialize(entries));
        File.Move(temp, file, true);
    }

    public System.Windows.Media.ImageSource Icon => AppIcon.ForProject(Directory);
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
        var directory = CreateProjectDirectory(name);
        try
        {
            FeatureRequest[] history = [new(DateTimeOffset.Now, "创建", request)];
            InstalledApp.SaveHistory(directory, history);
            File.WriteAllText(Path.Combine(directory, "requirements.txt"), request);
            status("正在创建 WPF 工程…");
            await Run(directory, "dotnet", ["new", "wpf", "-n", "CraftApp", "-o", ".", "--no-restore"]);
            var prompt = $"请在当前目录实现 Windows 应用「{name.Trim()}」。使用已有的 C#/.NET WPF 工程 CraftApp.csproj，保持程序集名 CraftApp。\n" +
                $"使用 Codex 内建的 $imagegen skill，根据应用名称和需求生成专属的方形透明背景图标，将生成的 PNG 保存为工程根目录的 {AppIcon.Artwork}。" +
                "平台会在编译时嵌入图标，各窗口使用默认的程序集图标。\n应用需求：\n" + request;
            await ImplementAsync(directory, prompt, status, createIcon: true);
            InstalledApp.SaveHistory(directory, history);
            File.WriteAllText(Path.Combine(directory, "title.tmp"), name.Trim());
            File.Move(Path.Combine(directory, "title.tmp"), Path.Combine(directory, "title.txt"));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"开发失败，工程保存在 {directory}\n{ex.Message}", ex);
        }
    }

    private string CreateProjectDirectory(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var stem = new string(name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        // Leave room for suffixes, edit locks and generated project files.
        if (stem.Length > 120)
            stem = stem[..(char.IsHighSurrogate(stem[119]) ? 119 : 120)];
        stem = stem.TrimEnd(' ', '.');
        if (stem.Length == 0) stem = "应用";
        if (stem.Equals(".edits", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(stem.Split('.')[0].TrimEnd(), @"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³])$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            stem = "_" + stem;

        var edits = Directory.CreateDirectory(Path.Combine(root, ".edits")).FullName;
        var staging = Directory.CreateDirectory(Path.Combine(edits, Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            for (var index = 1; ; index++)
            {
                var leaf = index == 1 ? stem : $"{stem} ({index})";
                var directory = Path.Combine(Path.GetFullPath(root), leaf);
                // An edit can briefly move the original project aside.
                if (Directory.Exists(directory) || File.Exists(directory) ||
                    File.Exists(Path.Combine(edits, leaf + ".lock"))) continue;
                try
                {
                    Directory.Move(staging, directory);
                    return directory;
                }
                catch (IOException) when (Directory.Exists(directory) || File.Exists(directory)) { }
            }
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging);
        }
    }

    private FileStream LockProject(InstalledApp app)
    {
        var id = Path.GetFileName(app.Directory);
        if (id.Equals(".edits", StringComparison.OrdinalIgnoreCase) ||
            !Directory.EnumerateDirectories(root).Contains(app.Directory, StringComparer.Ordinal) ||
            File.GetAttributes(app.Directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("无效的应用目录");
        var edits = Directory.CreateDirectory(Path.Combine(root, ".edits")).FullName;
        if (File.GetAttributes(edits).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("无效的临时目录");
        return new FileStream(Path.Combine(edits, id + ".lock"), FileMode.OpenOrCreate,
            FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    public void Delete(InstalledApp app)
    {
        using var editLock = LockProject(app);
        if (!File.Exists(app.Executable) || File.ReadAllText(Path.Combine(app.Directory, "title.txt")) != app.Name)
            throw new IOException("应用已发生变化，请刷新后重试。");
        // Detach the entire project before removing files so a partial cleanup cannot leave a broken card.
        var retired = Path.Combine(root, ".edits", Guid.NewGuid().ToString("N"));
        Directory.Move(app.Directory, retired);
        try { Directory.Delete(retired, true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"应用已移除，部分文件未能清理：{retired}\n{ex.Message}", ex);
        }
    }

    public async Task EditAsync(InstalledApp app, string request, Action<string> status)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request);
        using var editLock = LockProject(app);
        FeatureRequest[] history = [.. app.History(), new(DateTimeOffset.Now, "修改", request)];
        InstalledApp.SaveHistory(app.Directory, history);
        var edits = Path.GetDirectoryName(editLock.Name)!;
        var work = Directory.CreateDirectory(Path.Combine(edits, Guid.NewGuid().ToString("N"))).FullName;
        var project = Path.Combine(work, "project");
        var backup = Path.Combine(work, "previous");
        try
        {
            status("正在准备现有工程…");
            await Task.Run(() => CopyTree(app.Directory, project, skipBuildOutputs: true));
            var requirements = Path.Combine(project, "requirements.txt");
            var original = File.Exists(requirements) ? File.ReadAllText(requirements) : "";
            var prompt = "请修改当前目录的已有 WPF 工程 CraftApp.csproj，保留未涉及的功能和程序集名 CraftApp。\n修改需求：\n" + request;
            await ImplementAsync(project, prompt, status);
            InstalledApp.SaveHistory(project, history);
            File.WriteAllText(requirements, original + "\n\n修改需求：\n" + request);
            File.WriteAllText(Path.Combine(project, "title.txt"), app.Name);

            // Keep files saved by the app alongside its executable.
            await Task.Run(() => CopyTree(Path.Combine(app.Directory, "release"), Path.Combine(project, "release")));
            Directory.Move(app.Directory, backup);
            try { Directory.Move(project, app.Directory); }
            catch
            {
                Directory.Move(backup, app.Directory);
                throw;
            }
            Directory.Delete(backup, true);
        }
        finally
        {
            // Retain the previous project if restoring it failed.
            if (!Directory.Exists(backup)) Directory.Delete(work, true);
        }
    }

    private static void CopyTree(string source, string destination, bool skipBuildOutputs = false)
    {
        Directory.CreateDirectory(destination);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if (skipBuildOutputs && new[] { "bin", "obj", "release" }.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
                continue;
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"无法复制链接：{entry.FullName}");
            var target = Path.Combine(destination, entry.Name);
            if (entry is DirectoryInfo) CopyTree(entry.FullName, target);
            else if (!File.Exists(target)) File.Copy(entry.FullName, target);
        }
    }

    private static async Task ImplementAsync(string directory, string prompt, Action<string> status, bool createIcon = false)
    {
        status("Codex 正在实现需求…");
        string[] args = ["exec", "--sandbox", "workspace-write", "--skip-git-repo-check", "-"];
        var native = Environment.GetEnvironmentVariable("PATH")!.Split(Path.PathSeparator)
            .Select(path => Path.Combine(path.Trim('"'), "codex.exe")).FirstOrDefault(File.Exists);
        if (native != null)
            await Run(directory, native, args, prompt);
        else
            await Run(directory, Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                ["/d", "/c", "codex.cmd", .. args], prompt);
        if (createIcon)
        {
            status("正在准备应用图标…");
            await Task.Run(() =>
            {
                AppIcon.CreateWindowsIcon(directory);
                var projectPath = Path.Combine(directory, "CraftApp.csproj");
                var project = XDocument.Load(projectPath);
                var ns = project.Root!.Name.Namespace;
                project.Root.Add(new XElement(ns + "PropertyGroup", new XElement(ns + "ApplicationIcon", AppIcon.WindowsIcon)));
                project.Save(projectPath);
            });
        }
        status("正在编译应用…");
        await Run(directory, "dotnet", ["publish", "CraftApp.csproj", "-c", "Release", "-p:UseAppHost=true", "-o", "release"]);
        if (!File.Exists(Path.Combine(directory, "release", "CraftApp.exe")))
            throw new IOException("构建未生成 CraftApp.exe");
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
