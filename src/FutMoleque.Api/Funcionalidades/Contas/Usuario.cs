using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public class Usuario : IdentityUser<Guid>
{
    public string? Nome { get; set; }
    public string? Apelido { get; set; }
    public DateOnly? DataNascimento { get; set; }
    public string? Celular { get; set; }
    public string? Cidade { get; set; }
    public string? Uf { get; set; }
    public PeDominante? PeDominante { get; set; }
    public Posicao? PosicaoPrincipal { get; set; }
    public Posicao? PosicaoSecundaria { get; set; }

    /// <summary>Os passos do cadastro completo. O passo 3 (atributos) entra no SCRUM-29.</summary>
    public bool CadastroCompleto => TemDados && PosicaoPrincipal is not null;

    /// <summary>Nome mostrado no topo e no JWT: o apelido, ou o e-mail antes do passo 1.</summary>
    public string NomeDeExibicao => Apelido ?? Email!;

    private bool TemDados => Apelido is not null;

    public void Salvar(DadosPessoais dados)
    {
        Nome = dados.Nome.Trim();
        Apelido = dados.Apelido.Trim();
        DataNascimento = dados.DataNascimento;
        Celular = dados.Celular;
        Cidade = dados.Cidade.Trim();
        Uf = dados.Uf;
        PeDominante = dados.PeDominante;
    }

    public void Salvar(Posicoes posicoes)
    {
        PosicaoPrincipal = posicoes.Principal;
        PosicaoSecundaria = posicoes.Secundaria;
    }

    public PerfilResposta ComoPerfil() => new(
        Id,
        Email!,
        CadastroCompleto,
        TemDados ? new DadosPessoais(Nome!, Apelido!, DataNascimento, Celular!, Cidade!, Uf!, PeDominante) : null,
        PosicaoPrincipal is null ? null : new Posicoes(PosicaoPrincipal, PosicaoSecundaria));
}
