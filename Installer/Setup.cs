using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class Setup
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool quiet = Array.IndexOf(args, "/quiet") >= 0;
        try
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinAppCraft");
            foreach (string arg in args)
                if (arg.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase))
                    root = Path.GetFullPath(arg.Substring(5));
            if (!quiet && MessageBox.Show("安装 WinApp Craft 到 " + root + "？", "WinApp Craft",
                MessageBoxButtons.OKCancel) != DialogResult.OK) return 0;

            Directory.CreateDirectory(Path.Combine(root, "apps"));
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("platform.zip"))
            using (var archive = new ZipArchive(stream))
            {
                foreach (var entry in archive.Entries)
                {
                    string destination = Path.Combine(root, entry.FullName);
                    if (entry.Name.Length == 0) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (var input = entry.Open())
                    using (var output = File.Create(destination))
                        input.CopyTo(output);
                }
            }
            if (!quiet)
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut = shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "WinApp Craft.lnk"));
                shortcut.TargetPath = Path.Combine(root, "Platform.exe");
                shortcut.WorkingDirectory = root;
                shortcut.Save();
                MessageBox.Show("安装完成，可从开始菜单启动 WinApp Craft。", "WinApp Craft");
            }
            return 0;
        }
        catch (Exception ex)
        {
            if (!quiet) MessageBox.Show(ex.Message, "安装失败");
            return 1;
        }
    }
}
