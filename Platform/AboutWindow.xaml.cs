using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;

namespace Craft;

public partial class AboutWindow : Window
{
    private static readonly HttpClient Client = new() { DefaultRequestHeaders = { UserAgent = { new("WinAppCraft", "1.0") } } };
    private ReleaseUpdate? update;
    private bool downloading;

    public AboutWindow()
    {
        InitializeComponent();
        Closing += (_, e) => e.Cancel = downloading;
    }

    private async void Check(object sender, RoutedEventArgs e)
    {
        try
        {
            string file = Path.Combine(AppContext.BaseDirectory, "release-tag.txt");
            string installed = File.Exists(file) ? File.ReadAllText(file).Trim() : "0.0.0";
            VersionLabel.Text = "WinApp Craft · " + installed;
            Status.Text = "正在检查 GitHub Releases…";
            for (int page = 1; IsVisible; page++)
            {
                var url = $"https://api.github.com/repos/walkskysu/winapp-craft/releases?per_page=100&page={page}";
                using var releases = JsonDocument.Parse(await Client.GetStringAsync(url));
                update = ReleaseUpdate.Find(releases.RootElement, update?.Tag ?? installed) ?? update;
                if (releases.RootElement.GetArrayLength() < 100) break;
            }
            Status.Text = update == null ? "没有可用更新。" : "可升级到 " + update.Tag;
            if (update != null) Install.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { Status.Text = "检查更新失败：" + ex.Message; }
    }

    private async void Upgrade(object sender, RoutedEventArgs e)
    {
        if (update == null) return;
        downloading = true;
        Install.IsEnabled = false;
        string file = Path.Combine(Path.GetTempPath(), $"WinAppCraftSetup-{Guid.NewGuid():N}.exe");
        try
        {
            Status.Text = "正在下载安装包…";
            using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using var input = await Client.GetStreamAsync(update.Download);
                await input.CopyToAsync(output);
                output.Position = 0;
                var digest = Convert.ToHexString(await SHA256.HashDataAsync(output));
                if (!digest.Equals(update.Digest, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("安装包校验失败。");
            }
            var start = new ProcessStartInfo(file) { UseShellExecute = false };
            start.ArgumentList.Add("/dir=" + AppContext.BaseDirectory);
            start.ArgumentList.Add("/waitpid=" + Environment.ProcessId);
            Process.Start(start);
            downloading = false;
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            downloading = false;
            Install.IsEnabled = true;
            Status.Text = "升级失败：" + ex.Message;
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
