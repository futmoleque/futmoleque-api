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
    /// <summary>Só no jogo do tipo mensal: a semana a que ele pertence (único por mensal). Não muda ao editar o jogo.</summary>
    public DateOnly? Ocorrencia { get; init; }
    public string Nome { get; set; } = "";
    public string Local { get; set; } = "";
    public int JogadoresPorLado { get; set; }
    public Piso Piso { get; set; }
    public Genero Genero { get; set; }
    public int Vagas { get; set; }
    public decimal? PrecoAvulso { get; set; }
    public Intensidade? Intensidade { get; set; }
    public int? IdadeMinima { get; set; }
    public int? IdadeMaxima { get; set; }
    public string Fuso { get; init; } = Mensal.FusoPadrao;
    public DateTimeOffset Inicio { get; private set; }
    public DateTimeOffset Fim { get; private set; }
    public SituacaoDoJogo Situacao { get; private set; } = SituacaoDoJogo.Agendado;
    /// <summary>Só no avulso solto: o código do convite (o avulso de um mensal usa o convite do mensal).</summary>
    public string? CodigoConvite { get; set; }
    public DateTimeOffset CriadoEm { get; init; }

    public List<JogadorDoJogo> Jogadores { get; } = [];

    public TimeZoneInfo FusoHorario => Agenda.FusoHorario(Fuso);
    public bool Agendado => Situacao == SituacaoDoJogo.Agendado;
    public int DuracaoMinutos => (int)(Fim - Inicio).TotalMinutes;

    /// <summary>O jogo da semana do mensal, com os membros convidados.</summary>
    public static Jogo DaSemana(Mensal mensal, DateOnly data, DateTimeOffset agora)
    {
        var jogo = new Jogo { MensalId = mensal.Id, Tipo = TipoDeJogo.Mensal, Ocorrencia = data, Fuso = mensal.Fuso, CriadoEm = agora };
        jogo.SeguirMensal(mensal);
        foreach (var membro in mensal.Membros)
            jogo.Convidar(membro.UsuarioId, membro.OrigemNoJogo, agora);
        return jogo;
    }

    /// <summary>Avulso solto: quem cria é o organizador e o primeiro convidado.</summary>
    public static Jogo AvulsoSolto(DadosDoJogo dados, Guid organizadorId, string codigoConvite, DateTimeOffset agora)
    {
        var jogo = new Jogo { Tipo = TipoDeJogo.Avulso, CodigoConvite = codigoConvite, CriadoEm = agora };
        jogo.Salvar(dados);
        jogo.Convidar(organizadorId, OrigemNoJogo.Organizador, agora);
        return jogo;
    }

    /// <summary>Avulso de um mensal: os membros do mensal são convidados (sem prioridade sobre ninguém).</summary>
    public static Jogo AvulsoDoMensal(Mensal mensal, DadosDoJogo dados, DateTimeOffset agora)
    {
        var jogo = new Jogo { MensalId = mensal.Id, Mensal = mensal, Tipo = TipoDeJogo.Avulso, Fuso = mensal.Fuso, CriadoEm = agora };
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
        this.Copiar(dados);
        Programar(IntervaloDe(dados));
    }

    public void Cancelar() => Situacao = SituacaoDoJogo.Cancelado;

    /// <summary>O mensal foi editado: o jogo da semana passa a ter os dados e o horário novos.</summary>
    public void SeguirMensal(Mensal mensal)
    {
        this.Copiar(mensal);
        Programar(mensal.IntervaloEm(Ocorrencia!.Value));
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

    public JogadorDoJogo? JogadorDe(Guid usuarioId) => Jogadores.FirstOrDefault(j => j.UsuarioId == usuarioId);

    /// <summary>Convida quem ainda não está no jogo (convidar de novo não duplica).</summary>
    public void Convidar(Guid usuarioId, OrigemNoJogo origem, DateTimeOffset agora)
    {
        if (JogadorDe(usuarioId) is null)
            Jogadores.Add(new JogadorDoJogo { JogoId = Id, UsuarioId = usuarioId, Origem = origem, ConvidadoEm = agora });
    }

    public int Confirmados => Jogadores.Count(j => j.Confirmado);

    public Intervalo Intervalo => new(Inicio, Fim);
    public DateTimeOffset InicioNoFuso => TimeZoneInfo.ConvertTime(Inicio, FusoHorario);
    public DateTimeOffset FimNoFuso => TimeZoneInfo.ConvertTime(Fim, FusoHorario);
}

/// <summary>Convidado do jogo e a resposta dele (Vou / Não vou).</summary>
public class JogadorDoJogo
{
    public Guid JogoId { get; init; }
    public Guid UsuarioId { get; init; }
    public Usuario Usuario { get; init; } = null!;
    public OrigemNoJogo Origem { get; init; }
    public RespostaDePresenca Resposta { get; set; } = RespostaDePresenca.Pendente;
    public DateTimeOffset ConvidadoEm { get; init; }

    public bool Confirmado => Resposta == RespostaDePresenca.Vou;
}
