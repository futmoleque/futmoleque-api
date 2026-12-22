namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Monta as respostas do contrato a partir do mensal e dos jogos (com os jogadores carregados).</summary>
public static class RespostasDeJogos
{
    public static MensalResposta Mensal(Mensal mensal, Guid eu, Jogo? proximo, IEnumerable<Jogo> ultimos, DateTimeOffset agora)
    {
        var souAdministrador = mensal.AdministradoPor(eu);
        var hoje = Agenda.DataNoFuso(agora, mensal.FusoHorario);
        return new MensalResposta(
            mensal.Id, mensal.Nome, mensal.Local, mensal.DataInicio > hoje ? mensal.DataInicio : hoje, mensal.DuracaoMinutos,
            mensal.JogadoresPorLado, mensal.Piso, mensal.Vagas, mensal.PrecoAvulso, mensal.PrecoMensal, mensal.Intensidade,
            Horarios(mensal), mensal.Fuso, Organizador(mensal), mensal.MembroDe(eu)!.Papel, souAdministrador, mensal.Membros.Count,
            souAdministrador ? mensal.CodigoConvite : null,
            proximo is null ? null : Resumo(proximo, eu, agora), [.. ultimos.Select(j => Resumo(j, eu, agora))]);
    }

    public static MensalResumo ResumoDoMensal(Mensal mensal, Guid eu, Jogo? proximo, DateTimeOffset agora) => new(
        mensal.Id, mensal.Nome, mensal.Local, mensal.DataInicio, Horarios(mensal), mensal.DuracaoMinutos,
        mensal.MembroDe(eu)!.Papel, mensal.Membros.Count, proximo is null ? null : Resumo(proximo, eu, agora));

    /// <summary>Os horários do mensal por dia da semana (domingo primeiro) e hora.</summary>
    public static HorarioDoMensal[] Horarios(Mensal mensal) =>
        [.. mensal.HorariosEmOrdem.Select(h => new HorarioDoMensal(h.Id, h.DiaSemanaId, Agenda.Texto(h.HorarioInicio)))];

    public static JogoResumo Resumo(Jogo jogo, Guid eu, DateTimeOffset agora) => new(
        jogo.Id, jogo.MensalId, jogo.Mensal?.Nome, jogo.Tipo, jogo.Nome, jogo.Local,
        jogo.InicioNoFuso, jogo.FimEfetivoNoFuso, jogo.SituacaoEm(agora), jogo.Vagas, jogo.Confirmados, MinhaPresenca(jogo, eu),
        Avaliacao(jogo, agora), JaAvaliei: false);

    /// <summary>
    /// Fase da avaliação pelo relógio, a partir do fim efetivo (o encerramento da partida, senão o fim marcado).
    /// Provisório até a Issue #58: sem encerrar a avaliação nem publicar o ranking à mão.
    /// </summary>
    public static AvaliacaoDoJogo Avaliacao(Jogo jogo, DateTimeOffset agora)
    {
        if (jogo.SituacaoEm(agora) != SituacaoDoJogo.Finalizado)
            return new AvaliacaoDoJogo(FaseDaAvaliacao.Aguardando, null, null);
        var terminaEm = jogo.FimEfetivoNoFuso.AddHours(24);
        return agora < terminaEm
            ? new AvaliacaoDoJogo(FaseDaAvaliacao.Aberta, terminaEm, null)
            : new AvaliacaoDoJogo(FaseDaAvaliacao.Publicada, terminaEm, terminaEm);
    }

    /// <summary>Página do jogo. O código do convite só vai para os admins de um avulso solto.</summary>
    public static JogoResposta Jogo(Jogo jogo, Guid eu, DateTimeOffset agora)
    {
        var souAdministrador = jogo.AdministradoPor(eu);
        return new JogoResposta(
            jogo.Id, jogo.MensalId, jogo.Mensal?.Nome, jogo.Tipo, Dados(jogo), jogo.InicioNoFuso, jogo.FimEfetivoNoFuso, jogo.SituacaoEm(agora),
            jogo.OrganizadoPor(eu), souAdministrador, jogo.EncerradoEmNoFuso, Avaliacao(jogo, agora),
            souAdministrador && jogo.MensalId is null ? jogo.CodigoConvite : null, MinhaPresenca(jogo, eu),
            [.. jogo.Ativos
                .OrderBy(OrdemNaLista)
                .ThenBy(j => jogo.PosicaoNaEspera(j) ?? 0)
                .ThenBy(j => j.Resposta == RespostaDePresenca.Vou ? j.RespondidoEm : null)
                .ThenBy(j => j.Usuario.NomeDeExibicao, StringComparer.CurrentCultureIgnoreCase)
                .Select(j => Jogador(jogo, j))]);
    }

    /// <summary>Os dados do jogo como o formulário de edição espera: data e horário no fuso do jogo.</summary>
    public static DadosDoJogo Dados(Jogo jogo)
    {
        var inicio = jogo.InicioNoFuso.DateTime;
        return new DadosDoJogo(
            jogo.Nome, jogo.Local, DateOnly.FromDateTime(inicio), Agenda.Texto(TimeOnly.FromDateTime(inicio)), jogo.DuracaoMinutos,
            jogo.JogadoresPorLado, jogo.Piso, jogo.Vagas, jogo.PrecoAvulso, jogo.Intensidade);
    }

    private static JogadorNoJogo Jogador(Jogo jogo, JogadorDoJogo jogador) =>
        new(jogador.UsuarioId, jogador.Usuario.NomeDeExibicao, jogador.Usuario.PosicaoPrincipal, jogador.Origem, jogador.Resposta,
            jogo.PosicaoNaEspera(jogador), jogo.AdministradoPor(jogador.UsuarioId));

    /// <summary>Confirmados (por ordem de resposta), a espera (pela posição), quem ainda não respondeu e por último quem não vai.</summary>
    private static int OrdemNaLista(JogadorDoJogo jogador) => jogador switch
    {
        { Confirmado: true } => 0,
        { NaEspera: true } => 1,
        { Resposta: RespostaDePresenca.Pendente } => 2,
        _ => 3,
    };

    public static MinhaPresenca? MinhaPresenca(Jogo jogo, Guid eu) =>
        jogo.JogadorDe(eu) is { } jogador ? new MinhaPresenca(jogador.Resposta, jogo.PosicaoNaEspera(jogador)) : null;

    /// <summary>Organizador, administradores e depois os mensalistas, cada grupo por nome. Precisa dos usuários carregados.</summary>
    public static MembroDoMensal[] Membros(Mensal mensal) => [.. mensal.MembrosEmOrdem.Select(Membro)];

    public static MembroDoMensal Membro(Membro membro) =>
        new(membro.UsuarioId, membro.Usuario.NomeDeExibicao, membro.Usuario.PosicaoPrincipal, membro.Papel);

    /// <summary>Nome de exibição de quem criou o mensal (o organizador mais antigo).</summary>
    private static string Organizador(Mensal mensal) =>
        mensal.Membros.Where(m => m.Papel == PapelNoMensal.Organizador).OrderBy(m => m.EntrouEm).First().Usuario.NomeDeExibicao;
}
