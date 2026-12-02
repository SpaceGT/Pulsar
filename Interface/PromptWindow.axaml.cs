using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Pulsar.Protocol.Interface;

namespace Pulsar.Interface;

internal partial class PromptWindow : Window
{
    private readonly TaskCompletionSource<PromptResult> completion = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    private Gamepad gamepad;

    public Task<PromptResult> Completion => completion.Task;

    public PromptWindow(PromptRequest request)
    {
        InitializeComponent();
        Opened += (_, _) =>
        {
            // Show the highlight from the start, so A and Enter visibly pick the default.
            Buttons.First(button => button.IsDefault).Focus(NavigationMethod.Directional);
            gamepad = new Gamepad(OnGamepad);
        };
        Closed += (_, _) =>
        {
            gamepad?.Dispose();
            completion.TrySetResult(PromptResult.Cancel);
        };
        KeyDown += OnKeyDown;

        Title = request.Caption;
        MessageText.Text = request.Message;
        SetIcon(request.Icon);

        switch (request.Buttons)
        {
            case PromptButtons.YesNoCancel:
                AddButton("Yes", PromptResult.Yes);
                AddButton("No", PromptResult.No, true);
                AddButton("Cancel", PromptResult.Cancel);
                break;
            case PromptButtons.YesNo:
                AddButton("Yes", PromptResult.Yes);
                AddButton("No", PromptResult.No, true);
                break;
            default:
                AddButton("OK", PromptResult.Ok, true);
                break;
        }

        // The last button (Cancel, No or OK) is the one B and Escape pick.
        Buttons.Last().IsCancel = true;
    }

    private Button[] Buttons => ButtonsPanel.Children.OfType<Button>().ToArray();

    private void OnGamepad(GamepadButton button)
    {
        switch (button)
        {
            case GamepadButton.A:
                Choose(Buttons.FirstOrDefault(b => b.IsFocused) ?? Buttons.First(b => b.IsDefault));
                break;
            case GamepadButton.B:
                Choose(Buttons.First(b => b.IsCancel));
                break;
            case GamepadButton.Left:
                MoveFocus(-1);
                break;
            case GamepadButton.Right:
                MoveFocus(1);
                break;
        }
    }

    // Avalonia's own arrow key handling doesn't move between these buttons, and
    // Steam Input's desktop layout turns the d-pad into arrow keys.
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right)
        {
            MoveFocus(e.Key == Key.Left ? -1 : 1);
            e.Handled = true;
        }
    }

    private void MoveFocus(int step)
    {
        Button[] buttons = Buttons;
        int focused = Array.FindIndex(buttons, b => b.IsFocused);
        if (focused < 0)
            focused = Array.FindIndex(buttons, b => b.IsDefault);
        int next = Math.Max(0, Math.Min(buttons.Length - 1, focused + step));
        buttons[next].Focus(NavigationMethod.Directional);
    }

    private void Choose(Button button)
    {
        completion.TrySetResult((PromptResult)button.Tag);
        Close();
    }

    private void SetIcon(PromptIcon icon)
    {
        switch (icon)
        {
            case PromptIcon.Error:
                IconText.Text = "X";
                IconPanel.Background = Brushes.Firebrick;
                break;
            case PromptIcon.Warning:
                IconText.Text = "!";
                IconPanel.Background = Brushes.DarkOrange;
                break;
            case PromptIcon.Question:
                IconText.Text = "?";
                IconPanel.Background = Brushes.DodgerBlue;
                break;
            case PromptIcon.Information:
                IconText.Text = "i";
                IconPanel.Background = Brushes.DodgerBlue;
                break;
            default:
                IconPanel.IsVisible = false;
                break;
        }
    }

    private void AddButton(string text, PromptResult result, bool isDefault = false)
    {
        Button button = new()
        {
            Content = text,
            MinWidth = 90,
            IsDefault = isDefault,
            Tag = result,
        };
        button.Click += (_, _) => Choose(button);
        ButtonsPanel.Children.Add(button);
    }
}
