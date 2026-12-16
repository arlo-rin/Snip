using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Snip.Models;

namespace Snip.Controls;

public partial class HotkeyRecorderControl : UserControl
{
    private HotkeyBinding _currentBinding = HotkeyBinding.Default;
    private bool _isRecording;
    private bool _isHovered;

    public bool AllowAnySingleKey { get; set; }
    public string DefaultPromptText { get; set; } = string.Empty;
    public string ButtonLabel { get; set; } = string.Empty;

    public event EventHandler<bool>? RecordingStateChanged;
    public event EventHandler<HotkeyBinding>? HotkeyCommitted;

    public HotkeyBinding CurrentBinding
    {
        get => _currentBinding;
        set
        {
            _currentBinding = value.Clone();
            if (!_isRecording)
            {
                RenderKeycaps(_currentBinding.GetKeyTokens(), isRecordingStyle: false);
            }
        }
    }

    public HotkeyRecorderControl()
    {
        InitializeComponent();
        Loaded += (_, _) => RenderKeycaps(_currentBinding.GetKeyTokens(), isRecordingStyle: false);
    }

    public void StartRecording()
    {
        if (_isRecording) return;
        _isRecording = true;
        ValidationHint.Visibility = Visibility.Collapsed;
        RecordingStateChanged?.Invoke(this, true);

        ApplyRecordingVisuals(true);
        RenderPlaceholder("请按下按键 / 鼠标侧键...");

        Focus();
        Keyboard.Focus(this);
    }

    public void StopRecording()
    {
        if (!_isRecording) return;
        _isRecording = false;
        ValidationHint.Visibility = Visibility.Collapsed;

        ApplyRecordingVisuals(false);
        RenderKeycaps(_currentBinding.GetKeyTokens(), isRecordingStyle: false);

        RecordingStateChanged?.Invoke(this, false);
    }

    private void OnSurfaceMouseEnter(object sender, MouseEventArgs e)
    {
        _isHovered = true;
        if (!_isRecording)
        {
            UpdateIdleKeycapBrushes();
        }
    }

    private void OnSurfaceMouseLeave(object sender, MouseEventArgs e)
    {
        _isHovered = false;
        if (!_isRecording)
        {
            UpdateIdleKeycapBrushes();
        }
    }

    private void OnSurfaceMouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_isRecording)
            StopRecording();
        else
            StartRecording();
    }

    private void OnControlLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_isRecording && !IsKeyboardFocusWithin)
        {
            StopRecording();
        }
    }

    private void OnControlPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecording) return;

        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            StopRecording();
            return;
        }

        ModifierKeys mods = Keyboard.Modifiers;

        // Live preview while user holds modifier keys
        if (HotkeyBinding.IsModifierOnlyKey(key))
        {
            var previewTokens = new List<string>();
            if (mods.HasFlag(ModifierKeys.Control)) previewTokens.Add("Ctrl");
            if (mods.HasFlag(ModifierKeys.Alt)) previewTokens.Add("Alt");
            if (mods.HasFlag(ModifierKeys.Shift)) previewTokens.Add("Shift");
            if (mods.HasFlag(ModifierKeys.Windows)) previewTokens.Add("Win");
            previewTokens.Add("...");
            RenderKeycaps(previewTokens, isRecordingStyle: true);
            ValidationHint.Visibility = Visibility.Collapsed;
            return;
        }

        var candidate = HotkeyBinding.FromWpf(mods, key);
        bool valid = AllowAnySingleKey ? candidate.IsValidOverlayKey() : candidate.IsValid();
        if (!valid)
        {
            ValidationHint.Text = AllowAnySingleKey
                ? "请按下有效按键（不能单独使用修饰键或 Esc）"
                : "普通按键需搭配 Ctrl / Alt / Shift，或使用 F1–F24 / PrtSc / 鼠标侧键";
            ValidationHint.Visibility = Visibility.Visible;
            return;
        }

        _currentBinding = candidate;
        StopRecording();
        HotkeyCommitted?.Invoke(this, candidate.Clone());
    }

    private void OnControlPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isRecording) return;

        if (e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2)
        {
            e.Handled = true;
            var candidate = HotkeyBinding.FromMouseButton(Keyboard.Modifiers, e.ChangedButton);
            _currentBinding = candidate;
            StopRecording();
            HotkeyCommitted?.Invoke(this, candidate.Clone());
        }
    }

    private void ApplyRecordingVisuals(bool recording)
    {
        if (recording)
        {
            RecorderSurface.SetResourceReference(Border.BackgroundProperty, "M3AccentContainerBrush");
            RecorderSurface.SetResourceReference(Border.BorderBrushProperty, "M3AccentBrush");
            RecorderSurface.BorderThickness = new Thickness(1.25);
            RecorderSurface.Padding = new Thickness(12, 0, 12, 0);
            RecorderSurface.Height = 30;
        }
        else
        {
            RecorderSurface.Background = Brushes.Transparent;
            RecorderSurface.BorderBrush = Brushes.Transparent;
            RecorderSurface.BorderThickness = new Thickness(0);
            RecorderSurface.Padding = new Thickness(0);
            RecorderSurface.Height = double.NaN;
            RecorderSurface.MinHeight = 28;
        }
    }

    private void UpdateIdleKeycapBrushes()
    {
        string borderKey = _isHovered ? "M3AccentBrush" : "M3SurfaceContainerHighestBrush";
        string textKey = _isHovered ? "M3AccentBrush" : "M3OnSurfaceBrush";

        foreach (UIElement child in KeycapsPanel.Children)
        {
            if (child is Border keycap && keycap.Tag as string == "Keycap")
            {
                keycap.SetResourceReference(Border.BorderBrushProperty, borderKey);
                if (keycap.Child is Grid innerGrid)
                {
                    foreach (UIElement innerChild in innerGrid.Children)
                    {
                        if (innerChild is Border stateLayer && stateLayer.Tag as string == "StateLayer")
                        {
                            if (_isHovered)
                                stateLayer.SetResourceReference(Border.BackgroundProperty, "M3StateHoverOnSurface");
                            else
                                stateLayer.Background = Brushes.Transparent;
                        }
                        else if (innerChild is TextBlock label)
                        {
                            label.SetResourceReference(TextBlock.ForegroundProperty, textKey);
                        }
                    }
                }
            }
        }
    }

    private void RenderPlaceholder(string text)
    {
        KeycapsPanel.Children.Clear();
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            VerticalAlignment = VerticalAlignment.Center
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "M3OnAccentContainerBrush");
        KeycapsPanel.Children.Add(tb);
    }

    private void RenderKeycaps(IReadOnlyList<string> tokens, bool isRecordingStyle)
    {
        KeycapsPanel.Children.Clear();
        string plusBrushKey = isRecordingStyle ? "M3OnAccentContainerBrush" : "M3OnSurfaceVariantBrush";
        string borderBrushKey = isRecordingStyle
            ? "M3AccentBrush"
            : (_isHovered ? "M3AccentBrush" : "M3SurfaceContainerHighestBrush");
        string textBrushKey = isRecordingStyle
            ? "M3OnSurfaceBrush"
            : (_isHovered ? "M3AccentBrush" : "M3OnSurfaceBrush");

        FontFamily? uiFont = TryFindResource("M3FontFamily") as FontFamily;

        for (int i = 0; i < tokens.Count; i++)
        {
            if (i > 0)
            {
                var plus = new TextBlock
                {
                    Text = "+",
                    FontSize = 11.5,
                    FontWeight = FontWeights.Normal,
                    Margin = new Thickness(4, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (uiFont is not null) plus.FontFamily = uiFont;
                plus.SetResourceReference(TextBlock.ForegroundProperty, plusBrushKey);
                KeycapsPanel.Children.Add(plus);
            }

            bool isCompactCap = tokens[i].Length <= 2;

            var label = new TextBlock
            {
                Text = tokens[i],
                FontSize = isRecordingStyle ? 11.5 : 12.5,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(isRecordingStyle ? 7 : (isCompactCap ? 8 : 9), 0, isRecordingStyle ? 7 : (isCompactCap ? 8 : 9), 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (uiFont is not null) label.FontFamily = uiFont;
            label.SetResourceReference(TextBlock.ForegroundProperty, textBrushKey);

            var stateLayer = new Border
            {
                Tag = "StateLayer",
                CornerRadius = new CornerRadius(isRecordingStyle ? 4 : 6),
                Background = Brushes.Transparent
            };
            if (!isRecordingStyle && _isHovered)
            {
                stateLayer.SetResourceReference(Border.BackgroundProperty, "M3StateHoverOnSurface");
            }

            var grid = new Grid();
            grid.Children.Add(stateLayer);
            grid.Children.Add(label);

            var keycap = new Border
            {
                Tag = "Keycap",
                MinWidth = isRecordingStyle ? 24 : 30,
                Height = isRecordingStyle ? 22 : 28,
                CornerRadius = new CornerRadius(isRecordingStyle ? 5 : 7),
                BorderThickness = isRecordingStyle ? new Thickness(1) : new Thickness(1, 1, 1, 2),
                SnapsToDevicePixels = true,
                Child = grid
            };
            keycap.SetResourceReference(Border.BackgroundProperty, "M3SurfaceContainerLowestBrush");
            keycap.SetResourceReference(Border.BorderBrushProperty, borderBrushKey);

            KeycapsPanel.Children.Add(keycap);
        }
    }
}
