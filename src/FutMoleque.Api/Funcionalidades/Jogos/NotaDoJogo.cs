namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// A nota que um participante deu a outro numa partida (de meia a 5 estrelas, de meia em meia; vale estrelas x 2). Uma por jogo, avaliador e
/// avaliado: reenviar substitui. Sigilosa: só quem deu vê; o resto só sai somado, na média do resultado publicado.
/// </summary>
public class NotaDoJogo
{
    public Guid JogoId { get; init; }
    public Guid AvaliadorId { get; init; }
    public Guid AvaliadoId { get; init; }
    public decimal Estrelas { get; private set; }

    public void Dar(decimal estrelas) => Estrelas = estrelas;
}
