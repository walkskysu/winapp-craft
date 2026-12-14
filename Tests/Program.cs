using Craft;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

RequestWindowTests.Run();

var tags = new[] { "v1.2.0-rc.2", "v1.2.0-rc.10", "v1.1.9", "unversioned" };
var releases = System.Text.Json.JsonSerializer.SerializeToElement(tags.Select(tag => new {
    tag_name = tag, draft = false, assets = new[] { new {
        name = "WinAppCraftSetup.exe", digest = "sha256:" + new string('a', 64)
    } }
}));
if (ReleaseUpdate.Find(releases, "v1.2.0-rc.1")?.Tag != "v1.2.0-rc.10" ||
    ReleaseUpdate.Find(releases, "v1.2.0") != null ||
    ReleaseUpdate.Find(releases, "v1.2.0-rc.10") != null)
    throw new Exception("Unexpected update selection or downgrade");

var root = Directory.CreateTempSubdirectory("craft-tests-");
try
{
    var library = new Library(root.FullName);
    try
    {
        await library.CreateAsync("应用", "  ", _ => {});
        throw new Exception("Blank requirements accepted");
    }
    catch (ArgumentException) { }
    if (root.GetDirectories().Length != 0) throw new Exception("Invalid request created files");

    foreach (var (name, expected) in new[] {
        ("  日程 助手  ", "日程 助手"), ("日程 助手", "日程 助手 (2)"),
        ("收支/计划.", "收支_计划"), ("收支:计划", "收支_计划 (2)"),
        ("NUL.txt", "_NUL.txt"), (".edits", "_.edits"), ("..", "应用")
    })
    {
        // Stop after the folder is allocated, before invoking the SDK or agent.
        try { await library.CreateAsync(name, "test", _ => throw new OperationCanceledException()); }
        catch (InvalidOperationException ex) when (ex.InnerException is OperationCanceledException) { }
        if (!File.Exists(Path.Combine(root.FullName, expected, "requirements.txt")))
            throw new Exception($"Unexpected project directory for {name}");
    }

    foreach (var id in new[] { "ready-a", "ready-b", "unfinished", "missing-build" })
    {
        var folder = root.CreateSubdirectory(id);
        if (id != "unfinished") File.WriteAllText(Path.Combine(folder.FullName, "title.txt"), "同名应用");
        if (id != "missing-build")
            File.WriteAllBytes(Path.Combine(folder.CreateSubdirectory("release").FullName, "CraftApp.exe"), []);
    }
    var apps = library.List().ToArray();
    if (apps.Length != 2 || apps.Any(app => app.Name != "同名应用") ||
        apps.Select(app => app.Executable).Distinct().Count() != 2)
        throw new Exception("Catalog did not preserve independent, completed applications");

    var legacy = apps[0];
    const string previous = "初始需求\n\n修改需求：\n旧修改";
    File.WriteAllText(Path.Combine(legacy.Directory, "requirements.txt"), previous);
    if (legacy.History().Single().Text != previous || apps[1].History().Length != 0)
        throw new Exception("Legacy history was lost or shared between same-name apps");
    const string multiline = "新需求\n\n修改需求：\n保留原文";
    try
    {
        await library.EditAsync(legacy, multiline, _ =>
        {
            try
            {
                library.Delete(legacy);
                throw new Exception("Deleted a project during editing");
            }
            catch (IOException) { }
            throw new OperationCanceledException();
        });
    }
    catch (OperationCanceledException) { }
    if (legacy.History() is not [{ Text: previous, SubmittedAt: null }, { Text: multiline, SubmittedAt: not null }])
        throw new Exception("Legacy migration lost a submission");
    // Exercise the real SDK template and publish pipeline without an online agent.
    var bin = root.CreateSubdirectory("tools").FullName;
    var sdk = Environment.GetEnvironmentVariable("PATH").Split(Path.PathSeparator)
        .First(path => File.Exists(Path.Combine(path, "dotnet.exe")));
    var previousPath = Environment.GetEnvironmentVariable("PATH");
    Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, bin, sdk, Environment.SystemDirectory));
    try
    {
        var shim = Path.Combine(bin, "codex.cmd");
        var fixture = new PngBitmapEncoder();
        fixture.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgra32,
            null, Enumerable.Repeat((byte)255, 64 * 64 * 4).ToArray(), 64 * 4)));
        using (var stream = File.Create(Path.Combine(bin, "fixture.png"))) fixture.Save(stream);
        const string receivePrompt = """
            @echo off
            "%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$f = [IO.File]::Create('received.txt'); [Console]::OpenStandardInput().CopyTo($f); $f.Dispose()"
            """ + "\r\n";
        File.WriteAllText(shim, receivePrompt + """copy /y "%~dp0fixture.png" CraftApp-icon.png > nul""");
        const string request = "显示一个带有 & 和 | 的窗口";
        await library.CreateAsync("新应用", request, Console.WriteLine);
        var app = library.List().Single(item => item.Name == "新应用");
        if (Path.GetFileName(app.Directory) != app.Name) throw new Exception("Project directory lost its name");
        var received = File.ReadAllText(Path.Combine(app.Directory, "received.txt"));
        if (!new[] { request, app.Name, "$imagegen", "CraftApp-icon.png" }.All(received.Contains))
            throw new Exception("Codex did not receive the request and app-specific icon instructions");
        var iconPath = Path.Combine(app.Directory, "CraftApp.ico");
        var icon = File.ReadAllBytes(iconPath);
        var firstSize = BitConverter.ToInt32(icon, 14);
        var firstOffset = BitConverter.ToInt32(icon, 18);
        if (app.Icon is not BitmapSource { PixelWidth: 48 } ||
            File.ReadAllBytes(app.Executable).AsSpan().IndexOf(icon.AsSpan(firstOffset, firstSize)) < 0)
            throw new Exception("Generated icon missing from the catalog or published executable");
        const string revision = "添加导出 & 预览功能";
        // Simulate an agent modifying the existing window; publish still uses the real SDK.
        var window = Path.Combine(app.Directory, "MainWindow.xaml");
        var originalWindow = File.ReadAllText(window);
        File.AppendAllText(window, "\n<!-- existing project -->");
        File.AppendAllText(Path.Combine(app.Directory, "release", "notes.txt"), "用户数据");
        File.WriteAllText(shim, receivePrompt + """echo ^<^!-- edited window --^> >> MainWindow.xaml""");
        await library.EditAsync(app, revision, Console.WriteLine);
        var editedWindow = File.ReadAllText(window);
        var history = File.ReadAllText(Path.Combine(app.Directory, "requirements.txt"));
        if (!editedWindow.Contains(originalWindow) || !editedWindow.Contains("existing project") ||
            !editedWindow.Contains("edited window") || !history.Contains(request) || !history.Contains(revision) ||
            !File.ReadAllText(Path.Combine(app.Directory, "received.txt")).Contains(revision) ||
            File.ReadAllText(Path.Combine(app.Directory, "release", "notes.txt")) != "用户数据" ||
            !File.ReadAllBytes(iconPath).SequenceEqual(icon) || !library.List().Contains(app) || library.List().Count() != 3)
            throw new Exception("Edit did not update the selected app in place or preserve its data");

        // A partially modified project that fails compilation must never replace the installed one.
        File.WriteAllText(shim, "@echo off\r\nmore > nul\r\necho invalid > MainWindow.xaml\r\n");
        var assembly = Path.Combine(app.Directory, "release", "CraftApp.dll");
        var built = File.ReadAllBytes(assembly);
        try
        {
            await library.EditAsync(app, "无法编译", Console.WriteLine);
            throw new Exception("Failed build was accepted");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("退出码")) { }
        if (library.List().Single(item => item == app).History() is not
            [{ Kind: "创建", Text: request, SubmittedAt: not null }, { Kind: "修改", Text: revision }, { Text: "无法编译" }])
            throw new Exception("Creation, successful and failed edits were not recorded in order");
        if (File.ReadAllText(window) != editedWindow || File.ReadAllText(Path.Combine(app.Directory, "requirements.txt")) != history ||
            !File.ReadAllBytes(assembly).SequenceEqual(built) || !library.List().Contains(app))
            throw new Exception("Failed edit damaged the installed app");
        File.WriteAllText(shim, "@echo off\r\nmore > nul\r\nexit /b 0\r\n");
        try
        {
            await library.CreateAsync("缺少图标", request, Console.WriteLine);
            throw new Exception("Creation without generated artwork was accepted");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("imagegen")) { }
        File.WriteAllText(shim, "@echo off\r\nmore > nul\r\nexit /b 7\r\n");
        try
        {
            await library.CreateAsync("失败", request, Console.WriteLine);
            throw new Exception("Failed agent was accepted");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("退出码 7")) { }
        if (library.List().Count() != 3) throw new Exception("Failed generation changed catalog");
        try
        {
            library.Delete(new InstalledApp(app.Name, Path.Combine(root.FullName, ".edits")));
            throw new Exception("Internal directory accepted for deletion");
        }
        catch (IOException) { }
        library.Delete(legacy);
        if (Directory.Exists(legacy.Directory) || !library.List().ToHashSet().SetEquals([apps[1], app]))
            throw new Exception("Deletion did not isolate the selected project");
    }
    finally { Environment.SetEnvironmentVariable("PATH", previousPath); }
    Console.WriteLine("Catalog, validation, agent failure and WPF publish checks passed.");
}
finally { root.Delete(true); }
