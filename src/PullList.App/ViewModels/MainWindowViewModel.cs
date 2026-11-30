using CommunityToolkit.Mvvm.ComponentModel;

namespace PullList.App.ViewModels;

/// <summary>View model for <c>MainWindow</c>.</summary>
public partial class MainWindowViewModel : ObservableObject
{
    /// <summary>The window title.</summary>
    public string Title => AppInfo.DisplayName;

    /// <summary>Placeholder text until Browse mode lands.</summary>
    public string Welcome => "Pick a week to get started.";
}
