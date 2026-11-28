using System.Runtime.CompilerServices;
using QuestPDF.Infrastructure;

namespace InvoicingApp;

internal static class QuestPdfLicense
{
    // Module initializer: license is set as soon as the app assembly loads,
    // so every PDF writer (invoice or report) is covered.
    [ModuleInitializer]
    internal static void Configure() => QuestPDF.Settings.License = LicenseType.Community;
}
