using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ScreenChat.Chat;
using ScreenChat.Services;

namespace ScreenChat.Views;

/// <summary>Lista de nomes editável: cada nome vira uma etiqueta com "×"; digita e aperta Enter, vírgula ou espaço.</summary>
internal sealed class TagInput : Border
{
    private readonly WrapPanel _panel = new();
    private readonly TextBox _input;
    private readonly List<string> _tags = [];

    public TagInput()
    {
        Background = (Brush)Application.Current.FindResource("Surface");
        BorderBrush = (Brush)Application.Current.FindResource("Line");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
        Padding = new Thickness(8, 8, 8, 2);
        MinHeight = 46;
        Cursor = Cursors.IBeam;

        _input = new TextBox
        {
            Style = (Style)Application.Current.FindResource("BareTextBox"),
            MinWidth = 140,
            Height = 26,
            Margin = new Thickness(0, 0, 0, 6)
        };
        _input.PreviewTextInput += (_, e) =>
        {
            if (e.Text is not ("," or " " or ";")) return;
            e.Handled = true;
            Commit();
        };
        _input.PreviewKeyDown += OnKeyDown;
        _input.LostKeyboardFocus += (_, _) => Commit();

        _panel.Children.Add(_input);
        Child = _panel;

        MouseLeftButtonDown += (_, _) => _input.Focus();
        IsKeyboardFocusWithinChanged += (_, _) =>
            BorderBrush = IsKeyboardFocusWithin
                ? (Brush)Application.Current.FindResource("Foreground")
                : (Brush)Application.Current.FindResource("Line");
    }

    public string Placeholder
    {
        get => _input.Tag as string ?? "";
        set => _input.Tag = value;
    }

    /// <summary>Os nomes da lista, já incluindo o que ainda estiver digitado no campo.</summary>
    public IReadOnlyList<string> Tags
    {
        get
        {
            Commit();
            return [.. _tags];
        }
        set
        {
            _tags.Clear();
            _input.Text = "";
            Add(value);
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            // Com o campo vazio, Enter continua salvando as configurações
            case Key.Enter when _input.Text.Trim().Length > 0:
                e.Handled = true;
                Commit();
                break;
            case Key.Back when _input.Text.Length == 0 && _tags.Count > 0:
                e.Handled = true;
                Remove(_tags[^1]);
                break;
        }
    }

    private void Commit()
    {
        var draft = _input.Text;
        if (draft.Trim().Length == 0) return;

        _input.Text = "";
        Add(draft.Split([',', ' ', ';', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries));
    }

    private void Add(IEnumerable<string> names)
    {
        foreach (var name in ChatFilter.NormalizeNames(names))
        {
            if (_tags.Contains(name)) continue;
            _tags.Add(name);
            _panel.Children.Insert(_panel.Children.Count - 1, Chip(name));
        }
    }

    private void Remove(string name)
    {
        var index = _tags.IndexOf(name);
        if (index < 0) return;

        _tags.RemoveAt(index);
        _panel.Children.RemoveAt(index);
    }

    private Border Chip(string name)
    {
        var remove = new Button
        {
            Style = (Style)Application.Current.FindResource("HeaderButton"),
            Content = "",
            FontSize = 9,
            Width = 18,
            Height = 18,
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = Cursors.Hand,
            ToolTip = Loc.T("Filters.Remove", name)
        };
        remove.Click += (_, _) =>
        {
            Remove(name);
            _input.Focus();
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = name,
            Foreground = (Brush)Application.Current.FindResource("Foreground"),
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 200,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        row.Children.Add(remove);

        return new Border
        {
            Background = (Brush)Application.Current.FindResource("SurfaceHover"),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 2, 3, 2),
            Margin = new Thickness(0, 0, 6, 6),
            Height = 26,
            Cursor = Cursors.Arrow,
            Child = row
        };
    }
}

/// <summary>O "?" ao lado de um título: mostra a explicação ao passar o mouse.</summary>
internal sealed class HelpMark : Border
{
    public HelpMark()
    {
        Width = 16;
        Height = 16;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1.2);
        BorderBrush = (Brush)Application.Current.FindResource("Muted");
        Margin = new Thickness(8, 0, 0, 0);
        VerticalAlignment = VerticalAlignment.Center;
        Background = Brushes.Transparent;
        Cursor = Cursors.Help;
        ToolTipService.SetInitialShowDelay(this, 150);
        ToolTipService.SetShowDuration(this, 20000);

        Child = new TextBlock
        {
            Text = "?",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)Application.Current.FindResource("Muted"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, -1, 0, 0)
        };
    }

    public string Tip
    {
        get => ToolTip as string ?? "";
        set => ToolTip = new ToolTip
        {
            Content = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 }
        };
    }
}
