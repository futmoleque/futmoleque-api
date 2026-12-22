namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// A nota que um participante deu a outro numa partida (1 a 5 estrelas; vale estrelas x 2). Uma por jogo, avaliador e
/// avaliado: reenviar substitui. Sigilosa: só quem deu vê; o resto só sai somado, na média do resultado publicado.
/// </summary>
public class NotaDoJogo
{
    public Guid JogoId { get; init; }
    public Guid AvaliadorId { get; init; }
    public Guid AvaliadoId { get; init; }
    public int Estrelas { get; private set; }
    /// <summary>Quando a nota foi dada (reenviada, passa a ser o momento do reenvio).</summary>
    public DateTimeOffset CriadoEm { get; private set; }

    public void Dar(int estrelas, DateTimeOffset agora)
    {
        Estrelas = estrelas;
        CriadoEm = agora.ToUniversalTime();
    }
}
