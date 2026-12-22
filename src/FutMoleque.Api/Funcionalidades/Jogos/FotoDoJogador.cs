using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Foto de outro jogador (Issue #69): só para quem divide mensal com ele ou vê um jogo em que ele está (as mesmas pessoas que o
/// veem na lista do jogo). Para os outros, 404, igual a quem não tem foto.
/// </summary>
public static class FotoDoJogador
{
    public static async Task<IResult> Obter(
        Guid usuarioId, ClaimsPrincipal logado, FutMolequeDb db, HttpResponse resposta, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        return usuarioId == eu || await DividePeladaAsync(db, eu, usuarioId, cancelamento)
            ? await Foto.ResponderAsync(usuarioId, db, resposta, cancelamento)
            : TypedResults.NotFound();
    }

    private static async Task<bool> DividePeladaAsync(FutMolequeDb db, Guid eu, Guid outro, CancellationToken cancelamento) =>
        await db.Mensais.AnyAsync(m => m.Membros.Any(x => x.UsuarioId == eu) && m.Membros.Any(x => x.UsuarioId == outro), cancelamento)
        || await db.Jogos.Where(Jogo.VisivelPara(eu)).AnyAsync(j => j.Jogadores.Any(x => x.UsuarioId == outro && x.RemovidoEm == null), cancelamento);
}
