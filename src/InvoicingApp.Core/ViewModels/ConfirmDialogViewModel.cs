using CommunityToolkit.Mvvm.ComponentModel;

namespace InvoicingApp.Core.ViewModels;

public enum ConfirmKind
{
    /// <summary>Yes / No; closing the dialog counts as No.</summary>
    Confirm,
    /// <summary>Save / Discard / Cancel; closing the dialog counts as Cancel.</summary>
    SaveDiscardCancel,
}

public enum ConfirmResult
{
    Confirmed,
    Discarded,
    Cancelled,
}

/// <summary>Message + variant for the shared confirmation dialog. Confirm maps
/// Yes/No to Confirmed/Cancelled; SaveDiscardCancel keeps all three results.</summary>
public partial class ConfirmDialogViewModel(string message, ConfirmKind kind) : ObservableObject
{
    public string Message { get; } = message;
    public ConfirmKind Kind { get; } = kind;
    public bool IsConfirm => Kind == ConfirmKind.Confirm;
    public bool IsSaveDiscardCancel => Kind == ConfirmKind.SaveDiscardCancel;
}
