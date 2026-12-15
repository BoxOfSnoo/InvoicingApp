using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace InvoicingApp.Core;

public sealed class BusinessProfile
{
    public required string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public List<string> PaymentTermsList { get; set; } = ["Due on receipt", "Net 15", "Net 30", "Net 45", "Net 60"];
}

/// <summary>A user-defined tax: rate is a fraction (0.13), registration is the tax number shown on invoices.
/// Provinces is a comma-separated list of province codes (e.g. "AB, MB"); blank = never auto-selected by customer province.</summary>
public sealed class TaxDefinition
{
    public int Id { get; set; }
    public required string Name { get; set; } = "";
    public decimal Rate { get; set; }
    public string Registration { get; set; } = "";
    public string Provinces { get; set; } = "";
    /// <summary>Label on the footer registration line, e.g. "GST/HST"; blank = the tax name.</summary>
    public string RegistrationLabel { get; set; } = "";
    /// <summary>Print this registration number on every invoice, even when the tax is not applied to it.</summary>
    public bool AlwaysShowOnInvoice { get; set; }
}

/// <summary>One tax applied to an invoice. On finalized invoices this is the snapshot taken at finalization;
/// Amount is filled by the calculator from Rate × subtotal.</summary>
public sealed class InvoiceTax
{
    public string Name { get; set; } = "";
    public decimal Rate { get; set; }
    public string Registration { get; set; } = "";
    public decimal Amount { get; set; }

    /// <summary>Display label with the rate spelled out, e.g. "HST (13%)".</summary>
    public string Label => $"{Name} ({Rate * 100:0.###}%)";
}

/// <summary>Rounding direction applied to tracked time entries.</summary>
public enum RoundingDirection { Up, Nearest }

public sealed class Customer
{
    public int Id { get; set; }
    public required string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>Default unit price for time-based lines.</summary>
    public decimal HourlyRate { get; set; }
    /// <summary>Ids of taxes applied to this customer's invoices. Each tax is computed on the subtotal; taxes never compound.</summary>
    public List<int> TaxIds { get; set; } = [];
    public string PaymentTerms { get; set; } = "Due on receipt";
    /// <summary>Province code (e.g. "BC"). Entering it auto-checks taxes listing this province.</summary>
    public string Province { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Rounding applied to tracked time entries, in minutes. 0 = none.</summary>
    public int RoundingIncrementMinutes { get; set; } = 15;
    public RoundingDirection RoundingDirection { get; set; } = RoundingDirection.Up;
}

public enum InvoiceStatus { Draft, Finalized, Paid }

public sealed class Invoice
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public string Notes { get; set; } = "";
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    /// <summary>Assigned at finalization as bare five-digit digits, e.g. 00042 — the "Invoice"
    /// prefix is display-only (PDF themes, export filenames). Null while draft.</summary>
    public string? Number { get; set; }
    public DateOnly? PaymentDate { get; set; }
    /// <summary>Per-tax snapshot taken at finalization (name, rate, registration). Empty while draft.</summary>
    public List<InvoiceTax> Taxes { get; set; } = [];
    public List<InvoiceLine> Lines { get; set; } = [];
}

/// <summary>One retired invoice number, recorded when a finalized invoice is reopened.</summary>
public sealed class InvoiceHistoryEntry
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public required string Number { get; set; } = "";
    /// <summary>Comma-separated solidtime tags finalization applies to the number, e.g. "invoiced,00042,2026".</summary>
    public string Tags { get; set; } = "";
    public DateOnly RetiredAt { get; set; }
}

/// <summary>Kind of an invoice line: normal (priced), note (comment, no amounts), subtotal (running-total display with an overline).</summary>
public enum LineKind
{
    Normal,
    Note,
    Subtotal,
}

/// <summary>Observable so the invoice UI can recompute totals on every edit.</summary>
public partial class InvoiceLine : ObservableObject
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    /// <summary>solidtime time-entry id when the line came from a solidtime import; null otherwise.
    /// Provenance for post-finalize tagging; never edited in the UI.</summary>
    public string? SolidtimeEntryId { get; set; }
    [ObservableProperty] public partial string Description { get; set; } = "";
    [ObservableProperty] public partial decimal Quantity { get; set; }
    [ObservableProperty] public partial decimal UnitPrice { get; set; }
    /// <summary>Optional line date, stored unformatted; rendered MMM-dd at composition time only.</summary>
    [ObservableProperty] public partial DateOnly? Date { get; set; }
    /// <summary>Optional reference number, e.g. a commission sheet row reference.</summary>
    [ObservableProperty] public partial string Ref { get; set; } = "";
    /// <summary>Outline level: 0 = main line, deeper = child of the preceding shallower line. Children roll into their summary line.</summary>
    [ObservableProperty] public partial int Level { get; set; }
    /// <summary>Kind of line: priced normal line, note or subtotal. Notes and subtotals never add to the subtotal.</summary>
    [ObservableProperty] public partial LineKind Kind { get; set; }
    /// <summary>Derived: this line is followed by a deeper line, making it a summary line. Not persisted; set by InvoiceLineHierarchy.Apply.</summary>
    [ObservableProperty] public partial bool IsSummary { get; set; }
    /// <summary>Derived: rolled-up amount for summary lines and running total for subtotal lines; null otherwise. Wins over qty × price.</summary>
    [ObservableProperty] public partial decimal? ComputedTotal { get; set; }
    /// <summary>Derived display values for summary rows (rolled-up qty and blended price); plain lines show their raw values.</summary>
    [ObservableProperty] public partial decimal DisplayQuantity { get; set; }
    [ObservableProperty] public partial decimal DisplayUnitPrice { get; set; }
    public decimal Total => Quantity * UnitPrice;
    /// <summary>Total used for display and exports: the rolled-up amount on summary lines, qty × price otherwise.</summary>
    public decimal DisplayTotal => ComputedTotal ?? Total;
    /// <summary>Composed line text for reports and exports: "Oct-30 – 4084 Swiss Connection".
    /// Empty parts are omitted; with neither date nor reference this is the description alone.</summary>
    public string DisplayText
    {
        get
        {
            var head = Date is { } date ? date.ToString("MMM-dd", CultureInfo.InvariantCulture) : "";
            if (head.Length > 0 && (Ref.Length > 0 || Description.Length > 0)) head += " – ";
            if (Ref.Length > 0 && Description.Length > 0) head += Ref + " " + Description;
            else head += Ref + Description;
            return head;
        }
    }
    /// <summary>Leading indent for the editor row, by outline level.</summary>
    public double IndentWidth => IndentFor(Level);

    /// <summary>Left indent of an editor row or drop indicator at <paramref name="level"/>.</summary>
    public static double IndentFor(int level) => 12 + level * 16;

    /// <summary>Level-0 lines are already top-level: no promote (←) button.</summary>
    public bool CanPromote => Level > 0;

    /// <summary>True when this line's whole group (summary + children) gets the zebra shade.</summary>
    [ObservableProperty] public partial bool IsShaded { get; set; }

    /// <summary>Editor visibility flags, all set by InvoiceLineHierarchy.Apply: notes and subtotals hide the amount boxes.</summary>
    [ObservableProperty] public partial bool IsQtyEditable { get; set; }
    [ObservableProperty] public partial bool IsQtyDisplay { get; set; }
    [ObservableProperty] public partial bool IsRateVisible { get; set; }
    [ObservableProperty] public partial bool IsSubtotal { get; set; }
    /// <summary>Editor flag: the row-total column is shown for top-level normal lines only — notes and detail lines carry no amount of their own.</summary>
    [ObservableProperty] public partial bool IsTotalVisible { get; set; }
    /// <summary>Editor flag: the drop indicator is shown at this row's top edge during a line drag.</summary>
    [ObservableProperty] public partial bool IsDropBefore { get; set; }
    /// <summary>Editor flag: the drop indicator is shown at this row's bottom edge (drop past the last line).</summary>
    [ObservableProperty] public partial bool IsDropAfter { get; set; }
    /// <summary>Editor value: left indent of the drop indicator, previewing the level a dragged line would land at.</summary>
    [ObservableProperty] public partial double DropPreviewIndent { get; set; }

    partial void OnLevelChanged(int value)
    {
        OnPropertyChanged(nameof(IndentWidth));
        OnPropertyChanged(nameof(CanPromote));
    }

    // DisplayText composes the three; without these notifications the exported text never re-renders on edit.
    partial void OnDateChanged(DateOnly? value) => OnPropertyChanged(nameof(DisplayText));
    partial void OnRefChanged(string value) => OnPropertyChanged(nameof(DisplayText));

    // DisplayTotal is computed from these three; without these notifications the row total never re-renders on edit.
    partial void OnQuantityChanged(decimal value) => OnPropertyChanged(nameof(DisplayTotal));
    partial void OnUnitPriceChanged(decimal value) => OnPropertyChanged(nameof(DisplayTotal));
    partial void OnComputedTotalChanged(decimal? value) => OnPropertyChanged(nameof(DisplayTotal));
}

public sealed class AppSettings
{
    /// <summary>Selectable invoice PDF themes; the first is the default for fresh databases.</summary>
    public static readonly string[] InvoiceThemes =
        ["Classic Minimal", "Modern Accent", "Elegant Boutique", "Bold Statement", "Compact Pro"];

    /// <summary>Application UI themes; "System" follows the OS setting.</summary>
    public static readonly string[] AppThemes = ["Light", "Dark", "System"];

    public int NextInvoiceNumber { get; set; } = 1;
    public string SolidtimeHost { get; set; } = "";
    public int SolidtimePort { get; set; } = 5432;
    public string SolidtimeDatabase { get; set; } = "";
    public string SolidtimeUser { get; set; } = "";
    public string SolidtimePassword { get; set; } = "";
    public string SolidtimeScript { get; set; } = "";
    /// <summary>solidtime access route: "db" (direct PostgreSQL) or "api".</summary>
    public string SolidtimeConnectionType { get; set; } = "db";
    public string SolidtimeApiEndpoint { get; set; } = "";
    /// <summary>API authentication: "token" (personal access token) or "oauth".</summary>
    public string SolidtimeAuthMode { get; set; } = "token";
    public string SolidtimeApiToken { get; set; } = "";
    public string SolidtimeOAuthClientId { get; set; } = "";
    public string SolidtimeOAuthAccessToken { get; set; } = "";
    public string SolidtimeOAuthRefreshToken { get; set; } = "";
    public DateTimeOffset SolidtimeOAuthExpiresAt { get; set; }
    public string SolidtimeApiOrganizationId { get; set; } = "";
    public string InvoiceTheme { get; set; } = InvoiceThemes[0];
    public string AppTheme { get; set; } = "System";
}
