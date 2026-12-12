using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using Pulsar.Protocol.Interface;

namespace Pulsar.Interface;

internal partial class PromptWindow : Window
{
    private readonly TaskCompletionSource<PromptResult> completion = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    public Task<PromptResult> Completion => completion.Task;

    public PromptWindow(PromptRequest request)
    {
        InitializeComponent();
        Closed += (_, _) => completion.TrySetResult(PromptResult.Cancel);

        Title = request.Caption;
        CaptionText.Text = request.Caption;
        MessageText.Text = request.Message;
        SetIcon(request.Icon);

        switch (request.Buttons)
        {
            case PromptButtons.YesNoCancel:
                AddButton("Yes", PromptResult.Yes);
                AddButton("No", PromptResult.No, true);
                AddButton("Cancel", PromptResult.Cancel, isCancel: true);
                break;
            case PromptButtons.YesNo:
                AddButton("Yes", PromptResult.Yes);
                AddButton("No", PromptResult.No, true, true);
                break;
            default:
                AddButton("OK", PromptResult.Ok, true, true);
                break;
        }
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

    private void AddButton(string text, PromptResult result, bool isDefault = false, bool isCancel = false)
    {
        Button button = new()
        {
            Content = text,
            IsDefault = isDefault,
            IsCancel = isCancel,
        };
        if (result is PromptResult.Yes or PromptResult.Ok)
            button.Classes.Add("primary");
        button.Click += (_, _) =>
        {
            completion.TrySetResult(result);
            Close();
        };
        ButtonsPanel.Children.Add(button);
    }
}
