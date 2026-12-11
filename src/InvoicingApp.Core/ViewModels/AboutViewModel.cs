using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;

namespace InvoicingApp.Core.ViewModels;

public partial class AboutViewModel : ObservableObject
{
    public string Version { get; } = GetVersion(Assembly.GetEntryAssembly());

    /// <summary>Informational version without any '+<sha>' suffix; null-safe for odd hosts.</summary>
    public static string GetVersion(Assembly? asm) =>
        asm?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";
}
