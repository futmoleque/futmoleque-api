using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Dados comuns do mensal e do avulso (plano em docs/plano-jogos.md da pasta do projeto).
/// No avulso, data é o dia do jogo; no mensal, a data do 1º jogo (o dia da semana sai dela).
/// Horário no fuso do mensal (padrão America/Sao_Paulo). Preços só informativos, em reais.
/// </summary>
public record DadosDoJogo(
    [property: Required(ErrorMessage = "Informe o nome do jogo."), StringLength(60, MinimumLength = 3, ErrorMessage = "O nome do jogo precisa ter de 3 a 60 caracteres.")]
    string Nome,
    [property: Required(ErrorMessage = "Informe o nome da quadra."), StringLength(80, MinimumLength = 2, ErrorMessage = "O nome da quadra precisa ter de 2 a 80 caracteres.")]
    string Local,
    [property: Required(ErrorMessage = "Informe o dia do jogo.")]
    DateOnly? Data,
    [property: Required(ErrorMessage = "Informe o horário de início."), RegularExpression(@"^([01]\d|2[0-3]):[0-5][05]$", ErrorMessage = "Horário inválido: use hh:mm, de 5 em 5 minutos.")]
    string HorarioInicio,
    [property: Required(ErrorMessage = "Escolha a duração."), AllowedValues(45, 60, 90, 120, 150, 180, 210, 240, ErrorMessage = "Duração inválida: de 45 minutos a 4 horas.")]
    int? DuracaoMinutos,
    [property: Required(ErrorMessage = "Escolha o formato."), Range(1, 11, ErrorMessage = "O formato vai de 1x1 a 11x11.")]
    int? JogadoresPorLado,
    [property: Required(ErrorMessage = "Escolha o piso.")]
    Piso? Piso,
    [property: Required(ErrorMessage = "Escolha o gênero.")]
    Genero? Genero,
    [property: Required(ErrorMessage = "Informe o número de vagas."), Range(2, 60, ErrorMessage = "O número de vagas vai de 2 a 60.")]
    int? Vagas,
    [property: Range(typeof(decimal), "0", "9999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Preço inválido.")]
    decimal? PrecoAvulso,
    Intensidade? Intensidade,
    [property: Range(10, 60, ErrorMessage = "A idade vai de 10 a 60+.")]
    int? IdadeMinima,
    [property: Range(10, 60, ErrorMessage = "A idade vai de 10 a 60+.")]
    int? IdadeMaxima) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (IdadeMinima is { } minima && IdadeMaxima is { } maxima && minima > maxima)
            yield return new ValidationResult("A idade mínima precisa ser menor que a máxima.", [nameof(IdadeMinima)]);

        var agora = (contexto.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System).GetUtcNow();
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(agora, Fuso.Brasilia).DateTime);
        if (Data is { } data && data < hoje)
            yield return new ValidationResult("O dia do jogo precisa ser de hoje em diante.", [nameof(Data)]);
    }
}

/// <summary>Criar ou editar um mensal. Ao editar, a data vale a partir do próximo jogo e muda os jogos futuros ainda agendados.</summary>
public record MensalRequisicao(
    [property: Required(ErrorMessage = "Informe os dados do jogo.")]
    DadosDoJogo Jogo,
    [property: Range(typeof(decimal), "0", "9999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Preço inválido.")]
    decimal? PrecoMensal);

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

/// <summary>Mensal na lista da home.</summary>
public record MensalResumo(
    Guid Id, string Nome, string Local, DiaDaSemana DiaDaSemana, string HorarioInicio, int DuracaoMinutos,
    PapelNoMensal MeuPapel, int Mensalistas, JogoResumo? ProximoJogo);

/// <summary>Página do mensal. O código de convite só vem para o organizador. Sempre traz os próximos 4 jogos.</summary>
public record MensalResposta(
    Guid Id, DadosDoJogo Jogo, decimal? PrecoMensal, DiaDaSemana DiaDaSemana, string Fuso,
    string Organizador, PapelNoMensal MeuPapel, int Mensalistas, string? CodigoConvite, JogoResumo[] ProximosJogos);

/// <summary>Jogo em listas (home, mensal). Início e fim em ISO 8601 com o offset do fuso.</summary>
public record JogoResumo(
    Guid Id, Guid? MensalId, string? NomeDoMensal, TipoDeJogo Tipo, string Nome, string Local,
    DateTimeOffset Inicio, DateTimeOffset Fim, SituacaoDoJogo Situacao, int Vagas, int Confirmados, MinhaPresenca? MinhaPresenca);

/// <summary>Página do jogo. O código de convite só vem para o organizador de um avulso solto.</summary>
public record JogoResposta(
    Guid Id, Guid? MensalId, string? NomeDoMensal, TipoDeJogo Tipo, DadosDoJogo Dados,
    DateTimeOffset Inicio, DateTimeOffset Fim, SituacaoDoJogo Situacao, bool SouOrganizador,
    string? CodigoConvite, MinhaPresenca? MinhaPresenca, JogadorNoJogo[] Jogadores);

/// <summary>A presença de quem está logado. posicaoNaEspera só vem na lista de espera (1 = o próximo a entrar).</summary>
public record MinhaPresenca(RespostaDePresenca Resposta, int? PosicaoNaEspera);

/// <summary>Jogador convidado para o jogo. Nome de exibição: apelido, senão o primeiro nome.</summary>
public record JogadorNoJogo(Guid Id, string Nome, Posicao? Posicao, OrigemNoJogo Origem, RespostaDePresenca Resposta, int? PosicaoNaEspera);

/// <summary>Mensalista. Nome de exibição: apelido, senão o primeiro nome.</summary>
public record MembroDoMensal(Guid Id, string Nome, Posicao? Posicao, PapelNoMensal Papel);

/// <summary>Código legível (ex.: PDA-7K3Q); o link é {Front:Url}/convite/{codigo}.</summary>
public record CodigoDeConvite(string Codigo);

/// <summary>Prévia do convite, para quem abre o link. Inicio só no avulso; diaDaSemana e horarioInicio só no mensal.</summary>
public record ConviteResposta(
    string Codigo, TipoDeJogo Tipo, Guid Id, string Nome, string Local, string Organizador,
    DiaDaSemana? DiaDaSemana, string? HorarioInicio, DateTimeOffset? Inicio, int Participantes, bool JaParticipo);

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

[JsonConverter(typeof(JsonStringEnumConverter<Genero>))]
public enum Genero
{
    [JsonStringEnumMemberName("masculino")] Masculino,
    [JsonStringEnumMemberName("feminino")] Feminino,
    [JsonStringEnumMemberName("misto")] Misto,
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
public enum SituacaoDoJogo
{
    [JsonStringEnumMemberName("agendado")] Agendado,
    [JsonStringEnumMemberName("cancelado")] Cancelado,
}

[JsonConverter(typeof(JsonStringEnumConverter<PapelNoMensal>))]
public enum PapelNoMensal
{
    [JsonStringEnumMemberName("organizador")] Organizador,
    [JsonStringEnumMemberName("mensalista")] Mensalista,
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
