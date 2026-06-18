using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Coach.App.Views;

public partial class HelpDialog : Window
{
    public HelpDialog()
    {
        InitializeComponent();
    }

    public HelpDialog(string title, string body) : this()
    {
        Title = title;
        TitleText.Text = title;
        BodyText.Text = body;
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (string.IsNullOrWhiteSpace(Title) && TitleText.Text is { Length: > 0 } t)
            Title = t;
    }
}
