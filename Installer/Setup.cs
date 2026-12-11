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
            string wait = Array.Find(args, a => a.StartsWith("/waitpid="));
            if (wait != null)
            {
                int pid = int.Parse(wait.Substring(9));
                System.Diagnostics.Process parent = null;
                try { parent = System.Diagnostics.Process.GetProcessById(pid); }
                catch (ArgumentException) { } // Already exited.
                if (parent != null)
                    using (parent)
                        if (!parent.WaitForExit(30000)) throw new IOException("请关闭正在运行的 WinApp Craft。");
            }
            else if (!quiet)
            {
                var choice = MessageBox.Show("安装到 " + root + "？选择「否」可更改目录。", "WinApp Craft", MessageBoxButtons.YesNoCancel);
                if (choice == DialogResult.Cancel) return 0;
                if (choice == DialogResult.No)
                    using (var picker = new FolderBrowserDialog())
                    {
                        picker.Description = "选择 WinApp Craft 安装目录";
                        if (picker.ShowDialog() != DialogResult.OK) return 0;
                        root = picker.SelectedPath;
                    }
            }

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
            if (wait != null && !quiet) System.Diagnostics.Process.Start(Path.Combine(root, "Platform.exe"));
            else if (!quiet)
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
