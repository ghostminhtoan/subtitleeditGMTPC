using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;

namespace Nikse.SubtitleEdit.Features.Video.TextToSpeech;

/// <summary>
/// Text to speech, in the editor look (see <see cref="EditorChrome"/>): wraps <see cref="TextToSpeechControl"/>.
/// </summary>
public class TextToSpeechWindow : Window
{
    private readonly TextToSpeechViewModel _vm;
    private readonly TextToSpeechControl _control;

    public TextToSpeechWindow(TextToSpeechViewModel vm)
    {
        UiUtil.InitializeWindow(this, GetType().Name);
        Title = UiUtil.MakeWindowTitle(Se.Language.Video.TextToSpeech.Title);
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        EditorChrome.ApplyWindow(this, EditorWindowStyles.TextFieldsBare | EditorWindowStyles.MuteDisabledPrimary);

        _vm = vm;
        vm.Window = this;
        DataContext = vm;

        _control = new TextToSpeechControl(vm, this, isEmbedded: false);
        vm.RefreshDownloadDots = _control.RefreshDownloadDots;
        Content = _control;

        UiUtil.FocusOnFirstActivation(this, () => { _control.FocusFirstInput(); });
    }

    public void RefreshDownloadDots() => _control.RefreshDownloadDots();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _vm.OnKeyDown(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        _vm.OnClosing(e);
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        _vm.OnLoaded(e);
    }
}

// Wraps a child whose width should not influence the parent's measure. We use this for the
// progress text + bar at the bottom of the TTS window, and for the context (lines / video) in
// its button bar.
internal sealed class WidthIgnoringPanel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        var height = 0d;
        foreach (var child in Children)
        {
            child.Measure(availableSize);
            if (child.DesiredSize.Height > height)
            {
                height = child.DesiredSize.Height;
            }
        }
        return new Size(0, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
        {
            child.Arrange(new Rect(finalSize));
        }
        return finalSize;
    }
}
