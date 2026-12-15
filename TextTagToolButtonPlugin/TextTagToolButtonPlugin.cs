using System.Windows;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Plugin;

namespace TextTagToolButtonPlugin;

/// <summary>
/// YMM4のRichTextEditorツールバーに文字制御タグ挿入ボタンを追加するプラグイン。
/// Harmonyを使用せず、WPFのクラスハンドラ（グローバルフック）でRichTextEditorのLoadedイベントを捕捉する。
/// </summary>
public class TextTagToolButtonPlugin : IPlugin
{
    private static bool _isHookRegistered;
    private static readonly object _hookLock = new();

    public string Name => "文字制御タグツールバープラグイン";

    public TextTagToolButtonPlugin()
    {
        EnsureHookRegistered();
    }

    private static void EnsureHookRegistered()
    {
        lock (_hookLock)
        {
            if (_isHookRegistered)
            {
                return;
            }
            _isHookRegistered = true;

            EventManager.RegisterClassHandler(
                typeof(RichTextEditor),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnRichTextEditorLoaded),
                handledEventsToo: true);
        }
    }

    private static void OnRichTextEditorLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is RichTextEditor editor)
        {
            RichTextEditorTagToolbar.Attach(editor);
        }
    }
}
