using System.Collections.Generic;

namespace InvoicingApp.Core;

/// <summary>Pure geometry for restoring window placement: a saved rect is restorable
/// when it is visible on at least one current monitor working area.</summary>
public static class WindowPlacement
{
    public static bool IsOnScreen(
        double x, double y, double width, double height,
        IReadOnlyList<(double Left, double Top, double Width, double Height)> workingAreas)
    {
        foreach (var area in workingAreas)
        {
            // Touching edges counts: a window flush with an edge is visible.
            var visible = x < area.Left + area.Width && x + width > area.Left &&
                          y < area.Top + area.Height && y + height > area.Top;
            if (visible)
                return true;
        }
        return false;
    }
}
