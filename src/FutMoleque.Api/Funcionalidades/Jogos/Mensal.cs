using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Campos que o mensal e o jogo têm iguais (o jogo do mensal nasce com uma cópia deles).</summary>
public interface ICaracteristicasDoJogo
{
    string Nome { get; set; }
    string Local { get; set; }
    int JogadoresPorLado { get; set; }
    Piso Piso { get; set; }
    Genero Genero { get; set; }
    int Vagas { get; set; }
    decimal? PrecoAvulso { get; set; }
    Intensidade? Intensidade { get; set; }
    int? IdadeMinima { get; set; }
    int? IdadeMaxima { get; set; }
}

public static class CaracteristicasDoJogo
{
    /// <summary>Copia os campos do corpo validado (nome e local sem espaços nas pontas).</summary>
    public static void Copiar(this ICaracteristicasDoJogo destino, DadosDoJogo dados)
    {
        destino.Nome = dados.Nome.Trim();
        destino.Local = dados.Local.Trim();
        destino.JogadoresPorLado = dados.JogadoresPorLado!.Value;
        destino.Piso = dados.Piso!.Value;
        destino.Genero = dados.Genero!.Value;
        destino.Vagas = dados.Vagas!.Value;
        destino.PrecoAvulso = dados.PrecoAvulso;
        destino.Intensidade = dados.Intensidade;
        destino.IdadeMinima = dados.IdadeMinima;
        destino.IdadeMaxima = dados.IdadeMaxima;
    }

    public static void Copiar(this ICaracteristicasDoJogo destino, ICaracteristicasDoJogo origem)
    {
        destino.Nome = origem.Nome;
        destino.Local = origem.Local;
        destino.JogadoresPorLado = origem.JogadoresPorLado;
        destino.Piso = origem.Piso;
        destino.Genero = origem.Genero;
        destino.Vagas = origem.Vagas;
        destino.PrecoAvulso = origem.PrecoAvulso;
        destino.Intensidade = origem.Intensidade;
        destino.IdadeMinima = origem.IdadeMinima;
        destino.IdadeMaxima = origem.IdadeMaxima;
    }
}

/// <summary>
/// A pelada fixa: toda semana, no mesmo dia e horário (o grupo das regras de negócio).
/// O dia da semana sai da data do 1º jogo; os horários valem no fuso do mensal.
/// </summary>
public class Mensal : ICaracteristicasDoJogo
{
    public const string FusoPadrao = "America/Sao_Paulo";

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public string Nome { get; set; } = "";
    public string Local { get; set; } = "";
    public DiaDaSemana DiaSemana { get; private set; }
    public TimeOnly HorarioInicio { get; private set; }
    public int DuracaoMinutos { get; private set; }
    public int JogadoresPorLado { get; set; }
    public Piso Piso { get; set; }
    public Genero Genero { get; set; }
    public int Vagas { get; set; }
    public decimal? PrecoAvulso { get; set; }
    public decimal? PrecoMensal { get; set; }
    public Intensidade? Intensidade { get; set; }
    public int? IdadeMinima { get; set; }
    public int? IdadeMaxima { get; set; }
    public string Fuso { get; init; } = FusoPadrao;
    /// <summary>Data do 1º jogo (ou, depois de editar, do próximo): nenhum jogo do mensal é gerado antes dela.</summary>
    public DateOnly DataInicio { get; private set; }
    public string CodigoConvite { get; set; } = "";
    public DateTimeOffset CriadoEm { get; init; }

    public List<Membro> Membros { get; } = [];

    public TimeZoneInfo FusoHorario => Agenda.FusoHorario(Fuso);

    public static Mensal Criar(MensalRequisicao corpo, Usuario organizador, string codigoConvite, DateTimeOffset agora)
    {
        var mensal = new Mensal { CriadoEm = agora, CodigoConvite = codigoConvite };
        mensal.Salvar(corpo);
        mensal.Membros.Add(new Membro { MensalId = mensal.Id, UsuarioId = organizador.Id, Papel = PapelNoMensal.Organizador, EntrouEm = agora });
        return mensal;
    }

    public void Salvar(MensalRequisicao corpo)
    {
        var dados = corpo.Jogo;
        this.Copiar(dados);
        PrecoMensal = corpo.PrecoMensal;
        DataInicio = dados.Data!.Value;
        DiaSemana = (DiaDaSemana)(int)DataInicio.DayOfWeek;
        HorarioInicio = Agenda.Horario(dados.HorarioInicio);
        DuracaoMinutos = dados.DuracaoMinutos!.Value;
    }

    /// <summary>O jogo da semana que cai nessa data, pela regra do mensal (gerado ou não).</summary>
    public Intervalo IntervaloEm(DateOnly data) => Agenda.Intervalo(data, HorarioInicio, DuracaoMinutos, FusoHorario);

    /// <summary>A data de cada jogo pela regra: o dia da semana, a partir da data do 1º jogo.</summary>
    public bool TemJogoEm(DateOnly data) => data >= DataInicio && (int)data.DayOfWeek == (int)DiaSemana;

    public Membro? MembroDe(Guid usuarioId) => Membros.FirstOrDefault(m => m.UsuarioId == usuarioId);
}

/// <summary>Quem está no mensal: o organizador (que também joga) e os mensalistas.</summary>
public class Membro
{
    public Guid MensalId { get; init; }
    public Guid UsuarioId { get; init; }
    public Usuario Usuario { get; init; } = null!;
    public PapelNoMensal Papel { get; init; }
    public DateTimeOffset EntrouEm { get; init; }

    public OrigemNoJogo OrigemNoJogo => Papel == PapelNoMensal.Organizador ? OrigemNoJogo.Organizador : OrigemNoJogo.Mensalista;
}
