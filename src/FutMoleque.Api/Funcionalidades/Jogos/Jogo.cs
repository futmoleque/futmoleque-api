using System.Linq.Expressions;
using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Um jogo numa data: o da semana do mensal (gerado sozinho) ou um avulso (solto ou de um mensal).
/// Início e fim guardados em UTC; data e horário de exibição no fuso do jogo.
/// </summary>
public class Jogo : ICaracteristicasDoJogo
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? MensalId { get; init; }
    public Mensal? Mensal { get; init; }
    public TipoDeJogo Tipo { get; init; }
    /// <summary>Só no jogo do tipo mensal: o horário do mensal de onde ele veio (vazio se o horário saiu do mensal).</summary>
    public Guid? MensalHorarioId { get; init; }
    /// <summary>Só no jogo do tipo mensal: a data do jogo pela regra (única por horário). Não muda ao editar o jogo.</summary>
    public DateOnly? Ocorrencia { get; init; }
    public string Nome { get; set; } = "";
    /// <summary>Calculado pelo banco (maiúsculas e sem acento), para a busca.</summary>
    public string NomeNormalizado { get; private set; } = "";
    public string Local { get; set; } = "";
    public int JogadoresPorLado { get; set; }
    public Piso Piso { get; set; }
    public int Vagas { get; set; }
    /// <summary>Só no jogo do tipo mensal: um admin mudou as vagas só deste, então editar o mensal não mexe nelas.</summary>
    public bool VagasProprias { get; private set; }
    public decimal? PrecoAvulso { get; set; }
    public Intensidade? Intensidade { get; set; }
    public string Fuso { get; init; } = Mensal.FusoPadrao;
    public DateTimeOffset Inicio { get; private set; }
    /// <summary>O fim marcado (início + duração). Para a situação e as listas vale o FimEfetivo.</summary>
    public DateTimeOffset Fim { get; private set; }
    /// <summary>Quando um admin encerrou a partida (nulo se não encerrou): a partir daí esse é o fim do jogo.</summary>
    public DateTimeOffset? EncerradoEm { get; private set; }
    /// <summary>
    /// Quando um admin finalizou as estatísticas e abriu a votação (nulo se não finalizou: ela abre sozinha 1 h 30 min depois do fim).
    /// Nos jogos que terminaram antes desta regra, a migração gravou o fim.
    /// </summary>
    public DateTimeOffset? VotacaoAbertaEm { get; private set; }
    /// <summary>Quando um admin finalizou a votação antes das 24 h (nulo se não finalizou).</summary>
    public DateTimeOffset? AvaliacaoEncerradaEm { get; private set; }
    /// <summary>Quando um admin publicou o ranking (nulo se não publicou; no fim do prazo da votação ele sai sozinho, sem gravar nada).</summary>
    public DateTimeOffset? RankingPublicadoEm { get; private set; }
    /// <summary>
    /// A nota da partida soma as estatísticas e pune quem não votou. Falso só nos jogos que terminaram antes desta regra (a migração
    /// marcou): eles ficam com a nota só das estrelas.
    /// </summary>
    public bool NotaComEstatisticas { get; private set; } = true;
    /// <summary>No banco só agendado ou cancelado; a situação que vale (com emAndamento e finalizado) sai de SituacaoEm.</summary>
    public SituacaoDoJogo Situacao { get; private set; } = SituacaoDoJogo.Agendado;
    /// <summary>Só no avulso solto: o código do convite (o avulso de um mensal usa o convite do mensal).</summary>
    public string? CodigoConvite { get; set; }

    /// <summary>Todas as linhas do jogo, inclusive as de quem um admin tirou; as regras e as respostas usam Ativos.</summary>
    public List<JogadorDoJogo> Jogadores { get; } = [];

    /// <summary>Quem está no jogo: sem os que um admin tirou.</summary>
    public IEnumerable<JogadorDoJogo> Ativos => Jogadores.Where(j => !j.Removido);

    /// <summary>Para as consultas ao banco: os jogos de onde um admin não tirou o usuário (quem foi tirado nem vê o jogo).</summary>
    public static Expression<Func<Jogo, bool>> SemRemocaoDe(Guid usuarioId) =>
        j => !j.Jogadores.Any(x => x.UsuarioId == usuarioId && x.RemovidoEm != null);

    /// <summary>Quem vê o jogo: os jogadores dele e os membros do mensal, menos quem um admin tirou.</summary>
    public static Expression<Func<Jogo, bool>> VisivelPara(Guid usuarioId) =>
        j => !j.Jogadores.Any(x => x.UsuarioId == usuarioId && x.RemovidoEm != null)
            && (j.Jogadores.Any(x => x.UsuarioId == usuarioId) || (j.Mensal != null && j.Mensal.Membros.Any(m => m.UsuarioId == usuarioId)));

    /// <summary>Para as consultas: já acabou (encerrado por um admin ou pelo horário) e não foi cancelado.</summary>
    public static Expression<Func<Jogo, bool>> Terminado(DateTimeOffset agora) =>
        j => j.Situacao != SituacaoDoJogo.Cancelado && (j.EncerradoEm ?? j.Fim) <= agora;

    /// <summary>Para as consultas: a mesma regra de FaseDaAvaliacaoEm para a fase publicada (por um admin ou no prazo).</summary>
    public static Expression<Func<Jogo, bool>> ComRankingPublicado(DateTimeOffset agora)
    {
        var (votacao, fim) = LimitesDoPrazo(agora);
        return j => j.Situacao == SituacaoDoJogo.Agendado
            && (j.RankingPublicadoEm != null || (j.VotacaoAbertaEm != null ? j.VotacaoAbertaEm <= votacao : (j.EncerradoEm ?? j.Fim) <= fim));
    }

    /// <summary>
    /// Para as consultas: o prazo da votação já venceu nesse instante se ela abriu até `Votacao` ou, quando nenhum admin a abriu, se o jogo
    /// terminou até `Fim` (a mesma conta de PrazoDaAvaliacao).
    /// </summary>
    public static (DateTimeOffset Votacao, DateTimeOffset Fim) LimitesDoPrazo(DateTimeOffset instante)
    {
        var votacao = instante.ToUniversalTime() - DuracaoDaVotacao;
        return (votacao, votacao - DuracaoDoLancamento);
    }

    /// <summary>Para as consultas: a mesma regra de OrganizadoPor.</summary>
    public static Expression<Func<Jogo, bool>> OrganizadosPor(Guid usuarioId) =>
        j => j.Mensal != null
            ? j.Mensal.Membros.Any(m => m.UsuarioId == usuarioId && m.Papel == PapelNoMensal.Organizador)
            : j.Jogadores.Any(x => x.UsuarioId == usuarioId && x.Origem == OrigemNoJogo.Organizador);

    public const int MaximoDeTimes = 6;

    /// <summary>Depois do fim do jogo, até quando os admins fecham as estatísticas; passou disso, a votação abre sozinha.</summary>
    public static readonly TimeSpan DuracaoDoLancamento = TimeSpan.FromMinutes(90);
    /// <summary>Quanto dura a votação, a contar da abertura dela.</summary>
    public static readonly TimeSpan DuracaoDaVotacao = TimeSpan.FromHours(24);

    public TimeZoneInfo FusoHorario => Agenda.FusoHorario(Fuso);
    public bool Cancelado => Situacao == SituacaoDoJogo.Cancelado;

    /// <summary>O fim que vale: quando a partida foi encerrada, senão o fim marcado. Nas consultas: (j.EncerradoEm ?? j.Fim).</summary>
    public DateTimeOffset FimEfetivo => EncerradoEm ?? Fim;

    /// <summary>Pelo relógio, sem tarefa agendada: agendado antes do início, emAndamento até o fim efetivo e finalizado depois.</summary>
    public SituacaoDoJogo SituacaoEm(DateTimeOffset agora) =>
        Cancelado ? SituacaoDoJogo.Cancelado
        : agora < Inicio ? SituacaoDoJogo.Agendado
        : agora < FimEfetivo ? SituacaoDoJogo.EmAndamento
        : SituacaoDoJogo.Finalizado;

    /// <summary>Quando a votação abre: ao finalizarem as estatísticas, senão 1 h 30 min depois do fim efetivo.</summary>
    public DateTimeOffset AberturaDaVotacao => VotacaoAbertaEm ?? FimEfetivo + DuracaoDoLancamento;

    /// <summary>Até quando a votação fica aberta: 24 h depois de abrir. Passou disso, o ranking sai sozinho.</summary>
    public DateTimeOffset PrazoDaAvaliacao => AberturaDaVotacao + DuracaoDaVotacao;

    /// <summary>
    /// Fase da avaliação pelo relógio, sem tarefa agendada: aguardando antes do fim (e no jogo cancelado); publicada quando
    /// um admin publicou ou o prazo passou; encerrada quando um admin finalizou a votação; lancamento até a votação abrir; senão aberta.
    /// O que um admin já gravou vale antes do relógio: nada volta de fase.
    /// </summary>
    public FaseDaAvaliacao FaseDaAvaliacaoEm(DateTimeOffset agora) =>
        Cancelado || agora < FimEfetivo ? FaseDaAvaliacao.Aguardando
        : RankingPublicadoEm is not null || agora >= PrazoDaAvaliacao ? FaseDaAvaliacao.Publicada
        : AvaliacaoEncerradaEm is not null ? FaseDaAvaliacao.Encerrada
        : agora < AberturaDaVotacao ? FaseDaAvaliacao.Lancamento
        : FaseDaAvaliacao.Aberta;

    /// <summary>Quando o ranking saiu: a publicação do admin, senão o prazo (saiu sozinho). Nulo enquanto não saiu.</summary>
    public DateTimeOffset? RankingSaiuEm(DateTimeOffset agora) =>
        FaseDaAvaliacaoEm(agora) == FaseDaAvaliacao.Publicada ? RankingPublicadoEm ?? PrazoDaAvaliacao : null;

    /// <summary>Um admin finalizou as estatísticas (no lançamento): a votação abre agora, por 24 h.</summary>
    public void AbrirVotacao(DateTimeOffset agora) => VotacaoAbertaEm = agora.ToUniversalTime();

    /// <summary>Um admin fechou a avaliação (aberta): ninguém mais manda notas; os admins seguem com as estatísticas.</summary>
    public void EncerrarAvaliacao(DateTimeOffset agora) => AvaliacaoEncerradaEm = agora.ToUniversalTime();

    /// <summary>Um admin publicou o ranking (depois do fim): a avaliação fecha e notas e estatísticas travam.</summary>
    public void PublicarRanking(DateTimeOffset agora) => RankingPublicadoEm = agora.ToUniversalTime();

    /// <summary>Os participantes da partida: os confirmados (fora da espera). Depois do fim a lista já está congelada.</summary>
    public IEnumerable<JogadorDoJogo> Participantes => Ativos.Where(j => j.Confirmado);

    public bool ParticipouDe(Guid usuarioId) => JogadorDe(usuarioId) is { Confirmado: true };

    /// <summary>A duração marcada (a do formulário), mesmo que a partida tenha sido encerrada antes.</summary>
    public int DuracaoMinutos => (int)(Fim - Inicio).TotalMinutes;

    /// <summary>O jogo do horário do mensal nessa data, com os membros convidados.</summary>
    public static Jogo DaSemana(Mensal mensal, MensalHorario horario, DateOnly data, DateTimeOffset agora)
    {
        var jogo = new Jogo { MensalId = mensal.Id, MensalHorarioId = horario.Id, Tipo = TipoDeJogo.Mensal, Ocorrencia = data, Fuso = mensal.Fuso };
        jogo.SeguirMensal(mensal, horario);
        foreach (var membro in mensal.Membros)
            jogo.Convidar(membro.UsuarioId, membro.OrigemNoJogo, agora);
        return jogo;
    }

    /// <summary>Avulso solto: quem cria é o organizador e o primeiro convidado.</summary>
    public static Jogo AvulsoSolto(DadosDoJogo dados, Guid organizadorId, string codigoConvite, DateTimeOffset agora)
    {
        var jogo = new Jogo { Tipo = TipoDeJogo.Avulso, CodigoConvite = codigoConvite };
        jogo.Salvar(dados);
        jogo.Convidar(organizadorId, OrigemNoJogo.Organizador, agora);
        return jogo;
    }

    /// <summary>Avulso de um mensal: os membros do mensal são convidados (sem prioridade sobre ninguém).</summary>
    public static Jogo AvulsoDoMensal(Mensal mensal, DadosDoJogo dados, DateTimeOffset agora)
    {
        var jogo = new Jogo { MensalId = mensal.Id, Mensal = mensal, Tipo = TipoDeJogo.Avulso, Fuso = mensal.Fuso };
        jogo.Salvar(dados);
        foreach (var membro in mensal.Membros)
            jogo.Convidar(membro.UsuarioId, membro.OrigemNoJogo, agora);
        return jogo;
    }

    /// <summary>O intervalo que os dados pedem, no fuso do jogo.</summary>
    public Intervalo IntervaloDe(DadosDoJogo dados) =>
        Agenda.Intervalo(dados.Data!.Value, Agenda.Horario(dados.HorarioInicio), dados.DuracaoMinutos!.Value, FusoHorario);

    /// <summary>Editar o jogo (ou criar o avulso): os campos, a data, o horário e a duração.</summary>
    public void Salvar(DadosDoJogo dados)
    {
        if (Tipo == TipoDeJogo.Mensal && dados.Vagas != Vagas)
            VagasProprias = dados.Vagas != Mensal?.Vagas;
        this.Copiar(dados);
        Programar(IntervaloDe(dados));
        PreencherVagas();
    }

    public void Cancelar() => Situacao = SituacaoDoJogo.Cancelado;

    /// <summary>Um admin encerrou a partida (em andamento): o fim passa a ser agora e o lançamento das estatísticas começa.</summary>
    public void Encerrar(DateTimeOffset agora) => EncerradoEm = agora.ToUniversalTime();

    /// <summary>
    /// O mensal foi editado: o jogo da semana passa a ter os dados e o horário novos. As vagas são por jogo: se um admin
    /// mudou as deste, elas ficam.
    /// </summary>
    public void SeguirMensal(Mensal mensal, MensalHorario horario)
    {
        var vagas = VagasProprias ? Vagas : mensal.Vagas;
        this.Copiar(mensal);
        Vagas = vagas;
        Programar(mensal.IntervaloEm(horario, Ocorrencia!.Value));
        PreencherVagas();
    }

    public void Programar(Intervalo intervalo)
    {
        Inicio = intervalo.Inicio.ToUniversalTime();
        Fim = intervalo.Fim.ToUniversalTime();
    }

    /// <summary>Organizador do mensal (no jogo do mensal e no avulso dele) ou quem criou o avulso solto. Precisa dos membros carregados.</summary>
    public bool OrganizadoPor(Guid usuarioId) =>
        Mensal is not null
            ? Mensal.MembroDe(usuarioId)?.Papel == PapelNoMensal.Organizador
            : JogadorDe(usuarioId)?.Origem == OrigemNoJogo.Organizador;

    /// <summary>
    /// Organizador ou administrador. No jogo do mensal (e no avulso dele) valem os admins do mensal; no avulso solto,
    /// quem criou e os jogadores escolhidos. Precisa dos membros carregados.
    /// </summary>
    public bool AdministradoPor(Guid usuarioId) =>
        Mensal is not null
            ? Mensal.AdministradoPor(usuarioId)
            : JogadorDe(usuarioId) is { } jogador && (jogador.Origem == OrigemNoJogo.Organizador || jogador.Administrador);

    /// <summary>O organizador do mensal ou quem criou o avulso solto. Precisa dos membros e dos usuários carregados.</summary>
    public Usuario QuemOrganiza() =>
        Mensal is not null ? Mensal.QuemOrganiza().Usuario : Ativos.First(j => j.Origem == OrigemNoJogo.Organizador).Usuario;

    /// <summary>Com que origem a pessoa entra no jogo: a dela no mensal, senão convidado.</summary>
    public OrigemNoJogo OrigemDe(Guid usuarioId) => Mensal?.MembroDe(usuarioId)?.OrigemNoJogo ?? OrigemNoJogo.Convidado;

    /// <summary>Só no avulso solto: os escolhidos viram administradores e os outros deixam de ser (o organizador segue admin).</summary>
    public void DefinirAdministradores(IReadOnlyCollection<Guid> escolhidos)
    {
        foreach (var jogador in Ativos)
            jogador.Administrador = jogador.Origem != OrigemNoJogo.Organizador && escolhidos.Contains(jogador.UsuarioId);
    }

    /// <summary>Substitui os times (o 1º da lista é o time 1); quem não vem fica sem time. Só com confirmados.</summary>
    public void DefinirTimes(IReadOnlyList<Guid[]> times)
    {
        foreach (var jogador in Jogadores)
            jogador.Time = null;
        for (var i = 0; i < times.Count; i++)
            foreach (var usuarioId in times[i])
                JogadorDe(usuarioId)!.Time = i + 1;
    }

    /// <summary>O jogador que está no jogo (quem um admin tirou não conta).</summary>
    public JogadorDoJogo? JogadorDe(Guid usuarioId) => Ativos.FirstOrDefault(j => j.UsuarioId == usuarioId);

    /// <summary>A linha do jogador, inclusive a de quem um admin tirou.</summary>
    public JogadorDoJogo? LinhaDe(Guid usuarioId) => Jogadores.FirstOrDefault(j => j.UsuarioId == usuarioId);

    /// <summary>
    /// Convida quem ainda não tem linha no jogo. Convidar de novo não duplica nem traz de volta quem um admin tirou
    /// (só AdicionarDeNovo traz).
    /// </summary>
    public void Convidar(Guid usuarioId, OrigemNoJogo origem, DateTimeOffset agora)
    {
        if (LinhaDe(usuarioId) is null)
            Jogadores.Add(new JogadorDoJogo { JogoId = Id, UsuarioId = usuarioId, Origem = origem, ConvidadoEm = agora });
    }

    /// <summary>Um admin põe o jogador no jogo: convida quem não tem linha e traz de volta (pendente) quem tinha sido tirado.</summary>
    public JogadorDoJogo AdicionarDeNovo(Guid usuarioId, OrigemNoJogo origem, DateTimeOffset agora)
    {
        Convidar(usuarioId, origem, agora);
        var jogador = LinhaDe(usuarioId)!;
        jogador.RemovidoEm = null;
        return jogador;
    }

    public int Confirmados => Ativos.Count(j => j.Confirmado);

    /// <summary>Lista de espera: mensalista (e organizador) na frente do convidado, depois por ordem de resposta.</summary>
    public IEnumerable<JogadorDoJogo> Espera => Ativos
        .Where(j => j.Resposta == RespostaDePresenca.Vou && j.NaEspera)
        .OrderBy(j => j.Origem == OrigemNoJogo.Convidado)
        .ThenBy(j => j.RespondidoEm);

    /// <summary>1 = o próximo a entrar; null fora da espera.</summary>
    public int? PosicaoNaEspera(JogadorDoJogo jogador) =>
        jogador.NaEspera ? Espera.TakeWhile(j => j != jogador).Count() + 1 : null;

    /// <summary>
    /// Vou ou Não vou. Lotado, o Vou entra na lista de espera; quem sai libera a vaga para o primeiro da espera.
    /// Repetir a mesma resposta não muda nada (quem está na espera não perde o lugar). Quem sai perde o time.
    /// </summary>
    public void Responder(JogadorDoJogo jogador, RespostaDePresenca resposta, DateTimeOffset agora)
    {
        if (jogador.Resposta == resposta)
            return;

        var lotado = Confirmados >= Vagas;
        jogador.Resposta = resposta;
        jogador.RespondidoEm = agora;
        jogador.NaEspera = resposta == RespostaDePresenca.Vou && lotado;
        jogador.Time = null;
        PreencherVagas();
    }

    /// <summary>
    /// Presença marcada por um admin. Antes do início vale a regra do Responder (lotado: espera); com o jogo rolando,
    /// o Vou confirma sem limite de vagas (quem chegou está jogando).
    /// </summary>
    public void Ajustar(JogadorDoJogo jogador, RespostaDePresenca resposta, DateTimeOffset agora)
    {
        if (resposta != RespostaDePresenca.Vou || agora < Inicio)
        {
            Responder(jogador, resposta, agora);
            return;
        }
        if (jogador.Confirmado)
            return;

        jogador.Resposta = RespostaDePresenca.Vou;
        jogador.RespondidoEm = agora;
        jogador.NaEspera = false;
    }

    /// <summary>
    /// Disse Vou e não foi (depois do fim, com a avaliação aberta): deixa de ser participante. A espera não anda, porque o jogo
    /// já acabou.
    /// </summary>
    public static void MarcarQueNaoFoi(JogadorDoJogo jogador, DateTimeOffset agora)
    {
        jogador.Resposta = RespostaDePresenca.NaoVou;
        jogador.RespondidoEm = agora;
        jogador.Time = null;
    }

    /// <summary>
    /// Um admin tira o jogador do jogo: a linha fica marcada (some das listas e nada o convida de novo) e volta a pendente,
    /// sem ser admin. Se ele ocupava vaga, entra o primeiro da espera.
    /// </summary>
    public void Remover(JogadorDoJogo jogador, DateTimeOffset agora)
    {
        jogador.RemovidoEm = agora;
        jogador.Resposta = RespostaDePresenca.Pendente;
        jogador.RespondidoEm = null;
        jogador.NaEspera = false;
        jogador.Administrador = false;
        jogador.Time = null;
        PreencherVagas();
    }

    /// <summary>Saiu do mensal: a linha do jogo sai junto (entrar no mensal de novo convida outra vez). A espera anda.</summary>
    public void Excluir(JogadorDoJogo jogador)
    {
        Jogadores.Remove(jogador);
        PreencherVagas();
    }

    /// <summary>Sobrou vaga (alguém saiu ou o número de vagas aumentou): entra o primeiro da espera.</summary>
    public void PreencherVagas()
    {
        foreach (var proximo in Espera.ToList())
        {
            if (Confirmados >= Vagas)
                return;
            proximo.NaEspera = false;
        }
    }

    public Intervalo Intervalo => new(Inicio, Fim);
    public DateTimeOffset InicioNoFuso => TimeZoneInfo.ConvertTime(Inicio, FusoHorario);
    public DateTimeOffset FimEfetivoNoFuso => TimeZoneInfo.ConvertTime(FimEfetivo, FusoHorario);
    public DateTimeOffset? EncerradoEmNoFuso => EncerradoEm is { } encerrado ? TimeZoneInfo.ConvertTime(encerrado, FusoHorario) : null;
}

/// <summary>Convidado do jogo e a resposta dele (Vou / Não vou).</summary>
public class JogadorDoJogo
{
    public Guid JogoId { get; init; }
    public Guid UsuarioId { get; init; }
    public Usuario Usuario { get; init; } = null!;
    public OrigemNoJogo Origem { get; init; }
    public RespostaDePresenca Resposta { get; set; } = RespostaDePresenca.Pendente;
    /// <summary>Disse Vou com o jogo lotado: espera uma vaga.</summary>
    public bool NaEspera { get; set; }
    public DateTimeOffset? RespondidoEm { get; set; }
    public DateTimeOffset ConvidadoEm { get; init; }
    /// <summary>Só no avulso solto: escolhido como administrador (o organizador já é, sem precisar disto).</summary>
    public bool Administrador { get; set; }
    /// <summary>De 1 a 6 (Time A, B, C...); nulo sem time. Só confirmado tem time.</summary>
    public int? Time { get; set; }
    /// <summary>Quando um admin tirou o jogador deste jogo; vazio para quem está no jogo.</summary>
    public DateTimeOffset? RemovidoEm { get; set; }

    public bool Removido => RemovidoEm is not null;
    public bool Confirmado => Resposta == RespostaDePresenca.Vou && !NaEspera;
}
