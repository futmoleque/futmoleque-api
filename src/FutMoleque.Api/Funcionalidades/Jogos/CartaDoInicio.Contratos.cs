using System.Text.Json.Serialization;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// A carta da tela inicial de quem está logado (Issue #82). premios: tudo o que vai escrito embaixo, na ordem. nota e estatisticas: as da
/// partida ou do mês. valeAte: quando volta à base (7 dias ou o próximo jogo). Na base, premios vazio e o resto nulo.
/// </summary>
public record CartaDoInicio(
    TipoDaCartaDoInicio Tipo, PremioDoJogador[] Premios, decimal? Nota, Estatisticas? Estatisticas, DateTimeOffset? ValeAte);

/// <summary>Um prêmio que ainda vale. origem: o nome do jogo ou do mensal. valor: a nota ou a estatística que o deu.</summary>
public record PremioDoJogador(Premio Premio, string Origem, decimal Valor);

/// <summary>base: sem prêmio valendo; mes: o melhor do mês, que vem antes dos prêmios da partida.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TipoDaCartaDoInicio>))]
public enum TipoDaCartaDoInicio
{
    [JsonStringEnumMemberName("base")] Base,
    [JsonStringEnumMemberName("inform")] Inform,
    [JsonStringEnumMemberName("mes")] Mes,
    [JsonStringEnumMemberName("bolaBucha")] BolaBucha,
}

[JsonConverter(typeof(JsonStringEnumConverter<Premio>))]
public enum Premio
{
    [JsonStringEnumMemberName("melhorDoMes")] MelhorDoMes,
    [JsonStringEnumMemberName("melhorDaPartida")] MelhorDaPartida,
    [JsonStringEnumMemberName("artilheiro")] Artilheiro,
    [JsonStringEnumMemberName("garcom")] Garcom,
    [JsonStringEnumMemberName("paredao")] Paredao,
    [JsonStringEnumMemberName("xerife")] Xerife,
    [JsonStringEnumMemberName("bolaBucha")] BolaBucha,
}
