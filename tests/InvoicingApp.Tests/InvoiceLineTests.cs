using System;
using InvoicingApp.Core;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceLineTests
{
    [Fact]
    public void DisplayText_WithDateAndRef_ComposesAllParts()
    {
        var line = new InvoiceLine
        {
            Date = new DateOnly(2026, 10, 30),
            Ref = "4084",
            Description = "Swiss Connection",
        };

        Assert.Equal("Oct-30 – 4084 Swiss Connection", line.DisplayText);
    }

    [Fact]
    public void DisplayText_DateOnly_RendersMmmDdWithDash()
    {
        var line = new InvoiceLine { Date = new DateOnly(2026, 10, 27), Description = "Endpoint work (01:30)" };

        Assert.Equal("Oct-27 – Endpoint work (01:30)", line.DisplayText);
    }

    [Fact]
    public void DisplayText_RefOnly_NoDashBeforeDescription()
    {
        var line = new InvoiceLine { Ref = "4084", Description = "Swiss Connection" };

        Assert.Equal("4084 Swiss Connection", line.DisplayText);
    }

    [Fact]
    public void DisplayText_NeitherField_RendersDescriptionAlone()
    {
        var line = new InvoiceLine { Description = "Bug fixes and code review" };

        Assert.Equal("Bug fixes and code review", line.DisplayText);
    }

    [Fact]
    public void DisplayText_DateWithoutDescription_EndsWithDateAndRef()
    {
        var line = new InvoiceLine { Date = new DateOnly(2026, 10, 30), Ref = "4084", Description = "" };

        Assert.Equal("Oct-30 – 4084", line.DisplayText);
    }

    [Fact]
    public void RefEdit_RaisesDisplayTextChange()
    {
        var line = new InvoiceLine { Description = "x" };
        var changed = Array.Empty<string>();
        line.PropertyChanged += (_, e) => changed = [.. changed, e.PropertyName ?? ""];

        line.Ref = "4084";
        line.Date = new DateOnly(2026, 10, 30);

        Assert.Contains(nameof(InvoiceLine.DisplayText), changed);
    }
}
