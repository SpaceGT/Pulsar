using Avalonia;
using Avalonia.Controls;
using Avalonia.Metadata;

namespace Pulsar.Modern.Screens;

// Header holds the panel's action buttons: 50x50 "HalfTransparent IconButton" buttons in a horizontal StackPanel.
public partial class GamePanel : UserControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<GamePanel, string>(nameof(Title));
    public static readonly StyledProperty<object> HeaderProperty = AvaloniaProperty.Register<GamePanel, object>(nameof(Header));
    public static readonly StyledProperty<object> BodyProperty = AvaloniaProperty.Register<GamePanel, object>(nameof(Body));

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    [Content]
    public object Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    public GamePanel()
    {
        InitializeComponent();
    }
}
