using Avalonia;
using Avalonia.Controls;
using Avalonia.Metadata;

namespace Pulsar.Modern.Screens;

// Shared box for dialog-style screens. Footer holds the buttons: a horizontal StackPanel of 210 px "Menu" buttons.
public partial class DialogFrame : UserControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<DialogFrame, string>(nameof(Title));
    public static readonly StyledProperty<object> BodyProperty = AvaloniaProperty.Register<DialogFrame, object>(nameof(Body));
    public static readonly StyledProperty<object> FooterProperty = AvaloniaProperty.Register<DialogFrame, object>(nameof(Footer));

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

    public object Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
    }

    public DialogFrame()
    {
        InitializeComponent();
    }
}
