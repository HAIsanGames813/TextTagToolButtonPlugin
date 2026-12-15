using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Resources.Icons;

namespace TextTagToolButtonPlugin;

internal static partial class RichTextEditorTagToolbar
{
    private const string ToolbarTag = "TextTagToolButtonPlugin_TagToolBar";

    [GeneratedRegex(@"\\?<(?:#[^<>]*|s[^<>]*|p[^<>]*|r[^<>]*|w[^<>]*|c[^<>]*|l[^<>]*|@[^<>]*)>", RegexOptions.IgnoreCase)]
    private static partial Regex ControlTagRegex();

    public static void Attach(RichTextEditor editor)
    {
        editor.ApplyTemplate();

        if (editor.Template?.FindName("PARTS_ToolBarTray", editor) is not ToolBarTray toolBarTray)
        {
            return;
        }

        if (toolBarTray.ToolBars.Any(tb => tb.Tag as string == ToolbarTag))
        {
            return;
        }

        var textBox = editor.Template.FindName("PARTS_TextBox", editor) as TextBox;
        var richTextBox = editor.Template.FindName("PARTS_RichTextBox", editor) as RichTextBox;
        if (textBox == null && richTextBox == null)
        {
            return;
        }

        var toolBar = new ToolBar
        {
            Tag = ToolbarTag,
            Band = 1,
            BandIndex = 0,
            Background = Brushes.Transparent,
        };
        ToolBarTray.SetIsLocked(toolBar, false);

        toolBar.Items.Add(CreateIconButton(GeometryKeys.AxisArrow, "位置 (<pX,Y> / <ppX,Y>)", () => OnPositionClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.FormatSize, "サイズ・拡大率 (<s...>)", () => OnScaleClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.FormatColorText, "文字色・装飾色 (<#...>)", () => OnColorClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.FormatFont, "フォント・装飾スタイル (<@...>)", () => OnDecorationClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.SubtitlesOutline, "ルビ・読み仮名 (<rb親文字,ルビ>)", () => OnRubyClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(new Separator());
        toolBar.Items.Add(CreateIconButton(GeometryKeys.RotateRight, "回転 (<rot角度>)", () => OnRotationClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.FormatLetterSpacing, "字間 (<ls間隔>)", () => OnLetterSpacingClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(new Separator());
        toolBar.Items.Add(CreateIconButton(GeometryKeys.Speedometer, "表示速度 (<r速度>)", () => OnDisplaySpeedClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.TimerOutline, "待機 (<w時間>)", () => OnWaitClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(CreateIconButton(GeometryKeys.Broom, "クリア (<c時間>)", () => OnClearTagClick(editor, textBox, richTextBox)));
        toolBar.Items.Add(new Separator());
        toolBar.Items.Add(CreateIconButton(GeometryKeys.TagOffOutline, "選択範囲の制御タグを除去", () => StripTagsFromSelection(textBox, richTextBox)));

        toolBarTray.ToolBars.Add(toolBar);
    }

    private static Button CreateIconButton(string geometryKey, string toolTip, Action onClick)
    {
        var button = new Button
        {
            ToolTip = toolTip,
            Focusable = false,
            Padding = new Thickness(4),
            Margin = new Thickness(1, 0, 1, 0),
            MinWidth = 24,
            MinHeight = 24,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };

        if (Application.Current?.TryFindResource(geometryKey) is Geometry geometry)
        {
            var path = new Path
            {
                Data = geometry,
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform,
            };
            path.SetBinding(Shape.FillProperty, new Binding(nameof(Control.Foreground))
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1)
            });
            button.Content = path;
        }
        else
        {
            button.Content = toolTip.Split(' ')[0];
        }

        button.Click += (_, _) => onClick();
        return button;
    }

    private static void OnPositionClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new PositionTagDialog(Window.GetWindow(editor));
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnScaleClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new ScaleTagDialog(Window.GetWindow(editor));
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnColorClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var state = ResolveCurrentState(editor, ctx);
        var dialog = new ColorTagDialog(Window.GetWindow(editor), state.FgColor, state.DecoColor, state.Style);
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnDecorationClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var state = ResolveCurrentState(editor, ctx);
        var dialog = new DecorationTagDialog(
            Window.GetWindow(editor),
            state.Font,
            state.Style,
            state.IsBold,
            state.IsItalic,
            state.IsUnderline,
            state.IsStrikethrough);
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnRubyClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var state = ResolveCurrentState(editor, ctx);
        var dialog = new RubyTagDialog(Window.GetWindow(editor), ctx.SelectedText, state.Font, state.FgColor, state.DecoColor);
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.ResultTag))
        {
            ReplaceSelection(ctx, dialog.ResultTag);
        }
    }

    private static void OnRotationClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new SliderTagDialog(
            Window.GetWindow(editor),
            title: "回転タグ (<rot>)",
            label: "回転角度",
            defaultValue: 15,
            defaultMin: -180,
            defaultMax: 180,
            min: -100000,
            max: 100000,
            stringFormat: "F1",
            delta: 0.1,
            unit: "°",
            prefix: "rot",
            resetTag: "<rot>",
            supportRelative: true);
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnLetterSpacingClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new SliderTagDialog(
            Window.GetWindow(editor),
            title: "字間タグ (<ls>)",
            label: "字間",
            defaultValue: 10,
            defaultMin: -100,
            defaultMax: 100,
            min: -100000,
            max: 100000,
            stringFormat: "F1",
            delta: 0.1,
            unit: "px",
            prefix: "ls",
            resetTag: "<ls>",
            supportRelative: true);
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnDisplaySpeedClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new DisplaySpeedTagDialog(Window.GetWindow(editor));
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.OpenTag))
        {
            ApplyWrappedTag(ctx, dialog.OpenTag, dialog.CloseTag, dialog.WrapSelection);
        }
    }

    private static void OnWaitClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new WaitTagDialog(Window.GetWindow(editor));
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.ResultTag))
        {
            ReplaceSelection(ctx, dialog.ResultTag);
        }
    }

    private static void OnClearTagClick(RichTextEditor editor, TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        var dialog = new ClearTagDialog(Window.GetWindow(editor));
        if (dialog.ShowDialog() == true && !string.IsNullOrEmpty(dialog.ResultTag))
        {
            ReplaceSelection(ctx, dialog.ResultTag);
        }
    }

    private static void StripTagsFromSelection(TextBox? textBox, RichTextBox? richTextBox)
    {
        var ctx = CaptureSelection(textBox, richTextBox);
        if (string.IsNullOrEmpty(ctx.SelectedText))
        {
            return;
        }
        var stripped = ControlTagRegex().Replace(ctx.SelectedText, string.Empty);
        ReplaceSelection(ctx, stripped);
    }

    private sealed class CurrentEditorState
    {
        public Color FgColor { get; set; } = Colors.White;
        public Color DecoColor { get; set; } = Colors.Black;
        public string? Font { get; set; }
        public TextStyleOption Style { get; set; } = TextStyleOption.Unchanged;
        public bool IsBold { get; set; }
        public bool IsItalic { get; set; }
        public bool IsUnderline { get; set; }
        public bool IsStrikethrough { get; set; }
    }

    private static readonly MethodInfo? CachedParseMethod = FindControlTagParseMethod();
    private static readonly PropertyInfo? DecoColorProp = typeof(YukkuriMovieMaker.Commons.TextDecoration).GetProperty("DecorationColor");
    private static readonly PropertyInfo? StyleTypeProp = typeof(YukkuriMovieMaker.Commons.TextDecoration).GetProperty("StyleType");

    private static MethodInfo? FindControlTagParseMethod()
    {
        var parserType = typeof(RichTextEditor).Assembly.GetType("YukkuriMovieMaker.Commons.ControlTagParser");
        return parserType?
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.Name == "Parse" && m.GetParameters().Length >= 2)
            .OrderByDescending(m => m.GetParameters().Length)
            .FirstOrDefault();
    }

    private static CurrentEditorState ResolveCurrentState(RichTextEditor editor, SelectionContext ctx)
    {
        var state = new CurrentEditorState
        {
            FgColor = editor.FontColor,
            Font = editor.TextFont?.Source,
        };

        string? fullText = ctx.IsRichTextBox ? editor.Text : ctx.TextBox?.Text ?? editor.Text;
        int offset = ctx.IsRichTextBox ? 0 : ctx.Start;
        if (!string.IsNullOrEmpty(fullText) && offset > 0 && CachedParseMethod != null)
        {
            try
            {
                int clamped = Math.Min(offset, fullText.Length);
                var parameters = CachedParseMethod.GetParameters();
                var args = new object?[parameters.Length];
                args[0] = fullText[..clamped] + "x";
                args[1] = ImmutableList<YukkuriMovieMaker.Commons.TextDecoration>.Empty;
                for (int i = 2; i < parameters.Length; i++)
                {
                    var p = parameters[i];
                    if (p.ParameterType == typeof(double))
                    {
                        args[i] = i == 2 ? 34.0 : (p.HasDefaultValue ? p.DefaultValue : 0.0);
                    }
                    else if (p.ParameterType == typeof(string))
                    {
                        args[i] = state.Font ?? string.Empty;
                    }
                    else if (p.HasDefaultValue)
                    {
                        args[i] = p.DefaultValue;
                    }
                    else if (p.ParameterType.IsValueType)
                    {
                        args[i] = Activator.CreateInstance(p.ParameterType);
                    }
                }

                if (CachedParseMethod.Invoke(null, args) is ITuple result &&
                    result.Length >= 2 &&
                    result[0] is string cleanText &&
                    result[1] is ImmutableList<YukkuriMovieMaker.Commons.TextDecoration> decorations &&
                    cleanText.Length > 0)
                {
                    int targetIndex = cleanText.Length - 1;
                    var active = decorations.LastOrDefault(d => d.Start <= targetIndex && targetIndex < d.Start + d.Length);
                    if (active != null)
                    {
                        if (active.Foreground.HasValue) state.FgColor = active.Foreground.Value;
                        if (DecoColorProp?.GetValue(active) is Color decoColor) state.DecoColor = decoColor;
                        if (!string.IsNullOrEmpty(active.Font)) state.Font = active.Font;
                        if (StyleTypeProp?.GetValue(active) is int styleType && styleType is >= 0 and <= 6)
                        {
                            state.Style = (TextStyleOption)styleType;
                        }
                        state.IsBold = active.IsBold;
                        state.IsItalic = active.IsItalic;
                        state.IsUnderline = active.IsUnderline;
                        state.IsStrikethrough = active.IsStrikethrough;
                    }
                }
            }
            catch
            {
                // バージョン差異等による解析失敗時はベースのフォント・色のみ使用
            }
        }

        return state;
    }

    private sealed class SelectionContext
    {
        public TextBox? TextBox { get; init; }
        public RichTextBox? RichTextBox { get; init; }
        public bool IsRichTextBox { get; init; }
        public int Start { get; init; }
        public int Length { get; init; }
        public string SelectedText { get; init; } = string.Empty;
    }

    private static SelectionContext CaptureSelection(TextBox? textBox, RichTextBox? richTextBox)
    {
        if (richTextBox != null && richTextBox.Visibility == Visibility.Visible)
        {
            return new SelectionContext
            {
                RichTextBox = richTextBox,
                IsRichTextBox = true,
                SelectedText = richTextBox.Selection.Text
            };
        }

        if (textBox != null)
        {
            return new SelectionContext
            {
                TextBox = textBox,
                IsRichTextBox = false,
                Start = textBox.SelectionStart,
                Length = textBox.SelectionLength,
                SelectedText = textBox.SelectedText
            };
        }

        return new SelectionContext();
    }

    private static void ApplyWrappedTag(SelectionContext ctx, string openTag, string closeTag, bool wrapSelection)
    {
        if (!string.IsNullOrEmpty(ctx.SelectedText))
        {
            var text = wrapSelection && !string.IsNullOrEmpty(closeTag)
                ? $"{openTag}{ctx.SelectedText}{closeTag}"
                : $"{openTag}{ctx.SelectedText}";
            ReplaceSelection(ctx, text);
        }
        else
        {
            var text = wrapSelection && !string.IsNullOrEmpty(closeTag)
                ? $"{openTag}{closeTag}"
                : openTag;
            int caretOffsetInside = (wrapSelection && !string.IsNullOrEmpty(closeTag)) ? openTag.Length : text.Length;
            ReplaceSelection(ctx, text, caretOffsetInside);
        }
    }

    private static void ReplaceSelection(SelectionContext ctx, string replacement, int? caretOffsetFromStart = null)
    {
        if (ctx.IsRichTextBox && ctx.RichTextBox != null)
        {
            var rtb = ctx.RichTextBox;
            rtb.Focus();
            rtb.Selection.Text = replacement;
            return;
        }

        if (ctx.TextBox != null)
        {
            var tb = ctx.TextBox;
            tb.Focus();
            tb.Select(ctx.Start, ctx.Length);
            tb.SelectedText = replacement;
            if (caretOffsetFromStart.HasValue)
            {
                tb.Select(ctx.Start + caretOffsetFromStart.Value, 0);
            }
            else
            {
                tb.Select(ctx.Start + replacement.Length, 0);
            }
        }
    }
}
