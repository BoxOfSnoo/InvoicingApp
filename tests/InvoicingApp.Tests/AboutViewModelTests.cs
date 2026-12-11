using System.Reflection;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp.Tests;

public class AboutViewModelTests
{
    [Fact]
    public void GetVersion_AppAssembly_ReturnsProjectVersion() =>
        Assert.Equal("0.5.1", AboutViewModel.GetVersion(typeof(InvoicingApp.App).Assembly));

    [Fact]
    public void GetVersion_NullAssembly_ReturnsQuestionMark() =>
        Assert.Equal("?", AboutViewModel.GetVersion(null));

    [Fact]
    public void NavItems_AboutIsLast()
    {
        var mw = new MainWindowViewModel(null!, null!, null!, null!, new AboutViewModel());
        Assert.Equal("About", mw.NavItems[^1].Title);
    }
}
