using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Avulso (Issue #43): criar (solto ou de um mensal), ver, editar e cancelar.
/// Quem não é convidado do jogo nem membro do mensal dele recebe 404.
/// </summary>
public static class RotasDoJogo
{
    public static async Task<IResult> CriarAvulso(
        AvulsoRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        if (await Logado.UsuarioAsync(logado, db, cancelamento) is not { } usuario)
            return TypedResults.Unauthorized();

        var agora = relogio.GetUtcNow();
        Jogo jogo;
        if (corpo.MensalId is { } mensalId)
        {
            if (await Mensais.BuscarAsync(db, mensalId, usuario.Id, cancelamento) is not { } mensal)
                return TypedResults.NotFound();
            if (!mensal.AdministradoPor(usuario.Id))
                return Problemas.SoAdmin();

            jogo = Jogo.AvulsoDoMensal(mensal, corpo.Jogo, agora);
            if (await ConflitosDeHorario.ExisteAsync(db, mensal, jogo.Intervalo, jogo.Id, agora, cancelamento))
                return Problemas.Conflito(Problemas.ConflitoDeHorario);
        }
        else
            jogo = Jogo.AvulsoSolto(corpo.Jogo, usuario.Id, await CodigosDeConvite.NovoAsync(db, cancelamento), agora);

        db.Jogos.Add(jogo);
        await db.SaveChangesAsync(cancelamento);
        var criado = (await BuscarAsync(db, jogo.Id, usuario.Id, cancelamento))!;
        return TypedResults.Created($"/jogos/{jogo.Id}", await RespostaAsync(db, criado, usuario.Id, agora, cancelamento));
    }

    public static async Task<IResult> Obter(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        return await BuscarAsync(db, id, eu, cancelamento) is { } jogo
            ? TypedResults.Ok(await RespostaAsync(db, jogo, eu, relogio.GetUtcNow(), cancelamento))
            : TypedResults.NotFound();
    }

    public static async Task<IResult> Editar(
        Guid id, JogoRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (jogo.SituacaoEm(agora) != SituacaoDoJogo.Agendado)
            return Problemas.Conflito("Só jogo agendado (que ainda não começou) pode ser editado.");
        if (jogo.Mensal is { } mensal && await ConflitosDeHorario.ExisteAsync(db, mensal, jogo.IntervaloDe(corpo.Jogo), jogo.Id, agora, cancelamento))
            return Problemas.Conflito(Problemas.ConflitoDeHorario);

        jogo.Salvar(corpo.Jogo);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    public static async Task<IResult> Cancelar(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (jogo.Cancelado)
            return Problemas.Conflito("O jogo já foi cancelado.");
        if (relogio.GetUtcNow() >= jogo.Inicio)
            return Problemas.Conflito("O jogo já começou: não dá mais para cancelar.");

        jogo.Cancelar();
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    /// <summary>A página do jogo, com quantas avaliações o organizador tem.</summary>
    internal static async Task<JogoResposta> RespostaAsync(FutMolequeDb db, Jogo jogo, Guid eu, DateTimeOffset agora, CancellationToken cancelamento) =>
        RespostasDeJogos.Jogo(jogo, eu, agora, await Organizadores.ContarAsync(db, jogo.QuemOrganiza().Id, agora, cancelamento));

    /// <summary>
    /// O jogo com os jogadores (todas as linhas) e o mensal (com os membros e os usuários deles), só se quem pede for convidado dele ou membro do
    /// mensal e um admin não o tirou do jogo.
    /// </summary>
    internal static Task<Jogo?> BuscarAsync(FutMolequeDb db, Guid id, Guid eu, CancellationToken cancelamento) =>
        db.Jogos
            .Include(j => j.Jogadores).ThenInclude(j => j.Usuario)
            .Include(j => j.Mensal).ThenInclude(m => m!.Membros).ThenInclude(m => m.Usuario)
            .AsSplitQuery()
            .Where(Jogo.VisivelPara(eu))
            .FirstOrDefaultAsync(j => j.Id == id, cancelamento);
}
