using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace InvoicingApp;

// Maps InvoicingApp.Core.ViewModels.*ViewModel to InvoicingApp.Views.*View.
public class ViewLocator : IDataTemplate
{
    public Control Build(object? param)
    {
        if (param is null)
            return new TextBlock();

        var viewName = param.GetType().FullName!
            .Replace("InvoicingApp.Core.ViewModels.", "InvoicingApp.Views.")
            .Replace("ViewModel", "View", StringComparison.Ordinal);
        var type = Type.GetType(viewName);
        if (type is null || !typeof(Control).IsAssignableFrom(type))
            return new TextBlock { Text = viewName }; // placeholder until the view exists

        return (Control)Activator.CreateInstance(type)!;
    }

    public bool Match(object? data) => data is not null && data.GetType().Name.EndsWith("ViewModel", StringComparison.Ordinal);
}
