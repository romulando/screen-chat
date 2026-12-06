using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using ScreenChat.Chat;
using XamlAnimatedGif;

namespace ScreenChat.Views;

/// <summary>Emote dentro do texto: baixa uma vez, anima se for GIF e vira texto se falhar.</summary>
internal static class EmoteImage
{
    private static readonly ConcurrentDictionary<string, Task<byte[]>> Cache = new();

    public static InlineUIContainer Create(EmotePart emote, double size)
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
        _ = LoadAsync(container, image, emote);
        return container;
    }

    private static async Task LoadAsync(InlineUIContainer container, Image image, EmotePart emote)
    {
        try
        {
            if (!Uri.TryCreate(emote.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("endereço de emote inválido");

            if (Cache.Count > 500) Cache.Clear();
            var bytes = await Cache.GetOrAdd(emote.Url, url => Http.Client.GetByteArrayAsync(url));

            if (bytes is [(byte)'G', (byte)'I', (byte)'F', ..])
            {
                AnimationBehavior.SetRepeatBehavior(image, RepeatBehavior.Forever);
                AnimationBehavior.SetSourceStream(image, new MemoryStream(bytes, writable: false));
                return;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = new MemoryStream(bytes, writable: false);
            bitmap.EndInit();
            bitmap.Freeze();
            image.Source = bitmap;
        }
        catch (Exception error)
        {
            Trace.TraceWarning($"Emote {emote.Url}: {error.Message}");
            Cache.TryRemove(emote.Url, out _);
            container.Child = new TextBlock { Text = emote.Name };
        }
    }
}
