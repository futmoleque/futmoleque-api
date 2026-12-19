using System.Text.Json.Serialization;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>
/// Cartinha do jogador no perfil. A categoria vem das partidas jogadas; a foto é buscada em GET /contas/perfil/foto,
/// e fotoAtualizadaEm (null sem foto) serve de versão para o front buscar a imagem de novo.
/// </summary>
public record Cartinha(CategoriaDaCartinha Categoria, int Partidas, DateTimeOffset? FotoAtualizadaEm);

[JsonConverter(typeof(JsonStringEnumConverter<CategoriaDaCartinha>))]
public enum CategoriaDaCartinha
{
    [JsonStringEnumMemberName("bronze")] Bronze,
    [JsonStringEnumMemberName("prata")] Prata,
    [JsonStringEnumMemberName("ouro")] Ouro,
}

/// <summary>Jogador novo começa bronze; com 20 partidas vira prata e com 70, ouro.</summary>
public static class CategoriasDaCartinha
{
    public const int PartidasParaPrata = 20;
    public const int PartidasParaOuro = 70;

    public static CategoriaDaCartinha Para(int partidas) => partidas switch
    {
        >= PartidasParaOuro => CategoriaDaCartinha.Ouro,
        >= PartidasParaPrata => CategoriaDaCartinha.Prata,
        _ => CategoriaDaCartinha.Bronze,
    };
}
