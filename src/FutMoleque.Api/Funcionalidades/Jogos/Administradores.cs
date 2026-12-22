using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// O que só os admins fazem (Issue #56): escolher administradores e adicionar ou tirar jogadores do mensal e do jogo.
/// Admin = organizador ou administrador; no mensal valem para todos os jogos dele, no avulso solto só para o avulso.
/// O organizador é fixo: sempre admin, não sai. Quem não é do mensal ou do jogo recebe 404; quem é, mas não é admin, 403.
/// </summary>
public static class Administradores
{
    private const string JogadorInvalido = "Esse jogador não existe ou ainda não completou o cadastro.";

    public static async Task<IResult> DefinirDoMensal(
        Guid id, AdministradoresRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await Mensais.BuscarAsync(db, id, eu, cancelamento) is not { } mensal)
            return TypedResults.NotFound();
        if (!mensal.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (corpo.UsuarioIds.Any(usuarioId => mensal.MembroDe(usuarioId) is null))
            return Problemas.Campo(nameof(corpo.UsuarioIds), "Só quem é do mensal pode ser administrador.");

        mensal.DefinirAdministradores(corpo.UsuarioIds);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(RespostasDeJogos.Membros(mensal));
    }

    public static async Task<IResult> DefinirDoJogo(
        Guid id, AdministradoresRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (jogo.MensalId is not null)
            return Problemas.Conflito("O jogo do mensal usa os administradores do mensal.");
        if (corpo.UsuarioIds.Any(usuarioId => jogo.JogadorDe(usuarioId) is null))
            return Problemas.Campo(nameof(corpo.UsuarioIds), "Só quem é do avulso pode ser administrador.");
        if (corpo.UsuarioIds.Any(usuarioId => jogo.JogadorDe(usuarioId)!.Usuario.SemConta))
            return Problemas.Campo(nameof(corpo.UsuarioIds), "Quem não tem conta não pode ser administrador.");

        jogo.DefinirAdministradores(corpo.UsuarioIds);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, relogio.GetUtcNow(), cancelamento));
    }

    /// <summary>Vira mensalista e convidado dos jogos do mensal que ainda não começaram. Quem já é do mensal fica como está.</summary>
    public static async Task<IResult> AdicionarAoMensal(
        Guid id, JogadorRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await Mensais.BuscarAsync(db, id, eu, cancelamento) is not { } mensal)
            return TypedResults.NotFound();
        if (!mensal.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (await JogadorComCadastroAsync(db, corpo.UsuarioId!.Value, cancelamento) is not { } usuario)
            return Problemas.Campo(nameof(corpo.UsuarioId), JogadorInvalido);

        if (mensal.MembroDe(usuario.Id) is null)
        {
            await Convites.EntrarNoMensalAsync(db, mensal, usuario.Id, relogio.GetUtcNow(), cancelamento);
            await db.SaveChangesAsync(cancelamento);
            await db.Entry(mensal.MembroDe(usuario.Id)!).Reference(m => m.Usuario).LoadAsync(cancelamento);
        }
        return TypedResults.Ok(RespostasDeJogos.Membros(mensal));
    }

    /// <summary>Sai do mensal e dos jogos dele que ainda não começaram (quem estava na espera entra na vaga).</summary>
    public static async Task<IResult> RemoverDoMensal(
        Guid id, Guid usuarioId, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await Mensais.BuscarAsync(db, id, eu, cancelamento) is not { } mensal)
            return TypedResults.NotFound();
        if (!mensal.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (mensal.MembroDe(usuarioId) is not { } membro)
            return TypedResults.NotFound();
        if (membro.Papel == PapelNoMensal.Organizador)
            return Problemas.Conflito("O organizador não sai do mensal.");

        var agora = relogio.GetUtcNow();
        mensal.Membros.Remove(membro);
        var futuros = await db.Jogos.Include(j => j.Jogadores)
            .Where(j => j.MensalId == mensal.Id && j.Inicio > agora && j.Jogadores.Any(x => x.UsuarioId == usuarioId))
            .ToListAsync(cancelamento);
        foreach (var jogo in futuros)
            jogo.Excluir(jogo.LinhaDe(usuarioId)!);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Até o fim do jogo. Antes do início entra (ou passa a) Vou com a regra normal (lotado: espera); com o jogo rolando,
    /// confirmado sem limite de vagas. É o único caminho de volta para quem um admin tirou do jogo.
    /// </summary>
    public static async Task<IResult> AdicionarAoJogo(
        Guid id, JogadorRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (Problemas.ListaFechada(jogo, agora) is { } fechada)
            return fechada;
        if (await JogadorComCadastroAsync(db, corpo.UsuarioId!.Value, cancelamento) is not { } usuario)
            return Problemas.Campo(nameof(corpo.UsuarioId), JogadorInvalido);

        var jogador = jogo.AdicionarDeNovo(usuario.Id, jogo.OrigemDe(usuario.Id), agora);
        jogo.Ajustar(jogador, RespostaDePresenca.Vou, agora);
        await Solicitacoes.FecharAsync(db, TipoDeJogo.Avulso, jogo.Id, usuario.Id, cancelamento);
        await db.SaveChangesAsync(cancelamento);
        await db.Entry(jogador).Reference(j => j.Usuario).LoadAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    /// <summary>
    /// Antes do início: convida vários de uma vez, tudo ou nada. Entram pendentes (inclusive quem um admin tinha tirado) e
    /// respondem do lado deles; quem já está no jogo fica como está.
    /// </summary>
    public static async Task<IResult> ConvidarParaOJogo(
        Guid id, ConvidadosRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (jogo.Cancelado)
            return Problemas.Conflito("O jogo foi cancelado.");
        if (agora >= jogo.Inicio)
            return Problemas.Conflito("O jogo já começou: os convites fecham no início.");

        var novos = corpo.UsuarioIds.Distinct().Where(usuarioId => jogo.JogadorDe(usuarioId) is null).ToList();
        // Carregados no contexto, os usuários já aparecem nos jogadores novos da resposta.
        var usuarios = await db.Users.Where(Usuario.ComCadastroCompleto).Where(u => novos.Contains(u.Id)).ToListAsync(cancelamento);
        if (usuarios.Count < novos.Count)
            return Problemas.Campo(nameof(corpo.UsuarioIds), "Algum desses jogadores não existe ou ainda não completou o cadastro.");

        foreach (var usuario in usuarios)
        {
            jogo.AdicionarDeNovo(usuario.Id, jogo.OrigemDe(usuario.Id), agora);
            await Solicitacoes.FecharAsync(db, TipoDeJogo.Avulso, jogo.Id, usuario.Id, cancelamento);
        }
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    /// <summary>
    /// Até o fim do jogo; o organizador não sai. Se a vaga liberar, entra o primeiro da espera. O tirado deixa de ver o jogo
    /// (404) e só volta se um admin adicionar de novo, mesmo sendo do mensal.
    /// </summary>
    public static async Task<IResult> RemoverDoJogo(
        Guid id, Guid usuarioId, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        if (jogo.JogadorDe(usuarioId) is not { } jogador)
            return TypedResults.NotFound();
        if (jogo.OrganizadoPor(usuarioId))
            return Problemas.Conflito("O organizador não sai do jogo.");
        var agora = relogio.GetUtcNow();
        if (Problemas.ListaFechada(jogo, agora) is { } fechada)
            return fechada;

        jogo.Remover(jogador, agora);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.NoContent();
    }

    private static Task<Usuario?> JogadorComCadastroAsync(FutMolequeDb db, Guid usuarioId, CancellationToken cancelamento) =>
        db.Users.Where(Usuario.ComCadastroCompleto).FirstOrDefaultAsync(u => u.Id == usuarioId, cancelamento);
}
