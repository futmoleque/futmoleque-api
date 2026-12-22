using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Convites (Issue #44): o mensal e o avulso solto têm um código legível; gerar outro invalida o anterior.
/// Entrar no mensal faz de quem entra mensalista (convidado dos jogos agendados); no avulso, convidado. Entrar de novo não duplica.
/// </summary>
public static class Convites
{
    public static async Task<IResult> GerarDoMensal(Guid id, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await Mensais.BuscarAsync(db, id, eu, cancelamento) is not { } mensal)
            return TypedResults.NotFound();
        if (!mensal.AdministradoPor(eu))
            return Problemas.SoAdmin();

        mensal.CodigoConvite = await CodigosDeConvite.NovoAsync(db, cancelamento);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(new CodigoDeConvite(mensal.CodigoConvite));
    }

    public static async Task<IResult> GerarDoAvulso(Guid id, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (jogo.MensalId is not null)
            return Problemas.Conflito("O jogo do mensal usa o convite do mensal.");

        jogo.CodigoConvite = await CodigosDeConvite.NovoAsync(db, cancelamento);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(new CodigoDeConvite(jogo.CodigoConvite));
    }

    public static async Task<IResult> Obter(string codigo, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        codigo = CodigosDeConvite.Normalizar(codigo);

        if (await MensalDoCodigoAsync(db, codigo, cancelamento) is { } mensal)
        {
            var organizador = mensal.Membros.Where(m => m.Papel == PapelNoMensal.Organizador).OrderBy(m => m.EntrouEm).First();
            var horarios = RespostasDeJogos.Horarios(mensal);
            return TypedResults.Ok(new ConviteResposta(
                codigo, TipoDeJogo.Mensal, mensal.Id, mensal.Nome, mensal.Local, organizador.Usuario.NomeDeExibicao,
                horarios[0].DiaDaSemana, horarios[0].HorarioInicio, null, mensal.Membros.Count, mensal.MembroDe(eu) is not null, horarios));
        }

        if (await AvulsoDoCodigoAsync(db, codigo, eu, cancelamento) is { } jogo)
        {
            var organizador = jogo.Ativos.First(j => j.Origem == OrigemNoJogo.Organizador);
            return TypedResults.Ok(new ConviteResposta(
                codigo, TipoDeJogo.Avulso, jogo.Id, jogo.Nome, jogo.Local, organizador.Usuario.NomeDeExibicao,
                null, null, jogo.InicioNoFuso, jogo.Ativos.Count(), jogo.JogadorDe(eu) is not null, null));
        }

        return TypedResults.NotFound();
    }

    public static async Task<IResult> Entrar(
        string codigo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        if (await Logado.UsuarioAsync(logado, db, cancelamento) is not { } usuario)
            return TypedResults.Unauthorized();

        codigo = CodigosDeConvite.Normalizar(codigo);
        var agora = relogio.GetUtcNow();
        ConviteAceito aceito;
        if (await MensalDoCodigoAsync(db, codigo, cancelamento) is { } mensal)
        {
            if (mensal.MembroDe(usuario.Id) is null)
                await EntrarNoMensalAsync(db, mensal, usuario.Id, agora, cancelamento);
            aceito = new ConviteAceito(TipoDeJogo.Mensal, mensal.Id);
        }
        else if (await AvulsoDoCodigoAsync(db, codigo, usuario.Id, cancelamento) is { } jogo)
        {
            jogo.Convidar(usuario.Id, OrigemNoJogo.Convidado, agora);
            aceito = new ConviteAceito(TipoDeJogo.Avulso, jogo.Id);
        }
        else
            return TypedResults.NotFound();

        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dois cliques ao mesmo tempo: o outro já colocou a pessoa dentro.
        }
        return TypedResults.Ok(aceito);
    }

    /// <summary>Vira mensalista e convidado dos jogos do mensal que ainda não começaram.</summary>
    internal static async Task EntrarNoMensalAsync(FutMolequeDb db, Mensal mensal, Guid usuarioId, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var membro = new Membro { MensalId = mensal.Id, UsuarioId = usuarioId, Papel = PapelNoMensal.Mensalista, EntrouEm = agora };
        mensal.Membros.Add(membro);
        var futuros = await db.Jogos.Include(j => j.Jogadores)
            .Where(j => j.MensalId == mensal.Id && j.Situacao == SituacaoDoJogo.Agendado && j.Inicio > agora)
            .ToListAsync(cancelamento);
        foreach (var jogo in futuros)
            jogo.Convidar(usuarioId, membro.OrigemNoJogo, agora);
    }

    private static Task<Mensal?> MensalDoCodigoAsync(FutMolequeDb db, string codigo, CancellationToken cancelamento) =>
        db.Mensais.Include(m => m.Membros).ThenInclude(m => m.Usuario)
            .FirstOrDefaultAsync(m => m.CodigoConvite == codigo, cancelamento);

    /// <summary>O avulso do código. Para quem um admin tirou do avulso, o convite não existe (404): só um admin o traz de volta.</summary>
    private static Task<Jogo?> AvulsoDoCodigoAsync(FutMolequeDb db, string codigo, Guid eu, CancellationToken cancelamento) =>
        db.Jogos.Include(j => j.Jogadores).ThenInclude(j => j.Usuario)
            .Where(Jogo.SemRemocaoDe(eu))
            .FirstOrDefaultAsync(j => j.CodigoConvite == codigo, cancelamento);
}
