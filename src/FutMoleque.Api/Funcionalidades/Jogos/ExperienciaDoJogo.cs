namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Como foi o jogo para um participante (uma linha por jogo e jogador; reenviar substitui). Avalia o organizador e é sigilosa: só
/// quem escreveu vê a própria; para os outros sai sem o autor, depois do ranking publicado.
/// </summary>
public class ExperienciaDoJogo
{
    public const int TamanhoDoComentario = 280;

    public Guid JogoId { get; init; }
    public Guid UsuarioId { get; init; }
    public bool Positiva { get; private set; }
    public string? Comentario { get; private set; }

    /// <summary>Grava a experiência já validada, substituindo a anterior inteira. Comentário em branco vira nulo.</summary>
    public void Contar(ExperienciaRequisicao experiencia)
    {
        Positiva = experiencia.Positiva!.Value;
        Comentario = string.IsNullOrWhiteSpace(experiencia.Comentario) ? null : experiencia.Comentario.Trim();
    }
}
