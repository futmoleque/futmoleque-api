using System.ComponentModel.DataAnnotations;
using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Pelada achada na busca. horarios só no mensal; inicio só no avulso. participo: já estou nela; jaPedi: pedido pendente.</summary>
public record PeladaEncontrada(
    TipoDeJogo Tipo, Guid Id, string Nome, string Local, string Organizador, HorarioDoMensal[]? Horarios, DateTimeOffset? Inicio,
    int Participantes, bool Participo, bool JaPedi);

/// <summary>Pedir para entrar num mensal ou num avulso solto (id que veio da busca).</summary>
public record SolicitacaoRequisicao(
    [property: Required(ErrorMessage = "Informe o tipo da pelada.")]
    TipoDeJogo? Tipo,
    [property: Required(ErrorMessage = "Informe a pelada.")]
    Guid? PeladaId);

/// <summary>Pedido pendente, só para os admins da pelada. jogador: apelido, senão o primeiro nome.</summary>
public record SolicitacaoResposta(
    Guid Id, TipoDeJogo Tipo, Guid PeladaId, string NomeDaPelada, Guid JogadorId, string Jogador, Posicao? Posicao);
