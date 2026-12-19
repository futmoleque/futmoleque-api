namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Quem mandou a avaliação de uma partida (uma linha por jogo e participante; reenviar atualiza o momento).
/// "Avaliou" = mandou e deu nota a todos os outros participantes (regra em QuemAvaliou).
/// </summary>
public class AvaliacaoEnviada
{
    public Guid JogoId { get; init; }
    public Guid UsuarioId { get; init; }
    public DateTimeOffset EnviadaEm { get; set; }
}
