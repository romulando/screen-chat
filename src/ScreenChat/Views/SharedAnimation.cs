using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ScreenChat.Views;

/// <summary>
/// Um emote animado exibido em várias mensagens: uma só imagem é atualizada, por um
/// relógio único, e apenas enquanto alguma cópia está visível. Usar na thread da interface.
/// </summary>
internal sealed class SharedAnimation
{
    // Um relógio para todos: as mudanças saem juntas e a janela é redesenhada menos vezes
    private static readonly DispatcherTimer Clock = CreateClock();
    private static readonly Stopwatch Elapsed = Stopwatch.StartNew();
    private static readonly List<SharedAnimation> Running = [];

    private readonly GifFrames _frames;
    private readonly WriteableBitmap _surface;
    private readonly List<WeakReference<Image>> _images = [];
    private int _current;

    public SharedAnimation(GifFrames frames)
    {
        _frames = frames;
        _surface = new WriteableBitmap(frames.Width, frames.Height, 96, 96, PixelFormats.Pbgra32, null);
        Write(0);
    }

    public void Attach(Image image)
    {
        image.Source = _surface;
        if (_frames.Pixels.Length < 2) return;

        _images.Add(new WeakReference<Image>(image));
        image.IsVisibleChanged += Wake;
        if (!Running.Contains(this)) Running.Add(this);
        Clock.Start();
    }

    private static void Wake(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Mensagem reexibida (Ctrl+Alt+A) ou janela de volta: o relógio retoma
        if (e.NewValue is true) Clock.Start();
    }

    private static DispatcherTimer CreateClock()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) => Tick();
        return timer;
    }

    private static void Tick()
    {
        var anyVisible = false;

        for (var i = Running.Count - 1; i >= 0; i--)
        {
            var animation = Running[i];
            if (!animation.IsOnScreen())
            {
                if (animation._images.Count == 0) Running.RemoveAt(i);
                continue;
            }

            anyVisible = true;
            var index = animation._frames.IndexAt(Elapsed.ElapsedMilliseconds);
            if (index != animation._current) animation.Write(index);
        }

        if (!anyVisible) Clock.Stop();
    }

    private bool IsOnScreen()
    {
        var visible = false;
        for (var i = _images.Count - 1; i >= 0; i--)
        {
            if (!_images[i].TryGetTarget(out var image)) _images.RemoveAt(i);
            else if (image.IsVisible) visible = true;
        }

        return visible;
    }

    private void Write(int index)
    {
        _current = index;
        _surface.WritePixels(
            new Int32Rect(0, 0, _frames.Width, _frames.Height), _frames.Pixels[index], _frames.Width * 4, 0);
    }
}
