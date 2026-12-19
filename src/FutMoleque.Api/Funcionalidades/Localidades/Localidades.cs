namespace FutMoleque.Api.Funcionalidades.Localidades;

/// <summary>Estado do IBGE. O id é o código do IBGE (35 = SP).</summary>
public class Estado
{
    public int Id { get; init; }
    public required string Uf { get; init; }
    public required string Nome { get; init; }
}

/// <summary>Município do IBGE. O id é o código do IBGE (3550308 = São Paulo).</summary>
public class Cidade
{
    public int Id { get; init; }
    public required string Nome { get; init; }
    public int EstadoId { get; init; }
    public Estado Estado { get; init; } = null!;
}

public record EstadoResposta(string Uf, string Nome);

public record CidadeResposta(int Id, string Nome);
