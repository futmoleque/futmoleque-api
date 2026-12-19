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

    public static MinhaPresenca? MinhaPresenca(Jogo jogo, Guid eu) =>
        jogo.JogadorDe(eu) is { } jogador ? new MinhaPresenca(jogador.Resposta, null) : null;

    public static MembroDoMensal Membro(Membro membro) =>
        new(membro.UsuarioId, membro.Usuario.NomeDeExibicao, membro.Usuario.PosicaoPrincipal, membro.Papel);

    /// <summary>Nome de exibição de quem criou o mensal (o organizador mais antigo).</summary>
    private static string Organizador(Mensal mensal) =>
        mensal.Membros.Where(m => m.Papel == PapelNoMensal.Organizador).OrderBy(m => m.EntrouEm).First().Usuario.NomeDeExibicao;
}
