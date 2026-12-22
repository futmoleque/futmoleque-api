using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Busca de peladas para pedir para entrar (Issue #65): mensais e avulsos soltos que ainda não começaram, pelo nome
/// (3 letras ou mais, sem diferença de maiúsculas e de acento) ou pelo código do convite inteiro. Nunca devolve o código.
/// </summary>
public static class BuscaDePeladas
{
    public const int MinimoDeLetras = 3;
    public const int MaximoPorTipo = 10;

    public static async Task<IResult> Buscar(
        string? busca, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var termo = Usuario.NormalizarParaBusca(busca ?? "");
        if (termo.Length < MinimoDeLetras)
            return TypedResults.Ok(Array.Empty<PeladaEncontrada>());

        var eu = Logado.Id(logado);
        var codigo = CodigosDeConvite.Normalizar(termo);
        var mensais = await db.Mensais.Include(m => m.Membros).ThenInclude(m => m.Usuario)
            .Where(m => m.NomeNormalizado.Contains(termo) || m.CodigoConvite == codigo)
            .OrderBy(m => m.Nome).ThenBy(m => m.Id).Take(MaximoPorTipo).AsNoTracking().ToListAsync(cancelamento);
        var avulsos = await AvulsosAbertos(db, eu, relogio.GetUtcNow()).Include(j => j.Jogadores).ThenInclude(j => j.Usuario)
            .Where(j => j.NomeNormalizado.Contains(termo) || j.CodigoConvite == codigo)
            .OrderBy(j => j.Inicio).ThenBy(j => j.Id).Take(MaximoPorTipo).AsNoTracking().ToListAsync(cancelamento);
        var pedidas = (await db.Solicitacoes
                .Where(s => s.UsuarioId == eu && s.Situacao == SituacaoDaSolicitacao.Pendente)
                .Select(s => s.MensalId ?? s.JogoId!.Value).ToListAsync(cancelamento))
            .ToHashSet();

        return TypedResults.Ok(mensais.Select(m => DoMensal(m, eu, pedidas)).Concat(avulsos.Select(j => DoAvulso(j, eu, pedidas))).ToArray());
    }

    /// <summary>Avulsos soltos agendados que ainda não começaram, menos os de onde um admin tirou quem pede.</summary>
    internal static IQueryable<Jogo> AvulsosAbertos(FutMolequeDb db, Guid eu, DateTimeOffset agora) =>
        db.Jogos.Where(Jogo.SemRemocaoDe(eu))
            .Where(j => j.MensalId == null && j.Situacao == SituacaoDoJogo.Agendado && j.Inicio > agora);

    private static PeladaEncontrada DoMensal(Mensal mensal, Guid eu, HashSet<Guid> pedidas) => new(
        TipoDeJogo.Mensal, mensal.Id, mensal.Nome, mensal.Local,
        mensal.Membros.First(m => m.Papel == PapelNoMensal.Organizador).Usuario.NomePublico,
        RespostasDeJogos.Horarios(mensal), null, mensal.Membros.Count, mensal.MembroDe(eu) is not null, pedidas.Contains(mensal.Id));

    private static PeladaEncontrada DoAvulso(Jogo jogo, Guid eu, HashSet<Guid> pedidas) => new(
        TipoDeJogo.Avulso, jogo.Id, jogo.Nome, jogo.Local,
        jogo.Ativos.First(j => j.Origem == OrigemNoJogo.Organizador).Usuario.NomePublico,
        null, jogo.InicioNoFuso, jogo.Ativos.Count(), jogo.JogadorDe(eu) is not null, pedidas.Contains(jogo.Id));
}
