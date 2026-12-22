using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Pedir para entrar numa pelada achada na busca e a resposta dos admins (Issue #65). Aceito, vira mensalista ou
/// convidado do avulso, como quem entra pelo convite. Recusado, pode pedir de novo.
/// A situação é o token de concorrência: na corrida, a segunda resposta não grava, a rota roda de novo (RefazerSeMudou) e
/// acha o pedido já respondido (409).
/// </summary>
public static class Solicitacoes
{
    private const string JaRespondida = "Outro administrador já respondeu essa solicitação.";

    public static async Task<IResult> Pedir(
        SolicitacaoRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (!await db.Users.Where(Usuario.ComCadastroCompleto).AnyAsync(u => u.Id == eu, cancelamento))
            return Problemas.Conflito("Complete o seu cadastro para pedir para entrar.");

        var ehMensal = corpo.Tipo == TipoDeJogo.Mensal;
        var id = corpo.PeladaId!.Value;
        var participo = ehMensal
            ? await db.Mensais.Where(m => m.Id == id).Select(m => (bool?)m.Membros.Any(x => x.UsuarioId == eu)).FirstOrDefaultAsync(cancelamento)
            : await BuscaDePeladas.AvulsosAbertos(db, eu, relogio.GetUtcNow())
                .Where(j => j.Id == id).Select(j => (bool?)j.Jogadores.Any(x => x.UsuarioId == eu)).FirstOrDefaultAsync(cancelamento);
        if (participo is null)
            return TypedResults.NotFound();
        if (participo.Value)
            return Problemas.Conflito("Você já está nessa pelada.");

        if (!await Pendentes(db, corpo.Tipo!.Value, id).AnyAsync(s => s.UsuarioId == eu, cancelamento))
        {
            db.Solicitacoes.Add(new Solicitacao { MensalId = ehMensal ? id : null, JogoId = ehMensal ? null : id, UsuarioId = eu });
            await db.SaveChangesAsync(cancelamento);
        }
        return TypedResults.NoContent();
    }

    /// <summary>As pendentes dos mensais e avulsos que eu administro, da mais antiga para a mais nova. Sai o avulso que já começou e
    /// o pedido de quem já está na pelada (entrou na mesma hora em que pediu).</summary>
    public static async Task<IResult> Listar(ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var agora = relogio.GetUtcNow();
        var pendentes = await QueAdministro(db, Logado.Id(logado))
            .Where(s => s.Situacao == SituacaoDaSolicitacao.Pendente)
            .Where(s => s.Jogo == null || (s.Jogo.Situacao == SituacaoDoJogo.Agendado && s.Jogo.Inicio > agora))
            .Where(s => s.Mensal == null || !s.Mensal.Membros.Any(m => m.UsuarioId == s.UsuarioId))
            .Where(s => s.Jogo == null || !s.Jogo.Jogadores.Any(j => j.UsuarioId == s.UsuarioId && j.RemovidoEm == null))
            .Include(s => s.Usuario).Include(s => s.Mensal).Include(s => s.Jogo)
            .OrderBy(s => EF.Property<DateTimeOffset>(s, DatasDoRegistro.Criacao))
            .AsNoTracking()
            .ToListAsync(cancelamento);
        return TypedResults.Ok(pendentes.Select(s => new SolicitacaoResposta(
            s.Id, s.MensalId is null ? TipoDeJogo.Avulso : TipoDeJogo.Mensal, s.MensalId ?? s.JogoId!.Value,
            s.Mensal?.Nome ?? s.Jogo!.Nome, s.UsuarioId, s.Usuario.NomeDeExibicao, s.Usuario.PosicaoPrincipal)).ToArray());
    }

    public static async Task<IResult> Aceitar(
        Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await QueAdministro(db, eu).FirstOrDefaultAsync(s => s.Id == id, cancelamento) is not { } solicitacao)
            return TypedResults.NotFound();
        if (!solicitacao.Pendente)
            return Problemas.Conflito(JaRespondida);

        var agora = relogio.GetUtcNow();
        solicitacao.Responder(SituacaoDaSolicitacao.Aceita, eu);
        if (solicitacao.MensalId is { } mensalId)
        {
            var mensal = await db.Mensais.Include(m => m.Membros).FirstAsync(m => m.Id == mensalId, cancelamento);
            if (mensal.MembroDe(solicitacao.UsuarioId) is null)
                await Convites.EntrarNoMensalAsync(db, mensal, solicitacao.UsuarioId, agora, cancelamento);
        }
        else
        {
            var jogo = await db.Jogos.Include(j => j.Jogadores).FirstAsync(j => j.Id == solicitacao.JogoId, cancelamento);
            if (jogo.SituacaoEm(agora) != SituacaoDoJogo.Agendado)
                return Problemas.Conflito("O jogo já começou ou foi cancelado.");
            jogo.AdicionarDeNovo(solicitacao.UsuarioId, OrigemNoJogo.Convidado, agora);
        }
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    public static async Task<IResult> Recusar(Guid id, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await QueAdministro(db, eu).FirstOrDefaultAsync(s => s.Id == id, cancelamento) is not { } solicitacao)
            return TypedResults.NotFound();
        if (!solicitacao.Pendente)
            return Problemas.Conflito(JaRespondida);

        solicitacao.Responder(SituacaoDaSolicitacao.Recusada, eu);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    /// <summary>Quem entrou por outro caminho (convite ou adicionado por um admin) não fica com pedido pendente.</summary>
    internal static async Task FecharAsync(FutMolequeDb db, TipoDeJogo tipo, Guid peladaId, Guid usuarioId, CancellationToken cancelamento)
    {
        // Ao aceitar, a solicitação já está respondida no contexto: o filtro de novo na memória evita apagar quem respondeu.
        foreach (var solicitacao in await Pendentes(db, tipo, peladaId).Where(s => s.UsuarioId == usuarioId).ToListAsync(cancelamento))
            if (solicitacao.Pendente)
                solicitacao.Responder(SituacaoDaSolicitacao.Aceita, adminId: null);
    }

    internal static IQueryable<Solicitacao> Pendentes(FutMolequeDb db, TipoDeJogo tipo, Guid peladaId) =>
        db.Solicitacoes.Where(s => s.Situacao == SituacaoDaSolicitacao.Pendente
            && (tipo == TipoDeJogo.Mensal ? s.MensalId == peladaId : s.JogoId == peladaId));

    /// <summary>Mesma regra de AdministradoPor (Mensal e Jogo), no banco.</summary>
    private static IQueryable<Solicitacao> QueAdministro(FutMolequeDb db, Guid eu) =>
        db.Solicitacoes.Where(s =>
            (s.Mensal != null && s.Mensal.Membros.Any(m => m.UsuarioId == eu && m.Papel != PapelNoMensal.Mensalista))
            || (s.Jogo != null && s.Jogo.Jogadores.Any(j => j.UsuarioId == eu && j.RemovidoEm == null
                && (j.Origem == OrigemNoJogo.Organizador || j.Administrador))));
}
