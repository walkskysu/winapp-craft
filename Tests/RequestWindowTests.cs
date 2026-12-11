using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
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
            app.Shutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static void CheckDialog(bool submit)
    {
        var dialog = new RequestWindow { ShowInTaskbar = false, ShowActivated = false };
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

            name.Text = "读书记录";
            requirements.Text = "添加书名\n记录读书笔记";
            var peer = new ButtonAutomationPeer(submit ? primary : cancel);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        };
        if (dialog.ShowDialog() != submit)
            throw new Exception("The request dialog returned the wrong result.");
    }
}
