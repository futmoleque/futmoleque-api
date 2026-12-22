using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using FutMoleque.Api.Funcionalidades.Localidades;
using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public class Usuario : IdentityUser<Guid>
{
    public const int MinimoDoNomeSemConta = 2;
    public const int MaximoDoNomeSemConta = 40;

    /// <summary>
    /// Joga, mas não está no app (Issue #71): um admin pôs só o nome e a posição. Sem e-mail e sem senha, nunca entra, nunca recebe
    /// e-mail e não aparece na busca. É só da pelada onde foi criado (MensalDeOrigemId ou JogoDeOrigemId).
    /// </summary>
    public bool SemConta { get; private init; }
    /// <summary>Só sem conta: o mensal dele. Nos jogos do mensal, o mesmo nome é a mesma pessoa.</summary>
    public Guid? MensalDeOrigemId { get; private init; }
    /// <summary>Só sem conta: o avulso solto dele.</summary>
    public Guid? JogoDeOrigemId { get; private init; }

    public string? Nome { get; set; }
    public string? Apelido { get; set; }
    /// <summary>Apelido em maiúsculas e sem espaços nas pontas, com índice único: dois jogadores não têm o mesmo apelido.</summary>
    public string? ApelidoNormalizado { get; private set; }
    /// <summary>Nome em maiúsculas e sem acento, para a busca de jogadores. Coluna calculada pelo banco a partir do nome.</summary>
    public string? NomeNormalizado { get; private set; }
    /// <summary>O que a cartinha mostra: o apelido (padrão) ou o nome. Sem apelido, fica nome.</summary>
    public NomeNaCarta NomeNaCarta { get; private set; } = NomeNaCarta.Apelido;
    public DateOnly? DataNascimento { get; set; }
    public string? Celular { get; set; }
    public int? CidadeId { get; set; }
    public Cidade? Cidade { get; set; }
    public PeDominante? PeDominante { get; set; }
    public Posicao? PosicaoPrincipal { get; set; }
    public Posicao? PosicaoSecundaria { get; set; }
    public int? Velocidade { get; set; }
    public int? Chute { get; set; }
    public int? Passe { get; set; }
    public int? Drible { get; set; }
    public int? Defesa { get; set; }
    public int? Fisico { get; set; }
    public int? Folego { get; set; }

    /// <summary>Quando a foto da cartinha foi enviada pela última vez; null sem foto. Os bytes ficam em usuario_foto.</summary>
    public DateTimeOffset? FotoAtualizadaEm { get; set; }

    /// <summary>Partidas jogadas, que definem a categoria da cartinha. As partidas chegam no M4; até lá, 0.</summary>
    public int Partidas => 0;

    /// <summary>A categoria da cartinha; quem não tem conta não tem carta.</summary>
    public CategoriaDaCartinha? CartaBase => SemConta ? null : CategoriasDaCartinha.Para(Partidas);

    /// <summary>Os 4 passos do cadastro completo: dados, pé, posições e atributos.</summary>
    public bool CadastroCompleto => TemDados && PeDominante is not null && PosicaoPrincipal is not null && TemAtributos;

    /// <summary>A mesma regra do CadastroCompleto, para filtrar no banco.</summary>
    public static readonly Expression<Func<Usuario, bool>> ComCadastroCompleto =
        u => u.CidadeId != null && u.PeDominante != null && u.PosicaoPrincipal != null && u.Velocidade != null;

    /// <summary>Os atributos são salvos juntos: com a velocidade, o passo 4 foi salvo.</summary>
    private bool TemAtributos => Velocidade is not null;

    /// <summary>Nome no JWT: o apelido, senão o primeiro nome; o e-mail só antes do passo 1. Sem conta: o nome inteiro.</summary>
    public string NomeDeExibicao => SemConta ? Nome! : Apelido ?? PrimeiroNome ?? Email!;

    /// <summary>Para quem ainda não divide pelada com ele: nunca o e-mail, mesmo sem nome no cadastro.</summary>
    public string NomePublico => Apelido ?? PrimeiroNome ?? "Jogador";

    /// <summary>O nome do cadastro, para as listas de jogadores; quem ainda não tem nome fica com o público (nunca o e-mail).</summary>
    public string NomeCompleto => Nome ?? NomePublico;

    private string? PrimeiroNome => Nome?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

    /// <summary>A cidade é obrigatória no passo 1: com ela, o passo foi salvo.</summary>
    private bool TemDados => CidadeId is not null;

    /// <summary>Quem não tem conta, da pelada do jogo: a do mensal, ou só a do avulso solto.</summary>
    public static Usuario NovoSemConta(string nome, Posicao posicao, Guid? mensalId, Guid jogoId) => new()
    {
        Id = Guid.CreateVersion7(),
        SemConta = true,
        Nome = SemEspacosSobrando(nome),
        PosicaoPrincipal = posicao,
        MensalDeOrigemId = mensalId,
        JogoDeOrigemId = mensalId is null ? jogoId : null,
        NomeNaCarta = NomeNaCarta.Nome,
    };

    /// <summary>"  Zé   da Silva " vira "Zé da Silva".</summary>
    public static string SemEspacosSobrando(string? nome) =>
        string.Join(' ', (nome ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Salva o passo 1. A cidade já foi conferida com a UF.</summary>
    public void Salvar(DadosPessoais dados, Cidade cidade)
    {
        Nome = dados.Nome.Trim();
        Apelido = string.IsNullOrWhiteSpace(dados.Apelido) ? null : dados.Apelido.Trim();
        ApelidoNormalizado = NormalizarApelido(dados.Apelido);
        NomeNaCarta = Apelido is null ? NomeNaCarta.Nome : dados.NomeNaCarta ?? NomeNaCarta.Apelido;
        DataNascimento = dados.DataNascimento;
        Celular = dados.Celular;
        CidadeId = cidade.Id;
        Cidade = cidade;
    }

    /// <summary>"Zé Moleque " e "zé moleque" são o mesmo apelido.</summary>
    public static string? NormalizarApelido(string? apelido) => string.IsNullOrWhiteSpace(apelido) ? null : apelido.Trim().ToUpperInvariant();

    /// <summary>"João Ávila" vira "JOAO AVILA", como o banco calcula o NomeNormalizado: para comparar com ele.</summary>
    public static string NormalizarParaBusca(string texto)
    {
        var semAcento = texto.Trim().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && !char.IsControl(c));
        return new string([.. semAcento]).Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    public void Salvar(PeDoJogador pe) => PeDominante = pe.PeDominante;

    public void Salvar(Posicoes posicoes)
    {
        PosicaoPrincipal = posicoes.Principal;
        PosicaoSecundaria = posicoes.Secundaria;
    }

    public void Salvar(Atributos atributos)
    {
        Velocidade = atributos.Velocidade;
        Chute = atributos.Chute;
        Passe = atributos.Passe;
        Drible = atributos.Drible;
        Defesa = atributos.Defesa;
        Fisico = atributos.Fisico;
        Folego = atributos.Folego;
    }

    /// <summary>Perfil para a resposta. Precisa da cidade carregada com o estado. Os dados vêm assim que houver nome.</summary>
    public PerfilResposta ComoPerfil() => new(
        Id,
        Email!,
        CadastroCompleto,
        Nome is null ? null : new DadosDoJogador(Nome, Apelido, DataNascimento, Celular, Cidade?.Estado.Uf, CidadeId, Cidade?.Nome, NomeNaCarta),
        PeDominante,
        PosicaoPrincipal is null ? null : new Posicoes(PosicaoPrincipal, PosicaoSecundaria),
        TemAtributos ? new Atributos(Velocidade, Chute, Passe, Drible, Defesa, Fisico, Folego) : null,
        new Cartinha(CategoriasDaCartinha.Para(Partidas), Partidas, FotoAtualizadaEm));
}
