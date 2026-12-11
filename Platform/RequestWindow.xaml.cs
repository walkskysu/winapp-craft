using System.Windows;

namespace Craft;

public partial class RequestWindow : Window
{
    public RequestWindow() => InitializeComponent();

    private void Submit(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(AppName.Text) || string.IsNullOrWhiteSpace(Requirements.Text))
        {
            MessageBox.Show(this, "请填写应用名称和需求。");
            return;
        }
        DialogResult = true;
    }
}
