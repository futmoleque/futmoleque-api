using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Pedido para entrar num mensal ou num avulso solto (só um dos dois ids). Só os admins veem, e a primeira resposta vale:
/// a situação é conferida ao salvar, então quem responder depois recebe 409.
/// </summary>
public class Solicitacao
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? MensalId { get; init; }
    public Mensal? Mensal { get; init; }
    public Guid? JogoId { get; init; }
    public Jogo? Jogo { get; init; }
    public Guid UsuarioId { get; init; }
    public Usuario Usuario { get; init; } = null!;
    public SituacaoDaSolicitacao Situacao { get; private set; } = SituacaoDaSolicitacao.Pendente;
    /// <summary>O admin que respondeu; vazio se a pessoa entrou por outro caminho (convite ou adicionada por um admin).</summary>
    public Guid? RespondidaPorId { get; private set; }

    public bool Pendente => Situacao == SituacaoDaSolicitacao.Pendente;

    public void Responder(SituacaoDaSolicitacao resposta, Guid? adminId)
    {
        Situacao = resposta;
        RespondidaPorId = adminId;
    }
}

public enum SituacaoDaSolicitacao
{
    Pendente,
    Aceita,
    Recusada,
}
