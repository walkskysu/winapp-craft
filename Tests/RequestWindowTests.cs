using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using Craft;

internal static class RequestWindowTests
{
    public static void Run()
    {
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            CheckDialog(submit: false);
            CheckDialog(submit: true);
            CheckDialog(submit: true, edit: true);
            CheckCards();
            app.Shutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static void CheckCards()
    {
        var window = new MainWindow { Width = 620, ShowInTaskbar = false, ShowActivated = false };
        var catalog = (ItemsControl)window.FindName("Apps");
        var apps = Enumerable.Range(1, 3).Select(i => new InstalledApp("同名应用", $"app-{i}")).ToArray();
        catalog.ItemsSource = apps;
        window.ContentRendered += (_, _) =>
        {
            var positions = new List<Point>();
            foreach (var app in apps)
            {
                var item = (ContentPresenter)catalog.ItemContainerGenerator.ContainerFromItem(app);
                positions.Add(item.TranslatePoint(new Point(), catalog));
                var elements = Descendants(item).ToList();
                var actions = elements.OfType<Button>().ToArray();
                if (elements.OfType<Image>().Single().Source is not DrawingImage icon || icon.Width <= 0 ||
                    !actions.Select(button => button.Content).SequenceEqual(new[] { "启动", "编辑", "需求历史", "删除" }) ||
                    actions.Any(button => !ReferenceEquals(button.DataContext, app)))
                    throw new Exception("A card is missing its icon or its app-specific actions");

                var card = (Border)VisualTreeHelper.GetChild(item, 0);
                var rowTop = actions[0].TranslatePoint(new Point(), card).Y;
                double previousRight = 0;
                foreach (var action in actions)
                {
                    var origin = action.TranslatePoint(new Point(), card);
                    if (!action.IsVisible || action.ActualHeight <= 0 || origin.Y != rowTop ||
                        origin.X <= previousRight || origin.X + action.ActualWidth > card.ActualWidth)
                        throw new Exception($"Card action {action.Content} must fit in a single spaced row");
                    previousRight = origin.X + action.ActualWidth;
                }
            }
            if (positions[1].X <= positions[0].X || positions[1].Y != positions[0].Y ||
                positions[2].X != positions[0].X || positions[2].Y <= positions[0].Y)
                throw new Exception("The app cards did not wrap to a second row");
            window.Close();
        };
        window.ShowDialog();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void CheckDialog(bool submit, bool edit = false)
    {
        var dialog = edit ? new RequestWindow(new InstalledApp("已有应用", "existing-id")) : new RequestWindow();
        dialog.ShowInTaskbar = false;
        dialog.ShowActivated = false;
        if (!submit)
        {
            dialog.Width = dialog.MinWidth;
            dialog.Height = dialog.MinHeight;
        }
        dialog.ContentRendered += (_, _) =>
        {
            var name = (TextBox)dialog.FindName("AppName");
            var requirements = (TextBox)dialog.FindName("Requirements");
            var primary = (Button)dialog.FindName("SubmitButton");
            var cancel = (Button)dialog.FindName("CancelButton");
            var content = (FrameworkElement)dialog.Content;
            var editorBottom = requirements.TranslatePoint(new Point(0, requirements.ActualHeight), content).Y;
            var buttonTop = primary.TranslatePoint(new Point(), content).Y;
            if (requirements.ActualHeight < requirements.FontSize + requirements.Padding.Top + requirements.Padding.Bottom ||
                editorBottom > buttonTop || buttonTop + primary.ActualHeight > content.ActualHeight)
                throw new Exception("The requirements editor or actions are clipped.");
            if (primary.Style == null || primary.Style != dialog.TryFindResource("AccentButtonStyle"))
                throw new Exception("The primary action did not load its Fluent style.");
            if (!requirements.AcceptsReturn || !cancel.IsCancel)
                throw new Exception("Multiline entry or keyboard cancellation is unavailable.");

            if (edit && (name.Text != "已有应用" || !name.IsReadOnly || requirements.Text.Length != 0))
                throw new Exception("Edit dialog did not target the existing app with a fresh request");
            if (!edit) name.Text = "读书记录";
            requirements.Text = "添加书名\n记录读书笔记";
            var peer = new ButtonAutomationPeer(submit ? primary : cancel);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        };
        if (dialog.ShowDialog() != submit)
            throw new Exception("The request dialog returned the wrong result.");
    }
}
