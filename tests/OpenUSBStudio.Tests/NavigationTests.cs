// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Presentation;
using Xunit;

namespace OpenUSBStudio.Tests;

public class NavigationTests
{
    private static NavigationService Create() => new(ModuleCatalog.Create("1.2.3"));

    [Fact]
    public void Catalog_has_one_page_for_every_id() =>
        Assert.Equal(Enum.GetValues<PageId>(), Create().Pages.Select(p => p.Id));

    [Fact]
    public void Starts_on_overview() => Assert.Equal(PageId.Overview, Create().Current.Id);

    [Fact]
    public void Navigating_changes_the_page_once()
    {
        var navigation = Create();
        var changes = 0;
        navigation.CurrentChanged += (_, _) => changes++;
        navigation.NavigateTo(PageId.Inventory);
        navigation.NavigateTo(PageId.Inventory);
        Assert.Equal(PageId.Inventory, navigation.Current.Id);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Unknown_page_is_rejected() =>
        Assert.Throws<ArgumentException>(() => Create().NavigateTo((PageId)999));

    [Fact]
    public void Duplicate_ids_are_rejected() =>
        Assert.Throws<ArgumentException>(() => new NavigationService(
            [new AboutPageViewModel("1"), new AboutPageViewModel("2")]));

    [Fact]
    public void Empty_page_list_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new NavigationService([]));

    [Fact]
    public void Shell_follows_navigation_and_ignores_a_cleared_selection()
    {
        var navigation = Create();
        var shell = new ShellViewModel(navigation);
        var raised = new List<string?>();
        shell.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        navigation.NavigateTo(PageId.Topology);
        shell.SelectedPage = null;

        Assert.Equal(PageId.Topology, shell.SelectedPage!.Id);
        Assert.Equal(new[] { nameof(ShellViewModel.SelectedPage) }, raised);
    }

    [Fact]
    public void Planned_pages_state_that_they_are_not_implemented() =>
        Assert.All(Create().Pages.OfType<PlannedPageViewModel>(),
            page => Assert.StartsWith("Not implemented yet", page.Status));
}
