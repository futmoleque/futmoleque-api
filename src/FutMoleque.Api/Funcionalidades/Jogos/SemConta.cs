using System.Linq.Expressions;
using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Quem joga e não está no app (Issue #71): um admin insere com nome e posição. Na partida conta como os outros (vaga, estatísticas,
/// notas, rankings), mas não avalia. É só do mensal ou do avulso solto onde foi criado, e ali o mesmo nome é a mesma pessoa.
/// </summary>
public static class SemConta
{
    /// <summary>
    /// Até o fim do jogo. Entra como convidado que disse Vou: lotado antes do início, na espera; com o jogo rolando, confirmado.
    /// Quem um admin tinha tirado volta. A posição passa a ser a mandada agora.
    /// </summary>
    public static async Task<IResult> Inserir(
        Guid id, JogadorSemContaRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (Problemas.ListaFechada(jogo, agora) is { } fechada)
            return fechada;

        var pessoa = await BuscarPeloNomeAsync(db, jogo, corpo.Nome, cancelamento);
        if (pessoa is null)
        {
            pessoa = Usuario.NovoSemConta(corpo.Nome, corpo.Posicao!.Value, jogo.MensalId, jogo.Id);
            db.Users.Add(pessoa);
        }
        else if (jogo.JogadorDe(pessoa.Id) is not null)
            return Problemas.Conflito($"{pessoa.Nome} já está no jogo.");

        pessoa.PosicaoPrincipal = corpo.Posicao;
        jogo.Ajustar(jogo.AdicionarDeNovo(pessoa.Id, OrigemNoJogo.Convidado, agora), RespostaDePresenca.Vou, agora);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    /// <summary>Quem está em outro jogo do mensal (sem ter sido tirado) e não está neste, por nome. No avulso solto não há outro jogo.</summary>
    public static async Task<IResult> Sugerir(Guid id, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();

        var pessoas = await db.Users.AsNoTracking()
            .Where(DaPelada(jogo))
            .Where(u => db.Set<JogadorDoJogo>().Any(j => j.UsuarioId == u.Id && j.JogoId != id && j.RemovidoEm == null))
            .ToListAsync(cancelamento);
        return TypedResults.Ok(pessoas
            .Where(u => jogo.JogadorDe(u.Id) is null)
            .OrderBy(u => u.Nome, StringComparer.CurrentCultureIgnoreCase)
            .Select(u => new JogadorSemConta(u.Id, u.Nome!, u.PosicaoPrincipal!.Value))
            .ToArray());
    }

    private static async Task<Usuario?> BuscarPeloNomeAsync(FutMolequeDb db, Jogo jogo, string nome, CancellationToken cancelamento)
    {
        var procurado = Usuario.NormalizarParaBusca(Usuario.SemEspacosSobrando(nome));
        var pessoas = await db.Users.Where(DaPelada(jogo)).ToListAsync(cancelamento);
        return pessoas.FirstOrDefault(u => Usuario.NormalizarParaBusca(u.Nome!) == procurado);
    }

    private static Expression<Func<Usuario, bool>> DaPelada(Jogo jogo)
    {
        var (mensalId, jogoId) = (jogo.MensalId, jogo.Id);
        return mensalId is null ? u => u.JogoDeOrigemId == jogoId : u => u.MensalDeOrigemId == mensalId;
    }
}
