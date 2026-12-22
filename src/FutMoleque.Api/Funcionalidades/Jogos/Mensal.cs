using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Campos que o mensal e o jogo têm iguais (o jogo do mensal nasce com uma cópia deles).</summary>
public interface ICaracteristicasDoJogo
{
    string Nome { get; set; }
    string Local { get; set; }
    int JogadoresPorLado { get; set; }
    Piso Piso { get; set; }
    int Vagas { get; set; }
    decimal? PrecoAvulso { get; set; }
    Intensidade? Intensidade { get; set; }
}

public static class CaracteristicasDoJogo
{
    /// <summary>Copia os campos do corpo validado (nome e local sem espaços nas pontas).</summary>
    public static void Copiar(this ICaracteristicasDoJogo destino, ICamposDoJogo dados)
    {
        destino.Nome = dados.Nome.Trim();
        destino.Local = dados.Local.Trim();
        destino.JogadoresPorLado = dados.JogadoresPorLado!.Value;
        destino.Piso = dados.Piso!.Value;
        destino.Vagas = dados.Vagas!.Value;
        destino.PrecoAvulso = dados.PrecoAvulso;
        destino.Intensidade = dados.Intensidade;
    }

    public static void Copiar(this ICaracteristicasDoJogo destino, ICaracteristicasDoJogo origem)
    {
        destino.Nome = origem.Nome;
        destino.Local = origem.Local;
        destino.JogadoresPorLado = origem.JogadoresPorLado;
        destino.Piso = origem.Piso;
        destino.Vagas = origem.Vagas;
        destino.PrecoAvulso = origem.PrecoAvulso;
        destino.Intensidade = origem.Intensidade;
    }
}

/// <summary>
/// A pelada fixa: de 1 a 7 jogos por semana, cada um num dia da semana e horário (o grupo das regras de negócio).
/// Todos com a mesma duração; os horários valem no fuso do mensal. Vale pelos dias da semana, sem data de início.
/// </summary>
public class Mensal : ICaracteristicasDoJogo
{
    public const string FusoPadrao = "America/Sao_Paulo";

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Nome { get; set; } = "";
    /// <summary>Calculado pelo banco (maiúsculas e sem acento), para a busca.</summary>
    public string NomeNormalizado { get; private set; } = "";
    public string Local { get; set; } = "";
    public int DuracaoMinutos { get; private set; }
    public int JogadoresPorLado { get; set; }
    public Piso Piso { get; set; }
    /// <summary>O padrão dos jogos do mensal; cada jogo pode ter outro número.</summary>
    public int Vagas { get; set; }
    public decimal? PrecoAvulso { get; set; }
    public decimal? PrecoMensal { get; set; }
    public Intensidade? Intensidade { get; set; }
    public string Fuso { get; init; } = FusoPadrao;
    public string CodigoConvite { get; set; } = "";

    public List<Membro> Membros { get; } = [];
    public List<MensalHorario> Horarios { get; } = [];

    public TimeZoneInfo FusoHorario => Agenda.FusoHorario(Fuso);

    /// <summary>Por dia da semana (domingo primeiro) e horário.</summary>
    public IEnumerable<MensalHorario> HorariosEmOrdem => Horarios.OrderBy(h => h.DiaSemanaId).ThenBy(h => h.HorarioInicio);

    public static Mensal Criar(MensalRequisicao corpo, Usuario organizador, string codigoConvite, DateTimeOffset agora)
    {
        var mensal = new Mensal { CodigoConvite = codigoConvite };
        mensal.Salvar(corpo);
        mensal.Membros.Add(new Membro { MensalId = mensal.Id, UsuarioId = organizador.Id, Papel = PapelNoMensal.Organizador, EntrouEm = agora });
        return mensal;
    }

    public void Salvar(MensalRequisicao corpo)
    {
        this.Copiar(corpo);
        PrecoMensal = corpo.PrecoMensal;
        DuracaoMinutos = corpo.DuracaoMinutos!.Value;
        SalvarHorarios(corpo.Horarios);
    }

    /// <summary>
    /// Troca os horários pelos pedidos. Mantém (com os jogos) o horário pedido pelo id ou, sem id, o que já tem o mesmo
    /// dia e hora; os que sobram saem e os pedidos sem par viram horários novos.
    /// </summary>
    private void SalvarHorarios(IEnumerable<HorarioRequisicao> pedidos)
    {
        var livres = Horarios.ToList();
        var pedidosComPar = pedidos.Select(p => (Pedido: p, Horario: Tirar(livres, h => h.Id == p.Id))).ToList();
        var salvos = new List<MensalHorario>();
        foreach (var (pedido, porId) in pedidosComPar)
        {
            var dia = pedido.DiaDaSemana!.Value;
            var horario = Agenda.Horario(pedido.HorarioInicio);
            var salvo = porId ?? Tirar(livres, h => h.DiaSemanaId == dia && h.HorarioInicio == horario) ?? new MensalHorario { MensalId = Id };
            salvo.DiaSemanaId = dia;
            salvo.HorarioInicio = horario;
            salvos.Add(salvo);
        }

        Horarios.RemoveAll(h => !salvos.Contains(h));
        Horarios.AddRange(salvos.Where(h => !Horarios.Contains(h)));
    }

    private static MensalHorario? Tirar(List<MensalHorario> livres, Func<MensalHorario, bool> condicao)
    {
        var achado = livres.FirstOrDefault(condicao);
        if (achado is not null)
            livres.Remove(achado);
        return achado;
    }

    /// <summary>O jogo do horário que cai nessa data, pela regra do mensal (gerado ou não).</summary>
    public Intervalo IntervaloEm(MensalHorario horario, DateOnly data) =>
        Agenda.Intervalo(data, horario.HorarioInicio, DuracaoMinutos, FusoHorario);

    /// <summary>A data de cada jogo do horário pela regra: o dia da semana dele.</summary>
    public bool TemJogoEm(MensalHorario horario, DateOnly data) => (int)data.DayOfWeek == (int)horario.DiaSemanaId;

    public Membro? MembroDe(Guid usuarioId) => Membros.FirstOrDefault(m => m.UsuarioId == usuarioId);

    /// <summary>Quem criou o mensal (o organizador mais antigo).</summary>
    public Membro QuemOrganiza() => Membros.Where(m => m.Papel == PapelNoMensal.Organizador).OrderBy(m => m.EntrouEm).First();

    /// <summary>Organizador ou administrador: manda no mensal e em todos os jogos dele (inclusive os avulsos do mensal).</summary>
    public bool AdministradoPor(Guid usuarioId) => MembroDe(usuarioId)?.Administra == true;

    /// <summary>Os escolhidos viram administradores e os outros mensalistas. O organizador segue organizador.</summary>
    public void DefinirAdministradores(IReadOnlyCollection<Guid> escolhidos)
    {
        foreach (var membro in Membros.Where(m => m.Papel != PapelNoMensal.Organizador))
            membro.Papel = escolhidos.Contains(membro.UsuarioId) ? PapelNoMensal.Administrador : PapelNoMensal.Mensalista;
    }

    /// <summary>Organizador, administradores e depois os mensalistas, cada grupo por nome. Precisa dos usuários carregados.</summary>
    public IEnumerable<Membro> MembrosEmOrdem => Membros
        .OrderBy(m => m.Papel switch { PapelNoMensal.Organizador => 0, PapelNoMensal.Administrador => 1, _ => 2 })
        .ThenBy(m => m.Usuario.NomeDeExibicao, StringComparer.CurrentCultureIgnoreCase);
}

/// <summary>Um jogo da semana do mensal: o dia da semana e o horário de início.</summary>
public class MensalHorario
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid MensalId { get; init; }
    public DiaDaSemana DiaSemanaId { get; set; }
    public TimeOnly HorarioInicio { get; set; }
}

/// <summary>Os 7 dias da semana (0 = domingo a 6 = sábado), carregados pela migração.</summary>
public class DiaSemana
{
    public DiaDaSemana Id { get; init; }
    public string Nome { get; init; } = "";

    public static readonly DiaSemana[] Todos =
    [
        new() { Id = DiaDaSemana.Domingo, Nome = "Domingo" },
        new() { Id = DiaDaSemana.Segunda, Nome = "Segunda-feira" },
        new() { Id = DiaDaSemana.Terca, Nome = "Terça-feira" },
        new() { Id = DiaDaSemana.Quarta, Nome = "Quarta-feira" },
        new() { Id = DiaDaSemana.Quinta, Nome = "Quinta-feira" },
        new() { Id = DiaDaSemana.Sexta, Nome = "Sexta-feira" },
        new() { Id = DiaDaSemana.Sabado, Nome = "Sábado" },
    ];
}

/// <summary>Quem está no mensal: o organizador (que também joga), os administradores e os mensalistas.</summary>
public class Membro
{
    public Guid MensalId { get; init; }
    public Guid UsuarioId { get; init; }
    public Usuario Usuario { get; init; } = null!;
    public PapelNoMensal Papel { get; set; }
    public DateTimeOffset EntrouEm { get; init; }

    public bool Administra => Papel != PapelNoMensal.Mensalista;

    /// <summary>No jogo, o administrador do mensal é mensalista (na frente do convidado na espera, como os outros).</summary>
    public OrigemNoJogo OrigemNoJogo => Papel == PapelNoMensal.Organizador ? OrigemNoJogo.Organizador : OrigemNoJogo.Mensalista;
}
