using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Campos que o avulso, o jogo e o mensal informam iguais (validados no record de cada um).</summary>
public interface ICamposDoJogo
{
    string Nome { get; }
    string Local { get; }
    int? DuracaoMinutos { get; }
    int? JogadoresPorLado { get; }
    Piso? Piso { get; }
    int? Vagas { get; }
    decimal? PrecoAvulso { get; }
    Intensidade? Intensidade { get; }
}

/// <summary>
/// Dados do avulso e do jogo (plano em docs/plano-jogos.md da pasta do projeto): data é o dia do jogo.
/// Horário no fuso do jogo (padrão America/Sao_Paulo). Preços só informativos, em reais.
/// </summary>
public record DadosDoJogo(
    [property: Required(ErrorMessage = "Informe o nome do jogo."), StringLength(60, MinimumLength = 3, ErrorMessage = "O nome do jogo precisa ter de 3 a 60 caracteres.")]
    string Nome,
    [property: Required(ErrorMessage = "Informe o nome da quadra."), StringLength(80, MinimumLength = 2, ErrorMessage = "O nome da quadra precisa ter de 2 a 80 caracteres.")]
    string Local,
    [property: Required(ErrorMessage = "Informe o dia do jogo.")]
    DateOnly? Data,
    [property: Required(ErrorMessage = "Informe o horário de início."), RegularExpression(Agenda.FormatoDoHorario, ErrorMessage = Agenda.HorarioInvalido)]
    string HorarioInicio,
    [property: Required(ErrorMessage = "Escolha a duração."), AllowedValues(45, 60, 90, 120, 150, 180, 210, 240, ErrorMessage = "Duração inválida: de 45 minutos a 4 horas.")]
    int? DuracaoMinutos,
    [property: Required(ErrorMessage = "Escolha o formato."), Range(1, 11, ErrorMessage = "O formato vai de 1x1 a 11x11.")]
    int? JogadoresPorLado,
    [property: Required(ErrorMessage = "Escolha o piso.")]
    Piso? Piso,
    [property: Required(ErrorMessage = "Informe o número de vagas."), Range(2, 60, ErrorMessage = "O número de vagas vai de 2 a 60.")]
    int? Vagas,
    [property: Range(typeof(decimal), "0", "9999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Preço inválido.")]
    decimal? PrecoAvulso,
    Intensidade? Intensidade) : ICamposDoJogo, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Data is { } data && data < Agenda.Hoje(contexto))
            yield return new ValidationResult("O dia do jogo precisa ser de hoje em diante.", [nameof(Data)]);
    }
}

/// <summary>
/// Criar ou editar um mensal: de 1 a 7 jogos por semana (horarios), todos com a mesma duração.
/// vagas é o padrão de cada jogo. Ao editar, os jogos futuros ainda agendados seguem os dados novos, menos as vagas do jogo
/// que já tinha um número próprio; o horário mandado com o id mantém os jogos (e a presença).
/// </summary>
public record MensalRequisicao(
    [property: Required(ErrorMessage = "Informe o nome do jogo."), StringLength(60, MinimumLength = 3, ErrorMessage = "O nome do jogo precisa ter de 3 a 60 caracteres.")]
    string Nome,
    [property: Required(ErrorMessage = "Informe o nome da quadra."), StringLength(80, MinimumLength = 2, ErrorMessage = "O nome da quadra precisa ter de 2 a 80 caracteres.")]
    string Local,
    [property: Required(ErrorMessage = "Escolha a duração."), AllowedValues(45, 60, 90, 120, 150, 180, 210, 240, ErrorMessage = "Duração inválida: de 45 minutos a 4 horas.")]
    int? DuracaoMinutos,
    [property: Required(ErrorMessage = "Escolha o formato."), Range(1, 11, ErrorMessage = "O formato vai de 1x1 a 11x11.")]
    int? JogadoresPorLado,
    [property: Required(ErrorMessage = "Escolha o piso.")]
    Piso? Piso,
    [property: Required(ErrorMessage = "Informe o número de vagas."), Range(2, 60, ErrorMessage = "O número de vagas vai de 2 a 60.")]
    int? Vagas,
    [property: Range(typeof(decimal), "0", "9999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Preço inválido.")]
    decimal? PrecoAvulso,
    [property: Range(typeof(decimal), "0", "9999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Preço inválido.")]
    decimal? PrecoMensal,
    Intensidade? Intensidade,
    [property: Required(ErrorMessage = "Informe os horários dos jogos."), Length(1, 7, ErrorMessage = "O mensal tem de 1 a 7 jogos por semana.")]
    HorarioRequisicao[] Horarios) : ICamposDoJogo, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (DuracaoMinutos is { } duracao && Horarios is not null)
            foreach (var indice in Agenda.HorariosQueCruzam(Horarios, duracao))
                yield return new ValidationResult(
                    "Dois jogos no mesmo dia não podem se cruzar.", [$"{nameof(Horarios)}[{indice}].{nameof(HorarioRequisicao.HorarioInicio)}"]);
    }
}

/// <summary>Um jogo da semana do mensal. Ao editar, mande o id do horário que já existe para manter os jogos dele.</summary>
public record HorarioRequisicao(
    Guid? Id,
    [property: Required(ErrorMessage = "Escolha o dia da semana.")]
    DiaDaSemana? DiaDaSemana,
    [property: Required(ErrorMessage = "Informe o horário de início."), RegularExpression(Agenda.FormatoDoHorario, ErrorMessage = Agenda.HorarioInvalido)]
    string HorarioInicio);

/// <summary>Um jogo da semana do mensal, como está salvo.</summary>
public record HorarioDoMensal(Guid Id, DiaDaSemana DiaDaSemana, string HorarioInicio);

/// <summary>Dia da semana para o select (domingo a sábado).</summary>
public record DiaDaSemanaResposta(DiaDaSemana DiaDaSemana, string Nome);

/// <summary>Criar um avulso: solto (sem mensalId) ou de um mensal (só o organizador; não pode cruzar o horário de um jogo do mensal).</summary>
public record AvulsoRequisicao(
    Guid? MensalId,
    [property: Required(ErrorMessage = "Informe os dados do jogo.")]
    DadosDoJogo Jogo);

/// <summary>Editar um jogo (do mensal ou avulso). Só jogo agendado; a regra de conflito vale para o avulso de um mensal.</summary>
public record JogoRequisicao(
    [property: Required(ErrorMessage = "Informe os dados do jogo.")]
    DadosDoJogo Jogo);

/// <summary>Resposta de presença: só vou ou naoVou.</summary>
public record PresencaRequisicao(
    [property: Required(ErrorMessage = "Escolha Vou ou Não vou."), AllowedValues(RespostaDePresenca.Vou, RespostaDePresenca.NaoVou, ErrorMessage = "Escolha Vou ou Não vou.")]
    RespostaDePresenca? Resposta);

/// <summary>Mensal na lista da home, com os horários por dia da semana e início.</summary>
public record MensalResumo(
    Guid Id, string Nome, string Local, HorarioDoMensal[] Horarios, int DuracaoMinutos,
    PapelNoMensal MeuPapel, int Mensalistas, JogoResumo? ProximoJogo);

/// <summary>
/// Página do mensal, com os campos do corpo (preenchem o formulário de edição).
/// O código de convite vem para todo admin (organizador ou administrador). proximoJogo: o próximo que não terminou (agendado ou rolando);
/// ultimosJogos: as 5 últimas partidas que já terminaram, da mais recente para a mais antiga (cancelados ficam de fora).
/// </summary>
public record MensalResposta(
    Guid Id, string Nome, string Local, int DuracaoMinutos, int JogadoresPorLado, Piso Piso, int Vagas,
    decimal? PrecoAvulso, decimal? PrecoMensal, Intensidade? Intensidade, HorarioDoMensal[] Horarios, string Fuso,
    string Organizador, PapelNoMensal MeuPapel, bool SouAdministrador, int Mensalistas, string? CodigoConvite,
    JogoResumo? ProximoJogo, JogoResumo[] UltimosJogos);

/// <summary>
/// Jogo em listas (home, mensal). Início e fim em ISO 8601 com o offset do fuso; fim = encerradoEm quando a partida foi encerrada.
/// avaliacao e jaAvaliei servem ao cartão "Avalie até ..." (jaAvaliei: mandei as notas de todos os outros participantes).
/// souAdministrador: organizador ou administrador; souParticipante: confirmado, fora da espera.
/// </summary>
public record JogoResumo(
    Guid Id, Guid? MensalId, string? NomeDoMensal, TipoDeJogo Tipo, string Nome, string Local,
    DateTimeOffset Inicio, DateTimeOffset Fim, SituacaoDoJogo Situacao, int Vagas, int Confirmados, MinhaPresenca? MinhaPresenca,
    AvaliacaoDoJogo Avaliacao, bool JaAvaliei, bool SouAdministrador, bool SouParticipante);

/// <summary>
/// Página do jogo. souAdministrador: organizador ou administrador (no jogo de mensal valem os admins do mensal).
/// O código de convite só vem para os admins de um avulso solto. fim = encerradoEm quando a partida foi encerrada.
/// precoMensal: o do mensal, só no jogo de mensal.
/// </summary>
public record JogoResposta(
    Guid Id, Guid? MensalId, string? NomeDoMensal, TipoDeJogo Tipo, DadosDoJogo Dados,
    DateTimeOffset Inicio, DateTimeOffset Fim, SituacaoDoJogo Situacao, bool SouOrganizador, bool SouAdministrador,
    DateTimeOffset? EncerradoEm, AvaliacaoDoJogo Avaliacao,
    string? CodigoConvite, MinhaPresenca? MinhaPresenca, JogadorNoJogo[] Jogadores,
    OrganizadorDoJogo Organizador, decimal? PrecoMensal);

/// <summary>Quem organiza o jogo (no jogo de mensal, o organizador do mensal). avaliacoes: quantas ele tem, dos jogos já publicados.</summary>
public record OrganizadorDoJogo(Guid Id, string Nome, int Avaliacoes);

/// <summary>A presença de quem está logado. posicaoNaEspera só vem na lista de espera (1 = o próximo a entrar).</summary>
public record MinhaPresenca(RespostaDePresenca Resposta, int? PosicaoNaEspera);

/// <summary>Jogador convidado para o jogo. Nome de exibição: apelido, senão o primeiro nome. administrador: admin do jogo (o organizador também).
/// fotoAtualizadaEm: nulo sem foto (os bytes em GET /jogadores/{id}/foto). semConta: um admin inseriu, sem conta no app.
/// time: de 1 a 6, nulo sem time.</summary>
public record JogadorNoJogo(
    Guid Id, string Nome, Posicao? Posicao, OrigemNoJogo Origem, RespostaDePresenca Resposta, int? PosicaoNaEspera, bool Administrador,
    string NomeCompleto, DateTimeOffset? FotoAtualizadaEm, bool SemConta, int? Time);

/// <summary>Mensalista. Nome de exibição: apelido, senão o primeiro nome. fotoAtualizadaEm: nulo sem foto.</summary>
public record MembroDoMensal(Guid Id, string Nome, Posicao? Posicao, PapelNoMensal Papel, string NomeCompleto, DateTimeOffset? FotoAtualizadaEm);

/// <summary>Código legível (ex.: PDA-7K3Q); o link é {Front:Url}/convite/{codigo}.</summary>
public record CodigoDeConvite(string Codigo);

/// <summary>
/// Prévia do convite, para quem abre o link. Inicio só no avulso. No mensal, horarios, e diaDaSemana e horarioInicio
/// com o 1º deles (por dia e hora).
/// </summary>
public record ConviteResposta(
    string Codigo, TipoDeJogo Tipo, Guid Id, string Nome, string Local, string Organizador,
    DiaDaSemana? DiaDaSemana, string? HorarioInicio, DateTimeOffset? Inicio, int Participantes, bool JaParticipo,
    HorarioDoMensal[]? Horarios);

/// <summary>Para onde ir depois de entrar: a página do mensal ou a do avulso.</summary>
public record ConviteAceito(TipoDeJogo Tipo, Guid Id);

[JsonConverter(typeof(JsonStringEnumConverter<Piso>))]
public enum Piso
{
    [JsonStringEnumMemberName("society")] Society,
    [JsonStringEnumMemberName("salao")] Salao,
    [JsonStringEnumMemberName("grama")] Grama,
    [JsonStringEnumMemberName("areia")] Areia,
    [JsonStringEnumMemberName("terra")] Terra,
}

[JsonConverter(typeof(JsonStringEnumConverter<Intensidade>))]
public enum Intensidade
{
    [JsonStringEnumMemberName("disputado")] Disputado,
    [JsonStringEnumMemberName("moderado")] Moderado,
    [JsonStringEnumMemberName("lazer")] Lazer,
}

[JsonConverter(typeof(JsonStringEnumConverter<DiaDaSemana>))]
public enum DiaDaSemana
{
    [JsonStringEnumMemberName("domingo")] Domingo,
    [JsonStringEnumMemberName("segunda")] Segunda,
    [JsonStringEnumMemberName("terca")] Terca,
    [JsonStringEnumMemberName("quarta")] Quarta,
    [JsonStringEnumMemberName("quinta")] Quinta,
    [JsonStringEnumMemberName("sexta")] Sexta,
    [JsonStringEnumMemberName("sabado")] Sabado,
}

[JsonConverter(typeof(JsonStringEnumConverter<TipoDeJogo>))]
public enum TipoDeJogo
{
    [JsonStringEnumMemberName("mensal")] Mensal,
    [JsonStringEnumMemberName("avulso")] Avulso,
}

[JsonConverter(typeof(JsonStringEnumConverter<SituacaoDoJogo>))]
/// <summary>
/// Calculada pelo relógio, sem tarefa agendada: agendado antes do início, emAndamento do início até o fim, finalizado depois
/// do fim; cancelado vale sempre. No banco só ficam agendado e cancelado.
/// </summary>
public enum SituacaoDoJogo
{
    [JsonStringEnumMemberName("agendado")] Agendado,
    [JsonStringEnumMemberName("cancelado")] Cancelado,
    [JsonStringEnumMemberName("emAndamento")] EmAndamento,
    [JsonStringEnumMemberName("finalizado")] Finalizado,
}

[JsonConverter(typeof(JsonStringEnumConverter<PapelNoMensal>))]
public enum PapelNoMensal
{
    [JsonStringEnumMemberName("organizador")] Organizador,
    [JsonStringEnumMemberName("mensalista")] Mensalista,
    [JsonStringEnumMemberName("administrador")] Administrador,
}

[JsonConverter(typeof(JsonStringEnumConverter<OrigemNoJogo>))]
public enum OrigemNoJogo
{
    [JsonStringEnumMemberName("organizador")] Organizador,
    [JsonStringEnumMemberName("mensalista")] Mensalista,
    [JsonStringEnumMemberName("convidado")] Convidado,
}

[JsonConverter(typeof(JsonStringEnumConverter<RespostaDePresenca>))]
public enum RespostaDePresenca
{
    [JsonStringEnumMemberName("pendente")] Pendente,
    [JsonStringEnumMemberName("vou")] Vou,
    [JsonStringEnumMemberName("naoVou")] NaoVou,
}
