using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class SolidtimeEntryItem : ObservableObject
{
    public SolidtimeEntry Entry { get; }
    [ObservableProperty] public partial bool IsSelected { get; set; }

    /// <summary>Billable rate as currency text, or a fallback label when the entry carries no rate.</summary>
    public string RateDisplay => Entry.BillableRate is { } rate ? CurrencyText.Format(rate) : "customer rate";

    public SolidtimeEntryItem(SolidtimeEntry entry) => Entry = entry;
}

public partial class SolidtimePickerViewModel : ObservableObject
{
    private readonly ISolidtimeConnector _connector;
    private readonly SolidtimeSettings _settings;

    /// <summary>Fallback unit price when an entry carries no billable rate.</summary>
    public decimal CustomerRate { get; }

    public ObservableCollection<SolidtimeEntryItem> Entries { get; } = [];

    [ObservableProperty] public partial string? StatusMessage { get; set; }

    public SolidtimePickerViewModel(ISolidtimeConnector connector, SolidtimeSettings settings, decimal customerRate)
    {
        _connector = connector;
        _settings = settings;
        CustomerRate = customerRate;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        Entries.Clear();
        try
        {
            // The query runs off the UI thread so the window stays responsive while
            // solidtime answers; the continuation updates Entries back on the UI thread.
            var entries = await Task.Run(() => _connector.RunScript(_settings));
            foreach (var entry in entries)
                Entries.Add(new SolidtimeEntryItem(entry));
            StatusMessage = $"{Entries.Count} unbilled entries. Select the ones to add.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Extraction failed: {ex.Message}";
        }
    }

    public IReadOnlyList<InvoiceLine> BuildSelectedLines()
    {
        var selected = Entries.Where(i => i.IsSelected).Select(i => i.Entry).ToList();
        return selected.Count == 0 ? [] : SolidtimeProjection.ToLines(selected, CustomerRate);
    }
}
