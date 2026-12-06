using System.Diagnostics;
using Velopack;

namespace ScreenChat;

internal static class Program
{
    private const string InstanceName = "ScreenChat.SingleInstance";
    private const string ShowSignalName = "ScreenChat.Show";

    [STAThread]
    private static void Main()
    {
        // Precisa ser a primeira coisa: trata os eventos de instalação e atualização
        VelopackApp.Build().Run();

        // Só uma instância: o atalho global pertence a um único processo
        using var instance = new Mutex(true, InstanceName, out var isFirst);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);

        if (!isFirst)
        {
            showSignal.Set();
            return;
        }

        StartLog();

        var app = new App(showSignal);
        app.InitializeComponent();
        app.Run();
    }

    private static void StartLog()
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Screen Chat");
            Directory.CreateDirectory(folder);

            var path = Path.Combine(folder, "log.txt");
            if (File.Exists(path) && new FileInfo(path).Length > 1_000_000) File.Delete(path);

            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            Trace.Listeners.Add(new TextWriterTraceListener(stream)
            {
                TraceOutputOptions = TraceOptions.DateTime
            });
            Trace.AutoFlush = true;
        }
        catch (IOException)
        {
            // Sem log não é motivo para não abrir
        }
    }
}
