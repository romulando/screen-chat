using System.Diagnostics;
using System.Windows;
using Velopack;
using Velopack.Sources;

namespace ScreenChat.Services;

public static class Updater
{
    /// <summary>Repositório público cujas Releases entregam as atualizações.</summary>
    public const string RepositoryUrl = "https://github.com/romulando/screen-chat";

    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(5);

    /// <param name="beforeRestart">Chamado antes de reiniciar, para salvar o estado.</param>
    public static async Task CheckAsync(Action beforeRestart)
    {
        await Task.Delay(StartupDelay);

        UpdateManager manager;
        UpdateInfo? update;
        try
        {
            manager = new UpdateManager(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));

            // Rodando pelo código ou fora do instalador não há o que atualizar
            if (!manager.IsInstalled) return;

            update = await manager.CheckForUpdatesAsync();
        }
        catch (Exception error)
        {
            // Sem internet ou sem release ainda: não incomoda quem está transmitindo
            Trace.TraceWarning($"Verificação de atualização: {error.Message}");
            return;
        }

        if (update is null) return;

        var version = update.TargetFullRelease.Version;
        if (!Ask("Atualização Disponível", $"A versão {version} está disponível. Deseja baixar agora?")) return;

        try
        {
            await manager.DownloadUpdatesAsync(update);
        }
        catch (Exception error)
        {
            Show("Erro de Atualização", $"Não foi possível baixar a atualização: {error.Message}",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (!Ask("Atualização Baixada", "A atualização foi baixada. Reiniciar agora para aplicar?")) return;

        beforeRestart();
        manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
    }

    private static bool Ask(string title, string message) =>
        Show(title, message, MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes;

    private static MessageBoxResult Show(string title, string message, MessageBoxButton buttons, MessageBoxImage image)
    {
        // Dono invisível e no topo, senão a caixa pode nascer atrás do overlay ou do jogo
        var owner = new Window
        {
            Width = 0,
            Height = 0,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        owner.Show();
        try
        {
            return MessageBox.Show(owner, message, title, buttons, image);
        }
        finally
        {
            owner.Close();
        }
    }
}
