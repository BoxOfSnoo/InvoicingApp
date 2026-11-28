using System;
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
}

/// <summary>One tax applied to an invoice. On finalized invoices this is the snapshot taken at finalization;
/// Amount is filled by the calculator from Rate × subtotal.</summary>
public sealed class InvoiceTax
{
    public string Name { get; set; } = "";
    public decimal Rate { get; set; }
    public string Registration { get; set; } = "";
    public decimal Amount { get; set; }
}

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
}

public enum InvoiceStatus { Draft, Finalized, Paid }

public sealed class Invoice
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public string Notes { get; set; } = "";
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    /// <summary>Assigned at finalization, e.g. Invoice00042. Null while draft.</summary>
    public string? Number { get; set; }
    public DateOnly? PaymentDate { get; set; }
    /// <summary>Per-tax snapshot taken at finalization (name, rate, registration). Empty while draft.</summary>
    public List<InvoiceTax> Taxes { get; set; } = [];
    public List<InvoiceLine> Lines { get; set; } = [];
}

/// <summary>Observable so the invoice UI can recompute totals on every edit.</summary>
public partial class InvoiceLine : ObservableObject
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private decimal _quantity;
    [ObservableProperty] private decimal _unitPrice;
    /// <summary>Outline level: 0 = main line, deeper = child of the preceding shallower line. Children roll into their summary line.</summary>
    [ObservableProperty] private int _level;
    /// <summary>Derived: this line is followed by a deeper line, making it a summary line. Not persisted; set by InvoiceLineHierarchy.Apply.</summary>
    [ObservableProperty] private bool _isSummary;
    /// <summary>Derived: rolled-up amount for summary lines (exact sum of children); null otherwise. Wins over qty × price.</summary>
    [ObservableProperty] private decimal? _computedTotal;
    /// <summary>Derived display values for summary rows (rolled-up qty and blended price); plain lines show their raw values.</summary>
    [ObservableProperty] private decimal _displayQuantity;
    [ObservableProperty] private decimal _displayUnitPrice;
    public decimal Total => Quantity * UnitPrice;
    /// <summary>Total used for display and exports: the rolled-up amount on summary lines, qty × price otherwise.</summary>
    public decimal DisplayTotal => ComputedTotal ?? Total;
    /// <summary>Leading indent for the editor row, by outline level.</summary>
    public double IndentWidth => 12 + Level * 16;
}

public sealed class AppSettings
{
    /// <summary>Selectable invoice PDF themes; the first is the default for fresh databases.</summary>
    public static readonly string[] InvoiceThemes =
        ["Classic Minimal", "Modern Accent", "Elegant Boutique", "Bold Statement", "Compact Pro"];

    public int NextInvoiceNumber { get; set; } = 1;
    public string SolidtimeHost { get; set; } = "";
    public int SolidtimePort { get; set; } = 5432;
    public string SolidtimeDatabase { get; set; } = "";
    public string SolidtimeUser { get; set; } = "";
    public string SolidtimePassword { get; set; } = "";
    public string SolidtimeScript { get; set; } = "";
    public string InvoiceTheme { get; set; } = InvoiceThemes[0];
}
