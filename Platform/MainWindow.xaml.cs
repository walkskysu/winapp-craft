using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Craft;

public partial class MainWindow : Window
{
    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());

    private readonly Library library = new(Path.Combine(AppContext.BaseDirectory, "apps"));

    public MainWindow()
    {
        InitializeComponent();
        Refresh();
        Closing += (_, e) => { if (!CreateButton.IsEnabled) { e.Cancel = true; Status.Text = "请等待本次开发完成后关闭窗口。"; } };
    }

    private void About(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private void Refresh()
    {
        try
        {
            var apps = library.List().OrderBy(app => app.Name).ToList();
            Apps.ItemsSource = apps;
            Status.Text = apps.Count == 0 ? "还没有应用。点击「开发应用」创建第一个。" : $"共 {apps.Count} 个应用";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private async void Create(object sender, RoutedEventArgs e)
    {
        var dialog = new RequestWindow { Owner = this };
        if (dialog.ShowDialog() != true) return;
        CreateButton.IsEnabled = false;
        try
        {
            await library.CreateAsync(dialog.AppName.Text, dialog.Requirements.Text, message => Status.Text = message);
            Refresh();
        }
        catch (Exception ex)
        {
            Status.Text = "开发失败";
            MessageBox.Show(this, ex.Message, "开发失败");
        }
        finally { CreateButton.IsEnabled = true; }
    }

    private void Launch(object sender, RoutedEventArgs e)
    {
        try { ((InstalledApp)((Button)sender).DataContext).Launch(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "启动失败"); Refresh(); }
    }
}
