using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Resources.Localization;

namespace TextTagToolButtonPlugin;

internal enum TextStyleOption
{
    [Display(Name = "変更なし")]
    Unchanged = -1,
    [Display(Name = nameof(Texts.StyleNormalName), Description = nameof(Texts.StyleNormalDesc), ResourceType = typeof(Texts))]
    Normal = 0,
    [Display(Name = nameof(Texts.StyleShadowName), Description = nameof(Texts.StyleShadowDesc), ResourceType = typeof(Texts))]
    Shadow = 1,
    [Display(Name = nameof(Texts.StyleShadowLightName), Description = nameof(Texts.StyleShadowLightDesc), ResourceType = typeof(Texts))]
    ShadowLight = 2,
    [Display(Name = nameof(Texts.StyleBorderName), Description = nameof(Texts.StyleBorderDesc), ResourceType = typeof(Texts))]
    Border = 3,
    [Display(Name = nameof(Texts.StyleBorderLightName), Description = nameof(Texts.StyleBorderLightDesc), ResourceType = typeof(Texts))]
    BorderLight = 4,
    [Display(Name = nameof(Texts.StyleSharpBorderName), Description = nameof(Texts.StyleSharpBorderDesc), ResourceType = typeof(Texts))]
    SharpBorder = 5,
    [Display(Name = nameof(Texts.StyleSharpBorderLightName), Description = nameof(Texts.StyleSharpBorderLightDesc), ResourceType = typeof(Texts))]
    SharpBorderLight = 6,
}

internal abstract class TagDialogBase : Window
{
    private static readonly DependencyPropertyDescriptor ToggleValueDescriptor =
        DependencyPropertyDescriptor.FromProperty(ToggleSlider.ValueProperty, typeof(ToggleSlider));

    protected TagDialogBase(Window? owner, string title, double width = 400)
    {
        Title = title;
        Width = width;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;

        if (Application.Current?.TryFindResource(typeof(Window)) is Style windowStyle)
        {
            Style = windowStyle;
        }
        else if (owner?.Style != null)
        {
            Style = owner.Style;
        }

        if (owner != null)
        {
            Owner = owner;
            if (ReadLocalValue(BackgroundProperty) == DependencyProperty.UnsetValue && Style == null)
            {
                Background = owner.Background;
                Foreground = owner.Foreground;
            }
        }
    }

    protected static StackPanel CreateRootPanel() => new()
    {
        Margin = new Thickness(12),
    };

    protected static TextBoxSlider CreateSlider(
        double defaultValue,
        double defaultMin,
        double defaultMax,
        double min,
        double max,
        string stringFormat,
        double delta,
        string unit)
    {
        return new TextBoxSlider
        {
            Value = defaultValue,
            DefaultValue = defaultValue,
            DefaultMin = defaultMin,
            DefaultMax = defaultMax,
            Min = min,
            Max = max,
            StringFormat = stringFormat,
            Delta = delta,
            Unit = unit,
            IsUnitVisible = !string.IsNullOrEmpty(unit),
            TextBoxWidth = 72,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 24,
        };
    }

    protected static void AddToggleChangedHandler(ToggleSlider toggle, Action<bool> onChanged)
    {
        ToggleValueDescriptor.AddValueChanged(toggle, (_, _) => onChanged(toggle.Value));
    }

    protected static (DockPanel Row, ToggleSlider Toggle, TextBlock Label) CreateToggleRow(
        string text,
        bool defaultValue,
        Action<bool>? onChanged = null,
        Thickness? margin = null)
    {
        var row = new DockPanel
        {
            LastChildFill = true,
            Margin = margin ?? new Thickness(0, 8, 0, 0),
        };
        var toggle = new ToggleSlider
        {
            Value = defaultValue,
            VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(toggle, Dock.Right);

        var label = new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };

        if (onChanged != null)
        {
            AddToggleChangedHandler(toggle, onChanged);
        }

        row.Children.Add(toggle);
        row.Children.Add(label);
        return (row, toggle, label);
    }

    protected static (StackPanel Panel, ToggleSlider Toggle) CreateInlineToggle(
        string text,
        bool defaultValue,
        Action<bool>? onChanged = null)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 4),
        };
        var toggle = new ToggleSlider
        {
            Value = defaultValue,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        };
        var label = new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (onChanged != null)
        {
            AddToggleChangedHandler(toggle, onChanged);
        }
        panel.Children.Add(toggle);
        panel.Children.Add(label);
        return (panel, toggle);
    }

    protected static string FormatNum(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    protected UIElement CreateOkCancelButtons(Action onOk)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0),
        };

        var okButton = new Button
        {
            Content = "適用",
            Width = 76,
            Height = 26,
            IsDefault = true,
            Margin = new Thickness(0, 0, 8, 0),
        };
        okButton.Click += (_, _) =>
        {
            if (ValidateAndApply())
            {
                onOk();
                DialogResult = true;
            }
        };

        var cancelButton = new Button
        {
            Content = "キャンセル",
            Width = 76,
            Height = 26,
            IsCancel = true,
        };

        panel.Children.Add(okButton);
        panel.Children.Add(cancelButton);
        return panel;
    }

    protected virtual bool ValidateAndApply() => true;
}

internal sealed class PositionTagDialog : TagDialogBase
{
    private readonly TextBoxSlider _xSlider;
    private readonly TextBoxSlider _ySlider;
    private readonly ToggleSlider _xRelativeToggle;
    private readonly ToggleSlider _yRelativeToggle;
    private readonly ToggleSlider _proportionalToggle;
    private readonly ToggleSlider _undoOffsetToggle;

    public string OpenTag { get; private set; } = string.Empty;
    public string CloseTag { get; private set; } = string.Empty;
    public bool WrapSelection => _undoOffsetToggle.Value && !string.IsNullOrEmpty(CloseTag);

    public PositionTagDialog(Window? owner) : base(owner, "位置タグ (<p> / <pp>)", 420)
    {
        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var xLabel = new TextBlock { Text = "X", VerticalAlignment = VerticalAlignment.Center };
        _xSlider = CreateSlider(0, -100, 100, -100000, 100000, "F1", 0.1, "px");
        var (xTogglePanel, xToggle) = CreateModeToggle(isRelative: true);
        _xRelativeToggle = xToggle;

        var yLabel = new TextBlock { Text = "Y", VerticalAlignment = VerticalAlignment.Center };
        _ySlider = CreateSlider(0, -100, 100, -100000, 100000, "F1", 0.1, "px");
        var (yTogglePanel, yToggle) = CreateModeToggle(isRelative: true);
        _yRelativeToggle = yToggle;

        Grid.SetRow(xLabel, 0); Grid.SetColumn(xLabel, 0);
        Grid.SetRow(_xSlider, 0); Grid.SetColumn(_xSlider, 1);
        Grid.SetRow(xTogglePanel, 0); Grid.SetColumn(xTogglePanel, 3);

        Grid.SetRow(yLabel, 2); Grid.SetColumn(yLabel, 0);
        Grid.SetRow(_ySlider, 2); Grid.SetColumn(_ySlider, 1);
        Grid.SetRow(yTogglePanel, 2); Grid.SetColumn(yTogglePanel, 3);

        grid.Children.Add(xLabel);
        grid.Children.Add(_xSlider);
        grid.Children.Add(xTogglePanel);
        grid.Children.Add(yLabel);
        grid.Children.Add(_ySlider);
        grid.Children.Add(yTogglePanel);
        root.Children.Add(grid);

        var (propRow, propToggle, _) = CreateToggleRow(
            "フォントサイズ基準(%)で指定 (<ppX,Y>)",
            defaultValue: false,
            isOn => UpdateUnits(isOn ? "％" : "px"),
            new Thickness(0, 10, 0, 0));
        _proportionalToggle = propToggle;
        root.Children.Add(propRow);

        var (undoRow, undoToggle, _) = CreateToggleRow(
            "選択範囲の末尾で逆オフセットを挿入 (両方相対時のみ)",
            defaultValue: false,
            margin: new Thickness(0, 6, 0, 0));
        _undoOffsetToggle = undoToggle;
        root.Children.Add(undoRow);

        void UpdateUndoState(bool _)
        {
            bool bothRelative = _xRelativeToggle.Value && _yRelativeToggle.Value;
            undoRow.IsEnabled = bothRelative;
            if (!bothRelative)
            {
                _undoOffsetToggle.Value = false;
            }
        }

        AddToggleChangedHandler(_xRelativeToggle, UpdateUndoState);
        AddToggleChangedHandler(_yRelativeToggle, UpdateUndoState);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    private void UpdateUnits(string unit)
    {
        _xSlider.Unit = unit;
        _ySlider.Unit = unit;
    }

    private static (StackPanel Panel, ToggleSlider Toggle) CreateModeToggle(bool isRelative)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "ON: 相対値 (+ / -)、OFF: 絶対値",
        };
        var label = new TextBlock
        {
            Text = isRelative ? "相対" : "絶対",
            Width = 30,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        var toggle = new ToggleSlider
        {
            Value = isRelative,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AddToggleChangedHandler(toggle, v => label.Text = v ? "相対" : "絶対");

        panel.Children.Add(label);
        panel.Children.Add(toggle);
        return (panel, toggle);
    }

    protected override bool ValidateAndApply()
    {
        double x = _xSlider.Value;
        double y = _ySlider.Value;
        bool relX = _xRelativeToggle.Value;
        bool relY = _yRelativeToggle.Value;

        string xStr = FormatCoord(x, relX);
        string yStr = FormatCoord(y, relY);

        var prefix = _proportionalToggle.Value ? "pp" : "p";
        OpenTag = $"<{prefix}{xStr},{yStr}>";

        if (relX && relY && _undoOffsetToggle.Value)
        {
            CloseTag = $"<{prefix}{FormatCoord(-x, true)},{FormatCoord(-y, true)}>";
        }
        else
        {
            CloseTag = string.Empty;
        }
        return true;
    }

    private static string FormatCoord(double value, bool isRelative)
    {
        string num = FormatNum(value);
        if (isRelative && value >= 0)
        {
            return $"+{num}";
        }
        return num;
    }
}

internal sealed class ScaleTagDialog : TagDialogBase
{
    private readonly ComboBox _modeCombo;
    private readonly TextBoxSlider _valueSlider;
    private readonly ToggleSlider _wrapToggle;

    public string OpenTag { get; private set; } = string.Empty;
    public string CloseTag => "<s>";
    public bool WrapSelection => _wrapToggle.Value;

    public ScaleTagDialog(Window? owner) : base(owner, "サイズ・拡大率タグ (<s>)", 400)
    {
        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _modeCombo = new ComboBox { Height = 24 };
        _modeCombo.Items.Add("倍率 (*=)");
        _modeCombo.Items.Add("相対増減 (+=)");
        _modeCombo.Items.Add("絶対サイズ (=)");
        _modeCombo.SelectedIndex = 0;

        _valueSlider = CreateSlider(1.5, 0.1, 5.0, 0.01, 100.0, "F2", 0.01, "倍");

        _modeCombo.SelectionChanged += (_, _) =>
        {
            switch (_modeCombo.SelectedIndex)
            {
                case 0: // *=
                    _valueSlider.StringFormat = "F2";
                    _valueSlider.Delta = 0.01;
                    _valueSlider.DefaultMin = 0.1;
                    _valueSlider.DefaultMax = 5.0;
                    _valueSlider.Min = 0.01;
                    _valueSlider.Max = 100.0;
                    _valueSlider.DefaultValue = 1.0;
                    _valueSlider.Value = 1.5;
                    _valueSlider.Unit = "倍";
                    break;
                case 1: // +=
                    _valueSlider.StringFormat = "F1";
                    _valueSlider.Delta = 0.1;
                    _valueSlider.DefaultMin = -100;
                    _valueSlider.DefaultMax = 100;
                    _valueSlider.Min = -100000;
                    _valueSlider.Max = 100000;
                    _valueSlider.DefaultValue = 0;
                    _valueSlider.Value = 10;
                    _valueSlider.Unit = "px";
                    break;
                case 2: // =
                    _valueSlider.StringFormat = "F1";
                    _valueSlider.Delta = 0.1;
                    _valueSlider.DefaultMin = 1;
                    _valueSlider.DefaultMax = 200;
                    _valueSlider.Min = 1;
                    _valueSlider.Max = 100000;
                    _valueSlider.DefaultValue = 34;
                    _valueSlider.Value = 50;
                    _valueSlider.Unit = "px";
                    break;
            }
        };

        Grid.SetColumn(_modeCombo, 0);
        Grid.SetColumn(_valueSlider, 2);
        grid.Children.Add(_modeCombo);
        grid.Children.Add(_valueSlider);
        root.Children.Add(grid);

        var (wrapRow, wrapToggle, _) = CreateToggleRow(
            "選択範囲の末尾でリセット (<s>)",
            defaultValue: true,
            margin: new Thickness(0, 10, 0, 0));
        _wrapToggle = wrapToggle;
        root.Children.Add(wrapRow);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        double v = _valueSlider.Value;
        string expr = _modeCombo.SelectedIndex switch
        {
            0 => $"*={FormatNum(v)}",
            1 => v >= 0 ? $"+={FormatNum(v)}" : $"-={FormatNum(Math.Abs(v))}",
            _ => FormatNum(v),
        };
        OpenTag = $"<s{expr}>";
        return true;
    }
}

internal sealed class ColorTagDialog : TagDialogBase
{
    private readonly ToggleSlider _fgToggle;
    private readonly ColorPicker _fgPicker;
    private readonly EnumComboBox _styleCombo;
    private readonly ToggleSlider _decoToggle;
    private readonly ColorPicker _decoPicker;
    private readonly ToggleSlider _wrapToggle;

    public string OpenTag { get; private set; } = string.Empty;
    public string CloseTag { get; private set; } = "<#>";
    public bool WrapSelection => _wrapToggle.Value;

    public ColorTagDialog(Window? owner, Color initialFgColor, Color initialDecoColor, TextStyleOption initialStyle)
        : base(owner, "色タグ (<#>)", 400)
    {
        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _fgPicker = new ColorPicker { Value = initialFgColor, Height = 24 };
        var (fgPanel, fgToggle) = CreateInlineToggle("文字色", true, isOn => _fgPicker.IsEnabled = isOn);
        fgPanel.Margin = new Thickness(0);
        _fgToggle = fgToggle;

        var styleLabel = new TextBlock { Text = "装飾", VerticalAlignment = VerticalAlignment.Center };
        _styleCombo = new EnumComboBox
        {
            EnumType = typeof(TextStyleOption),
            Value = initialStyle,
            Height = 24,
        };

        _decoPicker = new ColorPicker { Value = initialDecoColor, Height = 24, IsEnabled = false };
        var (decoPanel, decoToggle) = CreateInlineToggle("装飾色", false, isOn => _decoPicker.IsEnabled = isOn);
        decoPanel.Margin = new Thickness(0);
        _decoToggle = decoToggle;

        Grid.SetRow(fgPanel, 0); Grid.SetColumn(fgPanel, 0);
        Grid.SetRow(_fgPicker, 0); Grid.SetColumn(_fgPicker, 2);
        Grid.SetRow(styleLabel, 2); Grid.SetColumn(styleLabel, 0);
        Grid.SetRow(_styleCombo, 2); Grid.SetColumn(_styleCombo, 2);
        Grid.SetRow(decoPanel, 4); Grid.SetColumn(decoPanel, 0);
        Grid.SetRow(_decoPicker, 4); Grid.SetColumn(_decoPicker, 2);

        grid.Children.Add(fgPanel);
        grid.Children.Add(_fgPicker);
        grid.Children.Add(styleLabel);
        grid.Children.Add(_styleCombo);
        grid.Children.Add(decoPanel);
        grid.Children.Add(_decoPicker);
        root.Children.Add(grid);

        var (wrapRow, wrapToggle, _) = CreateToggleRow(
            "選択範囲の末尾でリセット (<#> / <@>)",
            defaultValue: true,
            margin: new Thickness(0, 10, 0, 0));
        _wrapToggle = wrapToggle;
        root.Children.Add(wrapRow);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        bool useFg = _fgToggle.Value;
        bool useDeco = _decoToggle.Value;
        bool useStyle = _styleCombo.Value is TextStyleOption styleOption && styleOption != TextStyleOption.Unchanged;
        if (!useFg && !useDeco && !useStyle)
        {
            return false;
        }

        string open = string.Empty;
        string close = string.Empty;

        if (useFg || useDeco)
        {
            string fgHex = useFg ? FormatHex(_fgPicker.Value) : string.Empty;
            string decoHex = useDeco ? FormatHex(_decoPicker.Value) : string.Empty;
            open += useDeco ? $"<#{fgHex},{decoHex}>" : $"<#{fgHex}>";
            close += "<#>";
        }

        if (useStyle && _styleCombo.Value is TextStyleOption selectedStyle)
        {
            open += $"<@+{(int)selectedStyle}>";
            close += "<@>";
        }

        OpenTag = open;
        CloseTag = close;
        return true;
    }

    private static string FormatHex(Color c)
    {
        return c.A < 255
            ? $"{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}"
            : $"{c.R:X2}{c.G:X2}{c.B:X2}";
    }
}

internal sealed class DecorationTagDialog : TagDialogBase
{
    private readonly ToggleSlider _fontToggle;
    private readonly FontComboBox _fontCombo;
    private readonly EnumComboBox _styleCombo;
    private readonly ToggleSlider _boldToggle;
    private readonly ToggleSlider _italicToggle;
    private readonly ToggleSlider _underlineToggle;
    private readonly ToggleSlider _strikeToggle;
    private readonly ToggleSlider _wrapToggle;

    public string OpenTag { get; private set; } = string.Empty;
    public string CloseTag => "<@>";
    public bool WrapSelection => _wrapToggle.Value;

    public DecorationTagDialog(
        Window? owner,
        string? initialFont,
        TextStyleOption initialStyle,
        bool initialBold,
        bool initialItalic,
        bool initialUnderline,
        bool initialStrikethrough) : base(owner, "フォント・装飾タグ (<@>)", 420)
    {
        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _fontCombo = new FontComboBox
        {
            Font = initialFont ?? string.Empty,
            Height = 24,
            IsEnabled = false,
        };
        var (fontPanel, fontToggle) = CreateInlineToggle("フォント", false, isOn => _fontCombo.IsEnabled = isOn);
        fontPanel.Margin = new Thickness(0);
        _fontToggle = fontToggle;

        var styleLabel = new TextBlock { Text = "装飾", VerticalAlignment = VerticalAlignment.Center };
        _styleCombo = new EnumComboBox
        {
            EnumType = typeof(TextStyleOption),
            Value = initialStyle,
            Height = 24,
        };

        Grid.SetRow(fontPanel, 0); Grid.SetColumn(fontPanel, 0);
        Grid.SetRow(_fontCombo, 0); Grid.SetColumn(_fontCombo, 2);
        Grid.SetRow(styleLabel, 2); Grid.SetColumn(styleLabel, 0);
        Grid.SetRow(_styleCombo, 2); Grid.SetColumn(_styleCombo, 2);

        grid.Children.Add(fontPanel);
        grid.Children.Add(_fontCombo);
        grid.Children.Add(styleLabel);
        grid.Children.Add(_styleCombo);
        root.Children.Add(grid);

        var styleFlags = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var (bPanel, bToggle) = CreateInlineToggle("太字 (B)", initialBold); _boldToggle = bToggle;
        var (iPanel, iToggle) = CreateInlineToggle("斜体 (I)", initialItalic); _italicToggle = iToggle;
        var (uPanel, uToggle) = CreateInlineToggle("下線 (U)", initialUnderline); _underlineToggle = uToggle;
        var (sPanel, sToggle) = CreateInlineToggle("打消線 (S)", initialStrikethrough); _strikeToggle = sToggle;
        styleFlags.Children.Add(bPanel);
        styleFlags.Children.Add(iPanel);
        styleFlags.Children.Add(uPanel);
        styleFlags.Children.Add(sPanel);
        root.Children.Add(styleFlags);

        var (wrapRow, wrapToggle, _) = CreateToggleRow(
            "選択範囲の末尾でリセット (<@>)",
            defaultValue: true,
            margin: new Thickness(0, 8, 0, 0));
        _wrapToggle = wrapToggle;
        root.Children.Add(wrapRow);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        var flags = string.Empty;
        if (_boldToggle.Value) flags += "B";
        if (_italicToggle.Value) flags += "I";
        if (_underlineToggle.Value) flags += "U";
        if (_strikeToggle.Value) flags += "S";

        if (_styleCombo.Value is TextStyleOption styleOption && styleOption != TextStyleOption.Unchanged)
        {
            flags += ((int)styleOption).ToString(CultureInfo.InvariantCulture);
        }

        string? font = _fontToggle.Value ? _fontCombo.Font?.Trim() : null;
        if (string.IsNullOrEmpty(font) && string.IsNullOrEmpty(flags))
        {
            return false;
        }

        OpenTag = string.IsNullOrEmpty(font)
            ? $"<@+{flags}>"
            : string.IsNullOrEmpty(flags)
                ? $"<@{font}>"
                : $"<@{font},{flags}>";
        return true;
    }
}

internal sealed class RubyTagDialog : TagDialogBase
{
    private readonly TextBox _baseBox;
    private readonly TextBox _rubyBox;
    private readonly TextBoxSlider _sizeSlider;
    private readonly TextBoxSlider _offsetXSlider;
    private readonly TextBoxSlider _offsetYSlider;
    private readonly ToggleSlider _fontToggle;
    private readonly FontComboBox _fontCombo;
    private readonly ToggleSlider _boldToggle;
    private readonly ToggleSlider _italicToggle;
    private readonly ToggleSlider _fgToggle;
    private readonly ColorPicker _fgPicker;
    private readonly ToggleSlider _decoToggle;
    private readonly ColorPicker _decoPicker;

    public string ResultTag { get; private set; } = string.Empty;

    public RubyTagDialog(
        Window? owner,
        string initialBaseText,
        string? initialFont,
        Color initialFgColor,
        Color initialDecoColor) : base(owner, "ルビ (読み仮名) タグ (<rb>)", 420)
    {
        var root = CreateRootPanel();

        root.Children.Add(new TextBlock { Text = "親文字:", Margin = new Thickness(0, 0, 0, 4) });
        _baseBox = new TextBox { Text = initialBaseText, Padding = new Thickness(4, 2, 4, 2) };
        root.Children.Add(_baseBox);

        root.Children.Add(new TextBlock { Text = "ルビ (読み仮名):", Margin = new Thickness(0, 8, 0, 4) });
        _rubyBox = new TextBox { Text = "", Padding = new Thickness(4, 2, 4, 2) };
        root.Children.Add(_rubyBox);

        var optGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        optGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        optGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        optGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < 6; i++)
        {
            optGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (i < 5) optGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(6) });
        }

        var sLabel = new TextBlock { Text = "サイズ", VerticalAlignment = VerticalAlignment.Center };
        _sizeSlider = CreateSlider(50, 10, 100, 1, 1000, "F1", 0.1, "％");
        var xLabel = new TextBlock { Text = "X", VerticalAlignment = VerticalAlignment.Center };
        _offsetXSlider = CreateSlider(0, -100, 100, -100000, 100000, "F1", 0.1, "px");
        var yLabel = new TextBlock { Text = "Y", VerticalAlignment = VerticalAlignment.Center };
        _offsetYSlider = CreateSlider(0, -100, 100, -100000, 100000, "F1", 0.1, "px");

        _fontCombo = new FontComboBox
        {
            Font = initialFont ?? string.Empty,
            Height = 24,
            IsEnabled = false,
        };
        var (fontPanel, fontToggle) = CreateInlineToggle("フォント", false, isOn => _fontCombo.IsEnabled = isOn);
        fontPanel.Margin = new Thickness(0);
        _fontToggle = fontToggle;

        _fgPicker = new ColorPicker { Value = initialFgColor, Height = 24, IsEnabled = false };
        var (fgPanel, fgToggle) = CreateInlineToggle("文字色", false, isOn => _fgPicker.IsEnabled = isOn);
        fgPanel.Margin = new Thickness(0);
        _fgToggle = fgToggle;

        _decoPicker = new ColorPicker { Value = initialDecoColor, Height = 24, IsEnabled = false };
        var (decoPanel, decoToggle) = CreateInlineToggle("装飾色", false, isOn => _decoPicker.IsEnabled = isOn);
        decoPanel.Margin = new Thickness(0);
        _decoToggle = decoToggle;

        Grid.SetRow(sLabel, 0); Grid.SetColumn(sLabel, 0);
        Grid.SetRow(_sizeSlider, 0); Grid.SetColumn(_sizeSlider, 2);
        Grid.SetRow(xLabel, 2); Grid.SetColumn(xLabel, 0);
        Grid.SetRow(_offsetXSlider, 2); Grid.SetColumn(_offsetXSlider, 2);
        Grid.SetRow(yLabel, 4); Grid.SetColumn(yLabel, 0);
        Grid.SetRow(_offsetYSlider, 4); Grid.SetColumn(_offsetYSlider, 2);
        Grid.SetRow(fontPanel, 6); Grid.SetColumn(fontPanel, 0);
        Grid.SetRow(_fontCombo, 6); Grid.SetColumn(_fontCombo, 2);
        Grid.SetRow(fgPanel, 8); Grid.SetColumn(fgPanel, 0);
        Grid.SetRow(_fgPicker, 8); Grid.SetColumn(_fgPicker, 2);
        Grid.SetRow(decoPanel, 10); Grid.SetColumn(decoPanel, 0);
        Grid.SetRow(_decoPicker, 10); Grid.SetColumn(_decoPicker, 2);

        optGrid.Children.Add(sLabel);
        optGrid.Children.Add(_sizeSlider);
        optGrid.Children.Add(xLabel);
        optGrid.Children.Add(_offsetXSlider);
        optGrid.Children.Add(yLabel);
        optGrid.Children.Add(_offsetYSlider);
        optGrid.Children.Add(fontPanel);
        optGrid.Children.Add(_fontCombo);
        optGrid.Children.Add(fgPanel);
        optGrid.Children.Add(_fgPicker);
        optGrid.Children.Add(decoPanel);
        optGrid.Children.Add(_decoPicker);
        root.Children.Add(optGrid);

        var biPanel = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var (bPanel, bToggle) = CreateInlineToggle("太字 (B)", false); _boldToggle = bToggle;
        var (iPanel, iToggle) = CreateInlineToggle("斜体 (I)", false); _italicToggle = iToggle;
        biPanel.Children.Add(bPanel);
        biPanel.Children.Add(iPanel);
        root.Children.Add(biPanel);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;

        Loaded += (_, _) =>
        {
            if (string.IsNullOrEmpty(_baseBox.Text))
            {
                _baseBox.Focus();
            }
            else
            {
                _rubyBox.Focus();
            }
        };
    }

    private static string EscapeComma(string input)
    {
        return input.Replace(@"\,", ",").Replace(",", @"\,");
    }

    private static string FormatHex(Color c)
    {
        return c.A < 255
            ? $"{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}"
            : $"{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    protected override bool ValidateAndApply()
    {
        var baseText = EscapeComma(_baseBox.Text);
        var rubyText = EscapeComma(_rubyBox.Text);
        if (string.IsNullOrWhiteSpace(baseText) || string.IsNullOrWhiteSpace(rubyText))
        {
            return false;
        }

        double size = _sizeSlider.Value;
        double x = _offsetXSlider.Value;
        double y = _offsetYSlider.Value;
        bool isDefaultSize = Math.Abs(size - 50.0) < 0.0001;
        bool isDefaultPos = Math.Abs(x) < 0.0001 && Math.Abs(y) < 0.0001;

        string? font = _fontToggle.Value && !string.IsNullOrWhiteSpace(_fontCombo.Font)
            ? EscapeComma(_fontCombo.Font.Trim())
            : null;
        string bi = (_boldToggle.Value ? "B" : "") + (_italicToggle.Value ? "I" : "");
        string fg = _fgToggle.Value ? FormatHex(_fgPicker.Value) : "";
        string deco = _decoToggle.Value ? FormatHex(_decoPicker.Value) : "";

        var parts = new System.Collections.Generic.List<string>
        {
            baseText,
            rubyText,
            isDefaultSize ? "" : FormatNum(size),
            FormatNum(x),
            FormatNum(y),
            font ?? "",
            bi,
            fg,
            deco
        };

        bool hasExtraStyle = !string.IsNullOrEmpty(font) || !string.IsNullOrEmpty(bi) || !string.IsNullOrEmpty(fg) || !string.IsNullOrEmpty(deco);
        if (hasExtraStyle && isDefaultSize)
        {
            parts[2] = "50";
        }
        else if (!hasExtraStyle && isDefaultPos)
        {
            parts.RemoveAt(4); // y
            parts.RemoveAt(3); // x
            if (isDefaultSize)
            {
                parts.RemoveAt(2); // size
            }
        }

        while (parts.Count > 2 && string.IsNullOrEmpty(parts[^1]))
        {
            parts.RemoveAt(parts.Count - 1);
        }

        ResultTag = $"<rb{string.Join(",", parts)}>";
        return true;
    }
}

internal sealed class SliderTagDialog : TagDialogBase
{
    private readonly TextBoxSlider _valueSlider;
    private readonly ToggleSlider? _relativeToggle;
    private readonly ToggleSlider? _wrapToggle;
    private readonly string _prefix;
    private readonly string _resetTag;

    public string OpenTag { get; private set; } = string.Empty;
    public string CloseTag => _resetTag;
    public bool WrapSelection => _wrapToggle?.Value == true;

    public SliderTagDialog(
        Window? owner,
        string title,
        string label,
        double defaultValue,
        double defaultMin,
        double defaultMax,
        double min,
        double max,
        string stringFormat,
        double delta,
        string unit,
        string prefix,
        string resetTag,
        bool supportRelative) : base(owner, title, 400)
    {
        _prefix = prefix;
        _resetTag = resetTag;

        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (supportRelative)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        var labelBlock = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        _valueSlider = CreateSlider(defaultValue, defaultMin, defaultMax, min, max, stringFormat, delta, unit);

        Grid.SetColumn(labelBlock, 0);
        Grid.SetColumn(_valueSlider, 1);
        grid.Children.Add(labelBlock);
        grid.Children.Add(_valueSlider);

        if (supportRelative)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "ON: 相対値 (+= / -=)、OFF: 絶対値",
            };
            var modeLabel = new TextBlock
            {
                Text = "絶対",
                Width = 30,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0),
            };
            _relativeToggle = new ToggleSlider
            {
                Value = false,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AddToggleChangedHandler(_relativeToggle, v => modeLabel.Text = v ? "相対" : "絶対");

            panel.Children.Add(modeLabel);
            panel.Children.Add(_relativeToggle);
            Grid.SetColumn(panel, 3);
            grid.Children.Add(panel);
        }

        root.Children.Add(grid);

        if (!string.IsNullOrEmpty(resetTag))
        {
            var (wrapRow, wrapToggle, _) = CreateToggleRow(
                $"選択範囲の末尾でリセット ({resetTag})",
                defaultValue: true,
                margin: new Thickness(0, 10, 0, 0));
            _wrapToggle = wrapToggle;
            root.Children.Add(wrapRow);
        }

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        double v = _valueSlider.Value;
        string expr = (_relativeToggle?.Value == true)
            ? (v >= 0 ? $"+={FormatNum(v)}" : $"-={FormatNum(Math.Abs(v))}")
            : FormatNum(v);
        OpenTag = $"<{_prefix}{expr}>";
        return true;
    }
}

internal sealed class DisplaySpeedTagDialog : TagDialogBase
{
    private readonly ComboBox _modeCombo;
    private readonly TextBoxSlider _valueSlider;
    private readonly ToggleSlider _wrapToggle;

    public string OpenTag { get; private set; } = string.Empty;
    public string CloseTag => "<r>";
    public bool WrapSelection => _wrapToggle.Value;

    public DisplaySpeedTagDialog(Window? owner) : base(owner, "表示速度タグ (<r>)", 400)
    {
        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _modeCombo = new ComboBox { Height = 24 };
        _modeCombo.Items.Add("速度指定 (=)");
        _modeCombo.Items.Add("倍率 (*=)");
        _modeCombo.SelectedIndex = 0;

        _valueSlider = CreateSlider(10, 0, 100, 0, 100000, "F1", 0.1, "文字/秒");

        _modeCombo.SelectionChanged += (_, _) =>
        {
            if (_modeCombo.SelectedIndex == 0)
            {
                _valueSlider.StringFormat = "F1";
                _valueSlider.Delta = 0.1;
                _valueSlider.DefaultMin = 0;
                _valueSlider.DefaultMax = 100;
                _valueSlider.Min = 0;
                _valueSlider.Max = 100000;
                _valueSlider.DefaultValue = 10;
                _valueSlider.Value = 10;
                _valueSlider.Unit = "文字/秒";
            }
            else
            {
                _valueSlider.StringFormat = "F2";
                _valueSlider.Delta = 0.01;
                _valueSlider.DefaultMin = 0.1;
                _valueSlider.DefaultMax = 5.0;
                _valueSlider.Min = 0.01;
                _valueSlider.Max = 100.0;
                _valueSlider.DefaultValue = 1.0;
                _valueSlider.Value = 2.0;
                _valueSlider.Unit = "倍";
            }
        };

        Grid.SetColumn(_modeCombo, 0);
        Grid.SetColumn(_valueSlider, 2);
        grid.Children.Add(_modeCombo);
        grid.Children.Add(_valueSlider);
        root.Children.Add(grid);

        var (wrapRow, wrapToggle, _) = CreateToggleRow(
            "選択範囲の末尾でリセット (<r>)",
            defaultValue: true,
            margin: new Thickness(0, 10, 0, 0));
        _wrapToggle = wrapToggle;
        root.Children.Add(wrapRow);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        double v = _valueSlider.Value;
        OpenTag = _modeCombo.SelectedIndex == 1
            ? $"<r*={FormatNum(v)}>"
            : $"<r{FormatNum(v)}>";
        return true;
    }
}

internal sealed class WaitTagDialog : TagDialogBase
{
    private readonly ComboBox _modeCombo;
    private readonly TextBoxSlider _valueSlider;

    public string ResultTag { get; private set; } = string.Empty;

    public WaitTagDialog(Window? owner) : base(owner, "待機タグ (<w>)", 400)
    {
        var root = CreateRootPanel();

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _modeCombo = new ComboBox { Height = 24 };
        _modeCombo.Items.Add("秒指定");
        _modeCombo.Items.Add("文字数×秒 (*)");
        _modeCombo.SelectedIndex = 0;

        _valueSlider = CreateSlider(0.5, 0, 10, 0, 10000, "F2", 0.01, "秒");
        _modeCombo.SelectionChanged += (_, _) =>
        {
            _valueSlider.Unit = _modeCombo.SelectedIndex == 0 ? "秒" : "秒/文字";
        };

        Grid.SetColumn(_modeCombo, 0);
        Grid.SetColumn(_valueSlider, 2);
        grid.Children.Add(_modeCombo);
        grid.Children.Add(_valueSlider);
        root.Children.Add(grid);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        double v = _valueSlider.Value;
        ResultTag = _modeCombo.SelectedIndex == 1
            ? $"<w*{FormatNum(v)}>"
            : $"<w{FormatNum(v)}>";
        return true;
    }
}

internal sealed class ClearTagDialog : TagDialogBase
{
    private readonly ToggleSlider _immediateToggle;
    private readonly TextBoxSlider _valueSlider;

    public string ResultTag { get; private set; } = string.Empty;

    public ClearTagDialog(Window? owner) : base(owner, "クリアタグ (<c>)", 380)
    {
        var root = CreateRootPanel();

        var grid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var label = new TextBlock { Text = "待機時間", VerticalAlignment = VerticalAlignment.Center };
        _valueSlider = CreateSlider(0.5, 0, 10, 0, 10000, "F2", 0.01, "秒");
        _valueSlider.IsEnabled = false;

        Grid.SetColumn(label, 0);
        Grid.SetColumn(_valueSlider, 1);
        grid.Children.Add(label);
        grid.Children.Add(_valueSlider);

        var (immRow, immToggle, _) = CreateToggleRow(
            "即時クリア (<c>)",
            defaultValue: true,
            isOn => _valueSlider.IsEnabled = !isOn,
            new Thickness(0));
        _immediateToggle = immToggle;

        root.Children.Add(immRow);
        root.Children.Add(grid);

        root.Children.Add(CreateOkCancelButtons(() => { }));
        Content = root;
    }

    protected override bool ValidateAndApply()
    {
        ResultTag = _immediateToggle.Value
            ? "<c>"
            : $"<c{FormatNum(_valueSlider.Value)}>";
        return true;
    }
}
