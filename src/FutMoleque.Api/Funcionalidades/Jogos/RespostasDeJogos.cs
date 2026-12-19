namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Monta as respostas do contrato a partir do mensal e dos jogos (com os jogadores carregados).</summary>
public static class RespostasDeJogos
{
    public static MensalResposta Mensal(Mensal mensal, Guid eu, IEnumerable<Jogo> proximos, DateTimeOffset agora)
    {
        var souOrganizador = mensal.MembroDe(eu)?.Papel == PapelNoMensal.Organizador;
        var proximaData = Agenda.ProximasDatas(mensal, agora, 1)[0];
        var dados = new DadosDoJogo(
            mensal.Nome, mensal.Local, proximaData, Agenda.Texto(mensal.HorarioInicio), mensal.DuracaoMinutos,
            mensal.JogadoresPorLado, mensal.Piso, mensal.Genero, mensal.Vagas, mensal.PrecoAvulso,
            mensal.Intensidade, mensal.IdadeMinima, mensal.IdadeMaxima);

        return new MensalResposta(
            mensal.Id, dados, mensal.PrecoMensal, mensal.DiaSemana, mensal.Fuso, Organizador(mensal),
            mensal.MembroDe(eu)!.Papel, mensal.Membros.Count, souOrganizador ? mensal.CodigoConvite : null,
            [.. proximos.Select(j => Resumo(j, eu))]);
    }

    public static MensalResumo ResumoDoMensal(Mensal mensal, Guid eu, Jogo? proximo) => new(
        mensal.Id, mensal.Nome, mensal.Local, mensal.DiaSemana, Agenda.Texto(mensal.HorarioInicio), mensal.DuracaoMinutos,
        mensal.MembroDe(eu)!.Papel, mensal.Membros.Count, proximo is null ? null : Resumo(proximo, eu));

    public static JogoResumo Resumo(Jogo jogo, Guid eu) => new(
        jogo.Id, jogo.MensalId, jogo.Mensal?.Nome, jogo.Tipo, jogo.Nome, jogo.Local,
        jogo.InicioNoFuso, jogo.FimNoFuso, jogo.Situacao, jogo.Vagas, jogo.Confirmados, MinhaPresenca(jogo, eu));

    /// <summary>Página do jogo. O código do convite só vai para o organizador de um avulso solto.</summary>
    public static JogoResposta Jogo(Jogo jogo, Guid eu)
    {
        var souOrganizador = jogo.OrganizadoPor(eu);
        return new JogoResposta(
            jogo.Id, jogo.MensalId, jogo.Mensal?.Nome, jogo.Tipo, Dados(jogo), jogo.InicioNoFuso, jogo.FimNoFuso, jogo.Situacao,
            souOrganizador, souOrganizador && jogo.MensalId is null ? jogo.CodigoConvite : null, MinhaPresenca(jogo, eu),
            [.. jogo.Jogadores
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
            jogo.JogadoresPorLado, jogo.Piso, jogo.Genero, jogo.Vagas, jogo.PrecoAvulso, jogo.Intensidade, jogo.IdadeMinima, jogo.IdadeMaxima);
    }

    private static JogadorNoJogo Jogador(Jogo jogo, JogadorDoJogo jogador) =>
        new(jogador.UsuarioId, jogador.Usuario.NomeDeExibicao, jogador.Usuario.PosicaoPrincipal, jogador.Origem, jogador.Resposta, jogo.PosicaoNaEspera(jogador));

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

    public static MembroDoMensal Membro(Membro membro) =>
        new(membro.UsuarioId, membro.Usuario.NomeDeExibicao, membro.Usuario.PosicaoPrincipal, membro.Papel);

    /// <summary>Nome de exibição de quem criou o mensal (o organizador mais antigo).</summary>
    private static string Organizador(Mensal mensal) =>
        mensal.Membros.Where(m => m.Papel == PapelNoMensal.Organizador).OrderBy(m => m.EntrouEm).First().Usuario.NomeDeExibicao;
}
