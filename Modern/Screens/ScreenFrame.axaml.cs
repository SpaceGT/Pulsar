using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Metadata;

namespace Pulsar.Modern.Screens;

// Shared chrome for full screens. Body sits on the 1920x1080 canvas, so children use absolute game coordinates.
public partial class ScreenFrame : UserControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<ScreenFrame, string>(nameof(Title));
    public static readonly StyledProperty<object> BodyProperty = AvaloniaProperty.Register<ScreenFrame, object>(nameof(Body));
    public static readonly RoutedEvent<RoutedEventArgs> BackEvent =
        RoutedEvent.Register<ScreenFrame, RoutedEventArgs>(nameof(Back), RoutingStrategies.Bubble);

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    [Content]
    public object Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public event EventHandler<RoutedEventArgs> Back
    {
        add => AddHandler(BackEvent, value);
        remove => RemoveHandler(BackEvent, value);
    }

    public ScreenFrame()
    {
        InitializeComponent();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => RaiseEvent(new RoutedEventArgs(BackEvent));
}
