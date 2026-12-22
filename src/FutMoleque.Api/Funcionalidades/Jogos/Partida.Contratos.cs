using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

// Contrato da partida (Issue #55): administradores, súmula, avaliação e ranking. Regras em docs/contrato-partida.md.

/// <summary>Jogador achado pela busca (só contas com cadastro completo). Nome: apelido, senão o primeiro nome. Nunca o e-mail.</summary>
public record JogadorEncontrado(Guid UsuarioId, string Nome, string NomeCompleto, Posicao? Posicao);

/// <summary>Os administradores escolhidos (substitui a lista). O organizador é sempre admin, mandado ou não.</summary>
public record AdministradoresRequisicao(
    [property: Required(ErrorMessage = "Informe os administradores.")]
    Guid[] UsuarioIds);

/// <summary>Jogador a adicionar (mensal ou jogo).</summary>
public record JogadorRequisicao(
    [property: Required(ErrorMessage = "Escolha o jogador.")]
    Guid? UsuarioId);

/// <summary>Jogadores a convidar para o jogo, de uma vez.</summary>
public record ConvidadosRequisicao(
    [property: Required(ErrorMessage = "Escolha os jogadores."), Length(1, 20, ErrorMessage = "Convide de 1 a 20 jogadores por vez.")]
    Guid[] UsuarioIds);

/// <summary>
/// Quem joga e não está no app (Issue #71): só o nome e a posição. O mesmo nome (sem diferença de acento e maiúsculas) no mesmo
/// mensal é a mesma pessoa.
/// </summary>
public record JogadorSemContaRequisicao(
    [property: Required(ErrorMessage = "Informe o nome."), StringLength(Usuario.MaximoDoNomeSemConta, MinimumLength = Usuario.MinimoDoNomeSemConta, ErrorMessage = "O nome precisa ter de 2 a 40 caracteres."),
        RegularExpression(@"^\P{Cc}+$", ErrorMessage = "Nome inválido.")]
    string Nome,
    [property: Required(ErrorMessage = "Escolha a posição.")]
    Posicao? Posicao) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Usuario.SemEspacosSobrando(Nome).Length < Usuario.MinimoDoNomeSemConta)
            yield return new ValidationResult("O nome precisa ter de 2 a 40 caracteres.", [nameof(Nome)]);
    }
}

/// <summary>Sugestão: alguém sem conta que está em outro jogo deste mensal e não está neste.</summary>
public record JogadorSemConta(Guid UsuarioId, string Nome, Posicao Posicao);

/// <summary>Em quantos times dividir os confirmados.</summary>
public record SorteioRequisicao(
    [property: Required(ErrorMessage = "Escolha quantos times."), Range(2, Jogo.MaximoDeTimes, ErrorMessage = "De 2 a 6 times.")]
    int? Quantidade);

/// <summary>O sorteio, sem gravar: quem confirma manda no PUT. Nunca traz a média usada para equilibrar.</summary>
public record TimesSorteados(TimeSorteado[] Times);

/// <summary>Um time do sorteio. numero: de 1 em diante (Time A, B, C...).</summary>
public record TimeSorteado(int Numero, Guid[] Jogadores);

/// <summary>Os times do jogo, na ordem (o 1º é o time 1). Substitui os que havia; lista vazia desfaz. Confirmado fora da lista fica sem time.</summary>
public record TimesRequisicao(
    [property: Required(ErrorMessage = "Informe os times."), Length(0, Jogo.MaximoDeTimes, ErrorMessage = "No máximo 6 times.")]
    TimeRequisicao[] Times);

/// <summary>Quem joga no time (só confirmados, cada um num time só).</summary>
public record TimeRequisicao(
    [property: Required(ErrorMessage = "Informe os jogadores do time.")]
    Guid[] Jogadores);

/// <summary>As quatro estatísticas de um jogador na partida, cada uma de 0 a 30.</summary>
public record EstatisticasRequisicao(
    [property: Required(ErrorMessage = "Informe os gols."), Range(0, 30, ErrorMessage = "Os gols vão de 0 a 30.")]
    int? Gols,
    [property: Required(ErrorMessage = "Informe as assistências."), Range(0, 30, ErrorMessage = "As assistências vão de 0 a 30.")]
    int? Assistencias,
    [property: Required(ErrorMessage = "Informe as defesas."), Range(0, 30, ErrorMessage = "As defesas vão de 0 a 30.")]
    int? Defesas,
    [property: Required(ErrorMessage = "Informe os desarmes."), Range(0, 30, ErrorMessage = "Os desarmes vão de 0 a 30.")]
    int? Desarmes);

/// <summary>Estatísticas como estão salvas (sem lançamento, tudo 0).</summary>
public record Estatisticas(int Gols, int Assistencias, int Defesas, int Desarmes);

/// <summary>Linha da súmula: um participante (confirmado) e as estatísticas dele. avaliou: mandou as notas de todos os outros.
/// time: de 1 a 6, nulo sem time.</summary>
public record EstatisticaDoJogador(
    Guid UsuarioId, string Nome, Posicao? Posicao, int Gols, int Assistencias, int Defesas, int Desarmes, bool Avaliou,
    string NomeCompleto, DateTimeOffset? FotoAtualizadaEm, bool SemConta, int? Time);

/// <summary>Nota de meia a 5 estrelas, de meia em meia, para outro participante.</summary>
public record NotaRequisicao(
    [property: Required(ErrorMessage = "Escolha o jogador.")]
    Guid? UsuarioId,
    [property: Required(ErrorMessage = "Dê de meia a 5 estrelas."), Range(0.5, 5, ErrorMessage = "Dê de meia a 5 estrelas."),
        DeMeiaEmMeia(ErrorMessage = "A nota vai de meia em meia estrela.")]
    decimal? Estrelas);

/// <summary>Só números inteiros ou com meio (3 ou 3,5).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DeMeiaEmMeiaAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) => value is not decimal numero || numero * 2 == decimal.Truncate(numero * 2);
}

/// <summary>Como foi o jogo para quem jogou: avalia o organizador (que nunca sabe de quem veio).</summary>
public record ExperienciaRequisicao(
    [property: Required(ErrorMessage = "Escolha Positiva ou Negativa.")]
    bool? Positiva,
    [property: StringLength(ExperienciaDoJogo.TamanhoDoComentario, ErrorMessage = "O comentário vai até 280 caracteres.")]
    string? Comentario = null);

/// <summary>
/// A avaliação de um participante: as próprias estatísticas, as notas que ele dá aos outros e, se quiser, a experiência
/// (sem ela, a gravada fica; o organizador não manda).
/// </summary>
public record AvaliacaoRequisicao(
    [property: Required(ErrorMessage = "Informe as suas estatísticas.")]
    EstatisticasRequisicao Estatisticas,
    [property: Required(ErrorMessage = "Informe as notas.")]
    NotaRequisicao[] Notas,
    ExperienciaRequisicao? Experiencia = null);

/// <summary>Uma nota que eu dei (nunca vem nota dada por outro).</summary>
public record MinhaNota(Guid UsuarioId, decimal Estrelas);

/// <summary>A experiência que eu mandei.</summary>
public record MinhaExperiencia(bool Positiva, string? Comentario);

/// <summary>
/// O que acharam dos jogos que essa pessoa organizou (só os com ranking publicado). Comentários dos jogos mais novos primeiro, até
/// 50. Sigilo: nunca diz quem escreveu.
/// </summary>
public record AvaliacoesDoOrganizador(string Nome, int Positivas, int Negativas, ComentarioDoOrganizador[] Comentarios);

/// <summary>Um comentário, sem o autor. jogo: o nome do jogo; data: o dia do jogo.</summary>
public record ComentarioDoOrganizador(bool Positiva, string Comentario, string Jogo, DateOnly Data);

/// <summary>
/// Fase e prazos. votacaoAbreEm: quando a votação abre ou abriu (nulo antes do fim do jogo). terminaEm: a votação + 24 h (nulo antes
/// dela). publicadaEm: quando o ranking saiu.
/// </summary>
public record AvaliacaoDoJogo(FaseDaAvaliacao Fase, DateTimeOffset? VotacaoAbreEm, DateTimeOffset? TerminaEm, DateTimeOffset? PublicadaEm);

/// <summary>Participante da avaliação (confirmado no fim do jogo). souEu marca quem está logado. semConta: recebe nota, mas não avalia.</summary>
public record ParticipanteDaAvaliacao(Guid UsuarioId, string Nome, Posicao? Posicao, bool Avaliou, bool SouEu,
    string NomeCompleto, DateTimeOffset? FotoAtualizadaEm, bool SemConta);

/// <summary>
/// Avaliação vista por quem está logado. minhasEstatisticas, minhasNotas e minhaExperiencia só para participante.
/// avaliadores: os participantes com conta, o total de "avaliacoes de avaliadores"; quem não tem conta não entra em quemNaoAvaliou.
/// podeEncerrar: sou admin, a votação está aberta e todos os que têm conta votaram.
/// Sigilo: nenhuma nota dada por outro vem aqui, nem para admin.
/// </summary>
public record AvaliacaoResposta(
    FaseDaAvaliacao Fase, DateTimeOffset? VotacaoAbreEm, DateTimeOffset? TerminaEm, DateTimeOffset? PublicadaEm, bool SouParticipante, bool JaAvaliei,
    Estatisticas? MinhasEstatisticas, MinhaNota[] MinhasNotas, ParticipanteDaAvaliacao[] Participantes,
    int Avaliacoes, string[] QuemNaoAvaliou, MinhaExperiencia? MinhaExperiencia, int Avaliadores, bool PodeEncerrar);

/// <summary>Uma linha de um ranking. valor: a nota (uma casa) ou a estatística. posicaoEmCampo: a posição principal.
/// cartaBase: a categoria da cartinha do jogador (define a inform do melhor da partida); nula para quem não tem conta.</summary>
public record LinhaDoRanking(int Posicao, Guid UsuarioId, string Nome, Posicao? PosicaoEmCampo, decimal Valor,
    string NomeCompleto, DateTimeOffset? FotoAtualizadaEm, bool SemConta, CategoriaDaCartinha? CartaBase);

/// <summary>Os cinco rankings. Nota só com quem recebeu nota; os outros com todos os participantes.</summary>
public record Rankings(
    LinhaDoRanking[] Nota, LinhaDoRanking[] Gols, LinhaDoRanking[] Assistencias, LinhaDoRanking[] Defesas, LinhaDoRanking[] Desarmes);

/// <summary>
/// Ranking do ano ou de um mês de um mensal: a nota é a média das notas das partidas e as outras listas somam. partidas: quantas
/// contaram. mes: de 1 a 12, nulo no ranking do ano.
/// </summary>
public record RankingDoAno(int Ano, int Partidas, Rankings Rankings, int? Mes);

/// <summary>Um destaque da partida. cartaBase: como na linha do ranking.</summary>
public record Destaque(
    Guid UsuarioId, string Nome, decimal Valor, string NomeCompleto, Posicao? PosicaoEmCampo, DateTimeOffset? FotoAtualizadaEm, bool SemConta,
    CategoriaDaCartinha? CartaBase);

/// <summary>Destaques; nulo quando ninguém tem (estatística zerada, sem notas, Bola Bucha com menos de 3 notas).</summary>
public record Destaques(
    Destaque? MelhorDaPartida, Destaque? Artilheiro, Destaque? Garcom, Destaque? Paredao, Destaque? Xerife, Destaque? BolaBucha);

/// <summary>A nota (média das recebidas, uma casa; nula sem notas) e as estatísticas de quem está logado.</summary>
public record MeuResultado(decimal? Nota, Estatisticas Estatisticas);

/// <summary>Resultado publicado. meuResultado só para participante. avaliadores: os participantes com conta.</summary>
public record ResultadoResposta(
    DateTimeOffset PublicadaEm, Rankings Rankings, Destaques Destaques, MeuResultado? MeuResultado,
    int Avaliacoes, int Participantes, int NaoForam, string[] QuemNaoAvaliou, int Avaliadores);

/// <summary>
/// aguardando: antes do fim do jogo; lancamento: os admins fecham as estatísticas (até 1 h 30 min depois do fim); aberta: a votação,
/// por até 24 h; encerrada: um admin finalizou a votação (o ranking ainda não saiu); publicada: o ranking saiu (por um admin ou
/// sozinho 24 h depois do início da votação). Calculada pelo relógio, sem tarefa agendada.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<FaseDaAvaliacao>))]
public enum FaseDaAvaliacao
{
    [JsonStringEnumMemberName("aguardando")] Aguardando,
    [JsonStringEnumMemberName("lancamento")] Lancamento,
    [JsonStringEnumMemberName("aberta")] Aberta,
    [JsonStringEnumMemberName("encerrada")] Encerrada,
    [JsonStringEnumMemberName("publicada")] Publicada,
}
