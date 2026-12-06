using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChat.Chat;

namespace ScreenChat.Views;

/// <summary>Emote dentro do texto: baixa e decodifica uma vez, anima se for GIF e vira texto se falhar.</summary>
internal static class EmoteImage
{
    // Teto do cache: os quadros dos GIFs são o que mais pesa (até 150 por emote)
    internal const long CacheBudget = 24 * 1024 * 1024;

    // Só a thread da interface mexe aqui; cada entrada serve todas as cópias do emote
    private static readonly EmoteCache<Action<Image>> Cache = new(CacheBudget);

    /// <returns>O emote e um espaço vazio do mesmo tamanho, para a camada do contorno.</returns>
    public static (InlineUIContainer Picture, InlineUIContainer Space) Create(EmotePart emote, double size)
    {
        var image = new Image
        {
            Width = size,
            Height = size,
            Margin = new Thickness(2, 0, 2, 0),
            ToolTip = emote.Name
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        var container = new InlineUIContainer(image) { BaselineAlignment = BaselineAlignment.Center };
        var space = new InlineUIContainer(new Border { Width = size, Height = size, Margin = image.Margin })
        {
            BaselineAlignment = BaselineAlignment.Center
        };

        _ = ShowAsync(container, space, image, emote, Pixels(size));
        return (container, space);
    }

    /// <summary>Lado em pixels reais: decodificar maior que a tela só gasta memória.</summary>
    private static int Pixels(double size)
    {
        var scale = Application.Current?.MainWindow is { } window ? VisualTreeHelper.GetDpi(window).DpiScaleX : 1.0;
        return Math.Clamp((int)Math.Ceiling(size * scale), 16, 120);
    }

    private static async Task ShowAsync(
        InlineUIContainer container, InlineUIContainer space, Image image, EmotePart emote, int pixels)
    {
        var key = $"{pixels}|{emote.Url}";
        try
        {
            if (!Cache.TryGet(key, out var loading))
            {
                loading = LoadAsync(emote.Url, pixels);
                Cache.Add(key, loading);
            }

            var (attach, _) = await loading;
            attach(image);
        }
        catch (Exception error)
        {
            Trace.TraceWarning($"Emote {emote.Url}: {error.Message}");
            Cache.Remove(key);
            // Nas duas camadas, para continuarem alinhadas
            container.Child = new TextBlock { Text = emote.Name };
            space.Child = new TextBlock { Text = emote.Name };
        }
    }

    /// <summary>Devolve o que fazer com cada imagem que for exibir este emote e quantos bytes ele ocupa.</summary>
    private static async Task<(Action<Image>, long)> LoadAsync(string url, int pixels)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("endereço de emote inválido");

        var bytes = await Http.Client.GetByteArrayAsync(uri);

        if (bytes is [(byte)'G', (byte)'I', (byte)'F', ..])
        {
            var frames = await Task.Run(() => GifFrames.Decode(bytes, pixels));
            return (new SharedAnimation(frames).Attach, frames.Pixels.Sum(frame => (long)frame.Length));
        }

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelHeight = pixels;
        bitmap.StreamSource = new MemoryStream(bytes, writable: false);
        bitmap.EndInit();
        bitmap.Freeze();
        return (image => image.Source = bitmap, (long)bitmap.PixelWidth * bitmap.PixelHeight * 4);
    }
}

/// <summary>
/// Cache com teto em bytes: passando dele, sai o que foi usado há mais tempo. Mensagens
/// na tela continuam com o emote que já receberam; só um novo uso baixa de novo.
/// </summary>
internal sealed class EmoteCache<T>(long budget)
{
    private sealed class Entry(string key, Task<(T Value, long Bytes)> loading)
    {
        public string Key { get; } = key;
        public Task<(T Value, long Bytes)> Loading { get; } = loading;
        public long Bytes { get; set; }
    }

    private readonly Dictionary<string, LinkedListNode<Entry>> _index = [];
    private readonly LinkedList<Entry> _recent = [];

    public long Bytes { get; private set; }
    public int Count => _index.Count;

    public bool TryGet(string key, out Task<(T Value, long Bytes)> loading)
    {
        if (!_index.TryGetValue(key, out var node))
        {
            loading = null!;
            return false;
        }

        _recent.Remove(node);
        _recent.AddFirst(node);
        loading = node.Value.Loading;
        return true;
    }

    public void Add(string key, Task<(T Value, long Bytes)> loading)
    {
        Remove(key);
        var node = _recent.AddFirst(new Entry(key, loading));
        _index[key] = node;
        _ = CountWhenLoaded(node);
    }

    public void Remove(string key)
    {
        if (!_index.Remove(key, out var node)) return;
        _recent.Remove(node);
        Bytes -= node.Value.Bytes;
    }

    // Continua na thread que chamou Add (a da interface), então não precisa de trava
    private async Task CountWhenLoaded(LinkedListNode<Entry> node)
    {
        long size;
        try { (_, size) = await node.Value.Loading; }
        catch { return; } // quem esperava o emote já tira a entrada

        if (node.List is null) return; // saiu do cache enquanto carregava
        node.Value.Bytes = size;
        Bytes += size;

        // Nunca descarta o que acabou de chegar, mesmo se ele sozinho passar do teto
        while (Bytes > budget && _recent.Last is { } oldest && oldest != node)
            Remove(oldest.Value.Key);
    }
}
