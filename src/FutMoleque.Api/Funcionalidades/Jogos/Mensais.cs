using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Rotas do mensal (Issue #42). Quem não é do mensal recebe 404, para não revelar que ele existe.</summary>
public static class Mensais
{
    /// <summary>Quantas partidas já terminadas a página do mensal mostra.</summary>
    public const int UltimasPartidas = 5;

    public static async Task<IResult> Criar(
        MensalRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        if (await Logado.UsuarioAsync(logado, db, cancelamento) is not { } usuario)
            return TypedResults.Unauthorized();

        var agora = relogio.GetUtcNow();
        var mensal = Mensal.Criar(corpo, usuario, await CodigosDeConvite.NovoAsync(db, cancelamento), agora);
        db.Mensais.Add(mensal);
        await db.SaveChangesAsync(cancelamento);
        await GeracaoDeJogos.GarantirAsync(db, [mensal.Id], agora, cancelamento);

        return TypedResults.Created($"/mensais/{mensal.Id}", await RespostaAsync(db, mensal, usuario.Id, agora, cancelamento));
    }

    public static async Task<IResult> Listar(ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        var agora = relogio.GetUtcNow();
        var mensais = await db.Mensais.Include(m => m.Membros)
            .Where(m => m.Membros.Any(membro => membro.UsuarioId == eu))
            .OrderBy(m => m.Nome)
            .ToListAsync(cancelamento);
        var ids = mensais.Select(m => m.Id).ToList();
        await GeracaoDeJogos.GarantirAsync(db, ids, agora, cancelamento);

        var proximos = (await db.Jogos.Include(j => j.Jogadores).Include(j => j.Mensal)
                .Where(Jogo.SemRemocaoDe(eu))
                .Where(j => j.MensalId != null && ids.Contains(j.MensalId.Value) && j.Situacao == SituacaoDoJogo.Agendado && (j.EncerradoEm ?? j.Fim) > agora)
                .OrderBy(j => j.Inicio)
                .ToListAsync(cancelamento))
            .GroupBy(j => j.MensalId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        return TypedResults.Ok(mensais.Select(m => RespostasDeJogos.ResumoDoMensal(m, eu, proximos.GetValueOrDefault(m.Id), agora)).ToArray());
    }

    public static async Task<IResult> Obter(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await BuscarAsync(db, id, eu, cancelamento) is not { } mensal)
            return TypedResults.NotFound();

        var agora = relogio.GetUtcNow();
        await GeracaoDeJogos.GarantirAsync(db, [mensal.Id], agora, cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, mensal, eu, agora, cancelamento));
    }

    public static async Task<IResult> Editar(
        Guid id, MensalRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await BuscarAsync(db, id, eu, cancelamento) is not { } mensal)
            return TypedResults.NotFound();
        if (!mensal.AdministradoPor(eu))
            return Problemas.SoAdmin();

        var agora = relogio.GetUtcNow();
        mensal.Salvar(corpo);
        await GeracaoDeJogos.ReprogramarAsync(db, mensal, agora, cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, mensal, eu, agora, cancelamento));
    }

    public static async Task<IResult> Membros(Guid id, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        if (await BuscarAsync(db, id, Logado.Id(logado), cancelamento) is not { } mensal)
            return TypedResults.NotFound();

        return TypedResults.Ok(RespostasDeJogos.Membros(mensal));
    }

    /// <summary>O mensal com os membros, só se quem pede for um deles.</summary>
    internal static Task<Mensal?> BuscarAsync(FutMolequeDb db, Guid id, Guid eu, CancellationToken cancelamento) =>
        db.Mensais.Include(m => m.Membros).ThenInclude(membro => membro.Usuario)
            .FirstOrDefaultAsync(m => m.Id == id && m.Membros.Any(membro => membro.UsuarioId == eu), cancelamento);

    /// <summary>
    /// A página do mensal, com o próximo jogo e as 5 últimas partidas que já terminaram (sem os cancelados e sem os jogos de
    /// onde um admin tirou quem pede).
    /// </summary>
    private static async Task<MensalResposta> RespostaAsync(FutMolequeDb db, Mensal mensal, Guid eu, DateTimeOffset agora, CancellationToken cancelamento)
    {
        await db.Entry(mensal).Collection(m => m.Membros).Query().Include(m => m.Usuario).LoadAsync(cancelamento);
        var doMensal = db.Jogos.Include(j => j.Jogadores).Include(j => j.Mensal)
            .Where(Jogo.SemRemocaoDe(eu))
            .Where(j => j.MensalId == mensal.Id && j.Situacao == SituacaoDoJogo.Agendado);
        var proximo = await doMensal.Where(j => (j.EncerradoEm ?? j.Fim) > agora).OrderBy(j => j.Inicio).FirstOrDefaultAsync(cancelamento);
        var ultimos = await doMensal.Where(j => (j.EncerradoEm ?? j.Fim) <= agora).OrderByDescending(j => j.Inicio).Take(UltimasPartidas).ToListAsync(cancelamento);
        var avaliaram = await QuemAvaliou.DosJogosAsync(db, ultimos, cancelamento);
        var jogosQueAvaliei = ultimos.Where(j => avaliaram[j.Id].Contains(eu)).Select(j => j.Id).ToHashSet();
        return RespostasDeJogos.Mensal(mensal, eu, proximo, ultimos, jogosQueAvaliei, agora);
    }
}

/// <summary>Quem está logado, pelo claim sub do JWT.</summary>
internal static class Logado
{
    public static Guid Id(ClaimsPrincipal logado) => Perfil.IdDe(logado) ?? Guid.Empty;

    public static async Task<Usuario?> UsuarioAsync(ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento) =>
        Perfil.IdDe(logado) is { } id ? await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancelamento) : null;
}
