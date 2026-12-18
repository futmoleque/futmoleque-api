using System.ComponentModel.DataAnnotations;

namespace FutMoleque.Api.Funcionalidades.Contas;

public record CadastroRequisicao(
    [property: Required, StringLength(80, MinimumLength = 2)] string Nome,
    [property: Required, EmailAddress, StringLength(256)] string Email,
    [property: Required, StringLength(100, MinimumLength = 8)] string Senha);

public record ConfirmarEmailRequisicao(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Token);

public record ReenviarConfirmacaoRequisicao(
    [property: Required, EmailAddress] string Email);

public record LoginRequisicao(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Senha);

public record LoginResposta(string Token, DateTimeOffset ExpiraEm);

public record RecuperarSenhaRequisicao(
    [property: Required, EmailAddress] string Email);

public record RedefinirSenhaRequisicao(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Token,
    [property: Required, StringLength(100, MinimumLength = 8)] string NovaSenha);

public record PerfilResposta(Guid Id, string Nome, string Email);

public record AtualizarPerfilRequisicao(
    [property: Required, StringLength(80, MinimumLength = 2)] string Nome);
