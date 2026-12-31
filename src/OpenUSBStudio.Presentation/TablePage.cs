// SPDX-License-Identifier: GPL-3.0-or-later
using System.Text;
using System.Windows.Input;
using OpenUSBStudio.Core.Export;

namespace OpenUSBStudio.Presentation;

/// <summary>A page built around one table: refresh, copy and export.</summary>
public abstract class TablePageViewModel : PageViewModel
{
    public const string ExportFilter = "CSV|*.csv|JSON|*.json|XML|*.xml|HTML|*.html|Text|*.txt";

    protected TablePageViewModel(PageId id, string title, string glyph, IUserInterface ui, TableViewModel table)
        : base(id, title, glyph)
    {
        Ui = ui;
        Table = table;
        RefreshCommand = Run(LoadAsync);
        ExportCommand = Run(ExportAsync);
        CopyRowCommand = new Command(() =>
        {
            if (Table.SelectedRow is { } row) Ui.Copy(string.Join('\t', row.Cells));
        });
    }

    protected IUserInterface Ui { get; }
    public TableViewModel Table { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand CopyRowCommand { get; }

    protected AsyncCommand Run(Func<Task> action) =>
        new(action, e => Ui.Notify(Severity.Critical, Title, e.Message));

    private async Task ExportAsync()
    {
        var path = await Ui.PickSaveFileAsync($"openusbstudio-{Id.ToString().ToLowerInvariant()}.csv", ExportFilter);
        if (path is null) return;
        var format = Exporter.FromExtension(path);
        // The byte order mark is for Excel, which otherwise misreads non-ASCII CSV.
        await File.WriteAllTextAsync(path, Exporter.Write(Table.ToExport(Title), format),
            new UTF8Encoding(format == ExportFormat.Csv));
        Ui.Notify(Severity.Success, "Exported", path);
    }
}
