using System.Windows;

namespace Craft;

public partial class RequestWindow : Window
{
    public RequestWindow() => InitializeComponent();

    public RequestWindow(InstalledApp app) : this()
    {
        Title = Heading.Text = "编辑应用";
        AppName.Text = app.Name;
        AppName.IsReadOnly = true;
        RequestLabel.Content = "希望添加或修改哪些功能？";
        SubmitButton.Content = "开始修改";
        System.Windows.Input.FocusManager.SetFocusedElement(this, Requirements);
    }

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
