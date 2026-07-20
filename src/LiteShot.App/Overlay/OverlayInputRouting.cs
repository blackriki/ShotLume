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

    public static bool IsUiInput(
        DependencyObject source,
        params DependencyObject?[] inputSurfaces)
    {
        return inputSurfaces.Any(surface =>
            surface is not null && IsWithin(surface, source));
    }

    public static bool TryHandleUiInput(
        RoutedEventArgs eventArgs,
        DependencyObject source,
        params DependencyObject?[] inputSurfaces)
    {
        if (!IsUiInput(source, inputSurfaces))
        {
            return false;
        }

        eventArgs.Handled = true;
        return true;
    }
}
