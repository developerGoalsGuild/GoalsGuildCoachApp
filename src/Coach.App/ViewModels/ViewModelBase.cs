using CommunityToolkit.Mvvm.ComponentModel;
using Coach.App.I18n;

namespace Coach.App.ViewModels;

public abstract partial class ViewModelBase : ObservableObject
{
    protected static string T(string key) => Strings.T(key);
    protected static string T(string key, params object[] args) => Strings.T(key, args);

    public virtual void RefreshStrings()
    {
    }
}
