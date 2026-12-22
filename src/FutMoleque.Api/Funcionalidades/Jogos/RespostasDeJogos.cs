namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Monta as respostas do contrato a partir do mensal e dos jogos (com os jogadores carregados).</summary>
public static class RespostasDeJogos
{
    /// <summary>jogosQueAvaliei: dos últimos jogos, os que quem pede já avaliou (o próximo ainda não terminou).</summary>
    public static MensalResposta Mensal(
        Mensal mensal, Guid eu, Jogo? proximo, IEnumerable<Jogo> ultimos, IReadOnlySet<Guid> jogosQueAvaliei, DateTimeOffset agora)
    {
        var souAdministrador = mensal.AdministradoPor(eu);
        return new MensalResposta(
            mensal.Id, mensal.Nome, mensal.Local, mensal.DuracaoMinutos,
            mensal.JogadoresPorLado, mensal.Piso, mensal.Vagas, mensal.PrecoAvulso, mensal.PrecoMensal, mensal.Intensidade,
            Horarios(mensal), mensal.Fuso, mensal.QuemOrganiza().Usuario.NomeDeExibicao, mensal.MembroDe(eu)!.Papel, souAdministrador, mensal.Membros.Count,
            souAdministrador ? mensal.CodigoConvite : null,
            proximo is null ? null : Resumo(proximo, eu, agora, jaAvaliei: false),
            [.. ultimos.Select(j => Resumo(j, eu, agora, jogosQueAvaliei.Contains(j.Id)))]);
    }

    /// <summary>proximo: o próximo jogo, que ainda não terminou (ninguém avaliou).</summary>
    public static MensalResumo ResumoDoMensal(Mensal mensal, Guid eu, Jogo? proximo, DateTimeOffset agora) => new(
        mensal.Id, mensal.Nome, mensal.Local, Horarios(mensal), mensal.DuracaoMinutos,
        mensal.MembroDe(eu)!.Papel, mensal.Membros.Count, proximo is null ? null : Resumo(proximo, eu, agora, jaAvaliei: false));

    /// <summary>Os horários do mensal por dia da semana (domingo primeiro) e hora.</summary>
    public static HorarioDoMensal[] Horarios(Mensal mensal) =>
        [.. mensal.HorariosEmOrdem.Select(h => new HorarioDoMensal(h.Id, h.DiaSemanaId, Agenda.Texto(h.HorarioInicio)))];

    /// <summary>jaAvaliei: quem pede mandou a avaliação e deu nota a todos os outros (QuemAvaliou). Precisa dos membros do mensal carregados.</summary>
    public static JogoResumo Resumo(Jogo jogo, Guid eu, DateTimeOffset agora, bool jaAvaliei) => new(
        jogo.Id, jogo.MensalId, jogo.Mensal?.Nome, jogo.Tipo, jogo.Nome, jogo.Local,
        jogo.InicioNoFuso, jogo.FimEfetivoNoFuso, jogo.SituacaoEm(agora), jogo.Vagas, jogo.Confirmados, MinhaPresenca(jogo, eu),
        Avaliacao(jogo, agora), jaAvaliei, jogo.AdministradoPor(eu), jogo.ParticipouDe(eu));

    /// <summary>Fase (regra em Jogo.FaseDaAvaliacaoEm), abertura da votação, prazo e publicação no fuso do jogo. Prazo nulo antes da votação.</summary>
    public static AvaliacaoDoJogo Avaliacao(Jogo jogo, DateTimeOffset agora)
    {
        var fase = jogo.FaseDaAvaliacaoEm(agora);
        if (fase == FaseDaAvaliacao.Aguardando)
            return new AvaliacaoDoJogo(fase, null, null, null);
        return new AvaliacaoDoJogo(
            fase, NoFuso(jogo, jogo.AberturaDaVotacao),
            fase == FaseDaAvaliacao.Lancamento ? null : NoFuso(jogo, jogo.PrazoDaAvaliacao),
            jogo.RankingSaiuEm(agora) is { } saiu ? NoFuso(jogo, saiu) : null);
    }

    private static DateTimeOffset NoFuso(Jogo jogo, DateTimeOffset instante) => TimeZoneInfo.ConvertTime(instante, jogo.FusoHorario);

    /// <summary>Os participantes (confirmados) por nome de exibição. Precisa dos usuários carregados.</summary>
    public static IEnumerable<JogadorDoJogo> ParticipantesEmOrdem(Jogo jogo) =>
        jogo.Participantes.OrderBy(j => j.Usuario.NomeDeExibicao, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Os participantes que podem avaliar: quem não tem conta só recebe nota. Precisa dos usuários carregados.</summary>
    public static int Avaliadores(Jogo jogo) => jogo.Participantes.Count(p => !p.Usuario.SemConta);

    /// <summary>Todos os que têm conta já avaliaram (sem ninguém com conta, também): dá para finalizar a votação.</summary>
    public static bool TodosAvaliaram(Jogo jogo, IReadOnlySet<Guid> avaliaram) =>
        jogo.Participantes.All(p => p.Usuario.SemConta || avaliaram.Contains(p.UsuarioId));

    /// <summary>Nomes de exibição dos participantes com conta que ainda não avaliaram, na ordem recebida.</summary>
    public static string[] QuemNaoAvaliou(IEnumerable<JogadorDoJogo> participantes, IReadOnlySet<Guid> avaliaram) =>
        [.. participantes.Where(p => !p.Usuario.SemConta && !avaliaram.Contains(p.UsuarioId)).Select(p => p.Usuario.NomeDeExibicao)];

    /// <summary>
    /// Página do jogo. O código do convite só vai para os admins de um avulso solto. avaliacoes: quantas o organizador tem
    /// (RotasDoJogo.RespostaAsync conta no banco).
    /// </summary>
    public static JogoResposta Jogo(Jogo jogo, Guid eu, DateTimeOffset agora, int avaliacoes)
    {
        var souAdministrador = jogo.AdministradoPor(eu);
        var organizador = jogo.QuemOrganiza();
        return new JogoResposta(
            jogo.Id, jogo.MensalId, jogo.Mensal?.Nome, jogo.Tipo, Dados(jogo), jogo.InicioNoFuso, jogo.FimEfetivoNoFuso, jogo.SituacaoEm(agora),
            jogo.OrganizadoPor(eu), souAdministrador, jogo.EncerradoEmNoFuso, Avaliacao(jogo, agora),
            souAdministrador && jogo.MensalId is null ? jogo.CodigoConvite : null, MinhaPresenca(jogo, eu),
            [.. jogo.Ativos
                .OrderBy(OrdemNaLista)
                .ThenBy(j => jogo.PosicaoNaEspera(j) ?? 0)
                .ThenBy(j => j.Resposta == RespostaDePresenca.Vou ? j.RespondidoEm : null)
                .ThenBy(j => j.Usuario.NomeDeExibicao, StringComparer.CurrentCultureIgnoreCase)
                .Select(j => Jogador(jogo, j))],
            new OrganizadorDoJogo(organizador.Id, organizador.NomeDeExibicao, avaliacoes),
            jogo.Mensal?.PrecoMensal);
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
            jogo.PosicaoNaEspera(jogador), jogo.AdministradoPor(jogador.UsuarioId),
            jogador.Usuario.NomeCompleto, jogador.Usuario.FotoAtualizadaEm, jogador.Usuario.SemConta, jogador.Time);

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
        new(membro.UsuarioId, membro.Usuario.NomeDeExibicao, membro.Usuario.PosicaoPrincipal, membro.Papel,
            membro.Usuario.NomeCompleto, membro.Usuario.FotoAtualizadaEm);
}
