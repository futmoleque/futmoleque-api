using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Perfil de quem está logado. Dados e posições ficam nulos até o passo do cadastro ser salvo.</summary>
public record PerfilResposta(Guid Id, string Email, bool CadastroCompleto, DadosPessoais? Dados, Posicoes? Posicoes);

/// <summary>Passo 1 do cadastro (RN02 e RN03). Celular e nome completo não aparecem para outros jogadores.</summary>
public record DadosPessoais(
    [property: Required(ErrorMessage = "Informe o nome completo."), StringLength(100, MinimumLength = 3, ErrorMessage = "O nome completo precisa ter de 3 a 100 caracteres.")]
    string Nome,
    [property: Required(ErrorMessage = "Informe o apelido."), StringLength(20, MinimumLength = 2, ErrorMessage = "O apelido precisa ter de 2 a 20 caracteres.")]
    string Apelido,
    [property: Required(ErrorMessage = "Informe a data de nascimento.")]
    DateOnly? DataNascimento,
    [property: Required(ErrorMessage = "Informe o celular."), RegularExpression(@"^[1-9]{2}9\d{8}$", ErrorMessage = "Celular inválido: use o DDD e os 9 dígitos, só números.")]
    string Celular,
    [property: Required(ErrorMessage = "Informe a cidade."), StringLength(60, MinimumLength = 2, ErrorMessage = "A cidade precisa ter de 2 a 60 caracteres.")]
    string Cidade,
    [property: Required(ErrorMessage = "Informe a UF."), AllowedValues("AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA", "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO", ErrorMessage = "UF inválida.")]
    string Uf,
    [property: Required(ErrorMessage = "Informe o pé dominante.")]
    PeDominante? PeDominante) : IValidatableObject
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

/// <summary>Posições do jogador (RN02): a principal é obrigatória e a secundária, opcional e diferente dela.</summary>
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

[JsonConverter(typeof(JsonStringEnumConverter<Posicao>))]
public enum Posicao { GOL, ZAG, LAT, VOL, MEI, ATA }

[JsonConverter(typeof(JsonStringEnumConverter<PeDominante>))]
public enum PeDominante
{
    [JsonStringEnumMemberName("direito")] Direito,
    [JsonStringEnumMemberName("esquerdo")] Esquerdo,
    [JsonStringEnumMemberName("ambos")] Ambos,
}

public static class Fuso
{
    public static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
}
