using System.Diagnostics;
using System.Net.Sockets;

namespace FutMoleque.Api.Infra;

/// <summary>
/// Em Development, sobe o front (Vite do clone futmoleque-web ao lado) junto com a API: F5 ou dotnet run sobem os dois.
/// Se o front parar, a API para também; quando a API para, o front para junto.
/// Se o front já estiver rodando na porta de Front:Url, usa esse. Desligue com Front:IniciarJunto=false.
/// </summary>
public sealed class FrontEmDesenvolvimento(
    IConfiguration configuracao,
    IHostEnvironment ambiente,
    IHostApplicationLifetime ciclo,
    ILogger<FrontEmDesenvolvimento> log) : IHostedService
{
    private readonly Uri urlDoFront = new(configuracao["Front:Url"] ?? throw new InvalidOperationException("Configure Front:Url."));
    private Process? vite;
    private bool parando;

    public static void Registrar(WebApplicationBuilder builder)
    {
        if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue("Front:IniciarJunto", true))
            builder.Services.AddHostedService<FrontEmDesenvolvimento>();
    }

    public async Task StartAsync(CancellationToken cancelamento)
    {
        if (await FrontJaEstaRodando(cancelamento))
        {
            log.LogInformation("Front já está rodando em {Url}.", urlDoFront);
            return;
        }

        var pasta = Path.GetFullPath(configuracao["Front:Pasta"] ?? "../../../futmoleque-web", ambiente.ContentRootPath);
        var viteJs = Path.Combine(pasta, "node_modules", "vite", "bin", "vite.js");
        if (!File.Exists(viteJs))
        {
            Parar($"Não achei o Vite em {viteJs}. Clone o futmoleque-web ao lado do futmoleque-api e rode npm install nele.");
            return;
        }

        vite = new Process { StartInfo = new ProcessStartInfo("node", [viteJs]) { WorkingDirectory = pasta }, EnableRaisingEvents = true };
        vite.Exited += (_, _) => Parar($"O front parou (código {vite.ExitCode}).");
        vite.Start();
        log.LogInformation("Front subindo em {Url}.", urlDoFront);
    }

    public Task StopAsync(CancellationToken cancelamento)
    {
        parando = true;
        if (vite is { HasExited: false }) vite.Kill(entireProcessTree: true);
        return Task.CompletedTask;
    }

    private void Parar(string motivo)
    {
        if (parando) return;
        log.LogCritical("{Motivo} Parando a API: corrija o erro e rode de novo.", motivo);
        Environment.ExitCode = 1;
        ciclo.StopApplication();
    }

    private async Task<bool> FrontJaEstaRodando(CancellationToken cancelamento)
    {
        try
        {
            using var conexao = new TcpClient();
            await conexao.ConnectAsync(urlDoFront.Host, urlDoFront.Port, cancelamento);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
