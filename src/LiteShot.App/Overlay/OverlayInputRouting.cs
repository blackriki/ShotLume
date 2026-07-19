using System.Windows;
using System.Windows.Media;

namespace LiteShot.App.Overlay;

internal static class OverlayInputRouting
{
    public static bool IsWithin(DependencyObject container, DependencyObject source)
    {
        return ReferenceEquals(container, source)
            || container is Visual ancestor
                && source is Visual visual
                && ancestor.IsAncestorOf(visual);
    }
}
