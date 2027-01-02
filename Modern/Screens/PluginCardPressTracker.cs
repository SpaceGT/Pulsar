using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Pulsar.Modern.Screens;

// Opening another screen on press can prevent a card from receiving the release.
internal sealed class PluginCardPressTracker
{
    private readonly Control _screen;
    private Control _pressedCard;
    private TopLevel _pressedRoot;

    public PluginCardPressTracker(Control screen)
    {
        _screen = screen;
        _screen.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, true);
        _screen.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, true);
        _screen.AttachedToVisualTree += (_, _) => Clear();
        _screen.DetachedFromVisualTree += (_, _) => Clear();
        _screen.PropertyChanged += (_, change) =>
        {
            if (change.Property == Visual.IsVisibleProperty)
                Clear();
        };
    }

    private void OnPressed(object sender, PointerPressedEventArgs e)
    {
        for (
            var current = e.Source as Visual;
            current != null && current != _screen;
            current = current.GetVisualParent()
        )
        {
            if (current is Border card && card.Classes.Contains("PluginCard"))
            {
                Clear();
                _pressedCard = card.GetVisualDescendants()
                    .OfType<Control>()
                    .FirstOrDefault(c => c.Classes.Contains("ConfigCardBorder"));
                _pressedRoot = TopLevel.GetTopLevel(_screen);
                _pressedRoot?.AddHandler(
                    InputElement.PointerReleasedEvent,
                    OnReleased,
                    RoutingStrategies.Tunnel,
                    true
                );
                return;
            }
        }
    }

    private void OnReleased(object sender, PointerReleasedEventArgs e) => Clear();

    private void OnMoved(object sender, PointerEventArgs e)
    {
        if (_pressedCard == null)
            return;

        var properties = e.GetCurrentPoint(_screen).Properties;
        if (
            !properties.IsLeftButtonPressed
            && !properties.IsRightButtonPressed
            && !properties.IsMiddleButtonPressed
        )
            Clear();
    }

    private void Clear()
    {
        if (_pressedCard != null)
            ((IPseudoClasses)_pressedCard.Classes).Remove(":pressed");

        _pressedRoot?.RemoveHandler(InputElement.PointerReleasedEvent, OnReleased);
        _pressedCard = null;
        _pressedRoot = null;
    }
}
