using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Perfil de quem está logado. Pé, posições e atributos ficam nulos até o passo do cadastro ser salvo; a cartinha vem sempre.</summary>
public record PerfilResposta(Guid Id, string Email, bool CadastroCompleto, DadosDoJogador? Dados, PeDominante? PeDominante, Posicoes? Posicoes, Atributos? Atributos, Cartinha Cartinha);

/// <summary>
/// Dados do jogador para mostrar e pré-preencher o passo 1. Vem assim que houver nome (contas antigas já têm);
/// os outros campos ficam null até o passo 1 ser salvo, o que se sabe por cidadeId. Sem apelido, o topo mostra o primeiro nome.
/// nomeNaCarta diz o que a cartinha mostra: o apelido ou o nome (sem apelido, sempre o nome).
/// </summary>
public record DadosDoJogador(string Nome, string? Apelido, DateOnly? DataNascimento, string? Celular, string? Uf, int? CidadeId, string? Cidade, NomeNaCarta NomeNaCarta);

/// <summary>
/// Passo 1 do cadastro (RN02 e RN03). Celular e nome completo não aparecem para outros jogadores.
/// O apelido é opcional, de 2 a 20 caracteres, só letras sem acento, números e _. A cidade vai pelo id do IBGE (GET /estados/{uf}/cidades) e precisa ser da UF.
/// nomeNaCarta é opcional: sem ele, apelido; sem apelido, vale o nome.
/// </summary>
public record DadosPessoais(
    [property: Required(ErrorMessage = "Informe o nome completo."), StringLength(100, MinimumLength = 3, ErrorMessage = "O nome completo precisa ter de 3 a 100 caracteres.")]
    string Nome,
    [property: StringLength(20, MinimumLength = 2, ErrorMessage = "O apelido precisa ter de 2 a 20 caracteres."),
        RegularExpression("^[A-Za-z0-9_]+$", ErrorMessage = "O apelido aceita só letras sem acento, números e _ (sem espaço).")]
    string? Apelido,
    [property: Required(ErrorMessage = "Informe a data de nascimento.")]
    DateOnly? DataNascimento,
    [property: Required(ErrorMessage = "Informe o celular."), RegularExpression(@"^[1-9]{2}9\d{8}$", ErrorMessage = "Celular inválido: use o DDD e os 9 dígitos, só números.")]
    string Celular,
    [property: Required(ErrorMessage = "Informe a UF."), AllowedValues("AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA", "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO", ErrorMessage = "UF inválida.")]
    string Uf,
    [property: Required(ErrorMessage = "Escolha a cidade.")]
    int? CidadeId,
    NomeNaCarta? NomeNaCarta = null) : IValidatableObject
{
    public const int IdadeMinima = 18;

    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (DataNascimento is not { } nascimento)
            yield break;

        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(
            (contexto.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System).GetUtcNow(), Fuso.Brasilia).DateTime);
        if (nascimento > hoje.AddYears(-IdadeMinima))
            yield return new ValidationResult($"É preciso ter {IdadeMinima} anos ou mais.", [nameof(DataNascimento)]);
        else if (nascimento < hoje.AddYears(-120))
            yield return new ValidationResult("Data de nascimento inválida.", [nameof(DataNascimento)]);
    }
}

/// <summary>Passo 2 do cadastro: o pé dominante.</summary>
public record PeDoJogador(
    [property: Required(ErrorMessage = "Escolha o pé dominante.")]
    PeDominante? PeDominante);

/// <summary>Passo 3 do cadastro. Posições do jogador (RN02): a principal é obrigatória e a secundária, opcional e diferente dela.</summary>
public record Posicoes(
    [property: Required(ErrorMessage = "Escolha a posição principal.")]
    Posicao? Principal,
    Posicao? Secundaria) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Secundaria is not null && Secundaria == Principal)
            yield return new ValidationResult("A posição secundária precisa ser diferente da principal.", [nameof(Secundaria)]);
    }
}

/// <summary>
/// Passo 4 do cadastro (RN04): os 7 atributos da carta, de 0 a 5 cada, com soma de no máximo 15
/// (15 passa, 16 é recusado). Editáveis a qualquer momento.
/// </summary>
public record Atributos(
    [property: Required(ErrorMessage = "Informe a velocidade."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Velocidade,
    [property: Required(ErrorMessage = "Informe o chute."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Chute,
    [property: Required(ErrorMessage = "Informe o passe."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Passe,
    [property: Required(ErrorMessage = "Informe o drible."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Drible,
    [property: Required(ErrorMessage = "Informe a defesa."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Defesa,
    [property: Required(ErrorMessage = "Informe o físico."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Fisico,
    [property: Required(ErrorMessage = "Informe o fôlego."), Range(0, Atributos.ValorMaximo, ErrorMessage = "Cada atributo vai de 0 a 5.")] int? Folego) : IValidatableObject
{
    public const int ValorMaximo = 5;
    public const int SomaMaxima = 15;

    public int Soma => (Velocidade ?? 0) + (Chute ?? 0) + (Passe ?? 0) + (Drible ?? 0) + (Defesa ?? 0) + (Fisico ?? 0) + (Folego ?? 0);

    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Soma > SomaMaxima)
            yield return new ValidationResult($"A soma dos atributos é de no máximo {SomaMaxima} pontos.", ["soma"]);
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<Posicao>))]
public enum Posicao { GOL, ZAG, ALA, VOL, MEI, ATA }

[JsonConverter(typeof(JsonStringEnumConverter<PeDominante>))]
public enum PeDominante
{
    [JsonStringEnumMemberName("direito")] Direito,
    [JsonStringEnumMemberName("esquerdo")] Esquerdo,
    [JsonStringEnumMemberName("ambidestro")] Ambidestro,
}

/// <summary>O que a cartinha mostra em destaque: o apelido (padrão) ou o nome completo.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<NomeNaCarta>))]
public enum NomeNaCarta
{
    [JsonStringEnumMemberName("apelido")] Apelido,
    [JsonStringEnumMemberName("nome")] Nome,
}

public static class Fuso
{
    public static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
}
