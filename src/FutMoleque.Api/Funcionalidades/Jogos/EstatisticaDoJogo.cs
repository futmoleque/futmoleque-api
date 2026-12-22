namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Os números de um jogador numa partida (uma linha por jogo e jogador). Vale a última gravação.</summary>
public class EstatisticaDoJogo
{
    public Guid JogoId { get; init; }
    public Guid UsuarioId { get; init; }
    public int Gols { get; private set; }
    public int Assistencias { get; private set; }
    public int Defesas { get; private set; }
    public int Desarmes { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }

    /// <summary>Grava as quatro estatísticas (já validadas de 0 a 30), substituindo as anteriores.</summary>
    public void Lancar(EstatisticasRequisicao estatisticas, DateTimeOffset agora)
    {
        Gols = estatisticas.Gols!.Value;
        Assistencias = estatisticas.Assistencias!.Value;
        Defesas = estatisticas.Defesas!.Value;
        Desarmes = estatisticas.Desarmes!.Value;
        AtualizadoEm = agora.ToUniversalTime();
    }
}
