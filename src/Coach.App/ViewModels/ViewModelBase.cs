using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Coach.App.I18n;

namespace Coach.App.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    protected static string T(string key) => Strings.T(key);
    protected static string T(string key, params object[] args) => Strings.T(key, args);

    [ObservableProperty] private string _helpButtonLabel = "";

    public virtual string? PanelHelpTopic => null;

    public bool HasPanelHelp => !string.IsNullOrWhiteSpace(PanelHelpTopic);

    public event Action<string>? HelpRequested;

    public virtual void RefreshStrings()
    {
        HelpButtonLabel = T("btn_help");
    }

    [RelayCommand(CanExecute = nameof(HasPanelHelp))]
    protected void ShowPanelHelp()
    {
        if (PanelHelpTopic is { Length: > 0 } topic)
            HelpRequested?.Invoke(topic);
    }
}
