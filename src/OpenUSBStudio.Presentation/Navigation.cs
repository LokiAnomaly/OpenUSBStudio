// SPDX-License-Identifier: GPL-3.0-or-later
namespace OpenUSBStudio.Presentation;

/// <summary>Lets a page send the user to another one.</summary>
public interface INavigator
{
    void NavigateTo(PageId id);
}

public interface INavigationService : INavigator
{
    IReadOnlyList<PageViewModel> Pages { get; }
    PageViewModel Current { get; }
    event EventHandler? CurrentChanged;
}

public sealed class NavigationService : INavigationService
{
    public NavigationService(IReadOnlyList<PageViewModel> pages)
    {
        if (pages.Count == 0) throw new ArgumentException("At least one page is needed.", nameof(pages));
        if (pages.Select(p => p.Id).Distinct().Count() != pages.Count)
            throw new ArgumentException("Page ids must be unique.", nameof(pages));
        Pages = pages;
        Current = pages[0];
    }

    public IReadOnlyList<PageViewModel> Pages { get; }
    public PageViewModel Current { get; private set; }
    public event EventHandler? CurrentChanged;

    public void NavigateTo(PageId id)
    {
        var page = Pages.FirstOrDefault(p => p.Id == id)
            ?? throw new ArgumentException($"No page is registered for {id}.", nameof(id));
        if (ReferenceEquals(page, Current)) return;
        Current = page;
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class ShellViewModel : ViewModelBase
{
    private readonly INavigationService _navigation;

    public ShellViewModel(INavigationService navigation)
    {
        _navigation = navigation;
        navigation.CurrentChanged += (_, _) => Raise(nameof(SelectedPage));
    }

    public IReadOnlyList<PageViewModel> Pages => _navigation.Pages;

    public PageViewModel? SelectedPage
    {
        get => _navigation.Current;
        set
        {
            if (value != null) _navigation.NavigateTo(value.Id); // a list can clear its selection
        }
    }
}
