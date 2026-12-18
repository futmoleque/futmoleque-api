using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Respostas de erro das rotas de contas, em português.</summary>
public static class ErrosDeConta
{
    public static IResult EmailJaCadastrado() =>
        TypedResults.Problem("Já existe uma conta com este e-mail.", statusCode: StatusCodes.Status409Conflict);

    public static IResult CredenciaisInvalidas() =>
        TypedResults.Problem("E-mail ou senha incorretos.", statusCode: StatusCodes.Status401Unauthorized);

    public static IResult EmailNaoConfirmado() =>
        TypedResults.Problem("Confirme seu e-mail antes de entrar. Pode pedir um novo link.", statusCode: StatusCodes.Status403Forbidden);

    public static IResult MuitasTentativas() =>
        TypedResults.Problem("Muitas tentativas erradas. Tente de novo em alguns minutos.", statusCode: StatusCodes.Status429TooManyRequests);

    public static IResult TokenInvalido() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Link inválido ou vencido. Peça um novo."] });

    /// <summary>Erros do Identity viram erros de validação: os de senha no campo da senha, o resto no e-mail.</summary>
    public static IResult ComoValidacao(IdentityResult resultado, string campoDaSenha) =>
        TypedResults.ValidationProblem(resultado.Errors
            .GroupBy(erro => Campo(erro.Code, campoDaSenha))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Select(erro => erro.Description).ToArray()));

    private static string Campo(string codigo, string campoDaSenha) => codigo switch
    {
        _ when codigo.StartsWith("Password", StringComparison.Ordinal) => campoDaSenha,
        nameof(IdentityErrorDescriber.InvalidToken) => "token",
        _ => "email",
    };
}

/// <summary>Mensagens do Identity em português (só as que chegam ao usuário).</summary>
public class ErrosDoIdentityEmPortugues : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => Erro(nameof(PasswordTooShort), $"A senha precisa ter pelo menos {length} caracteres.");
    public override IdentityError PasswordRequiresDigit() => Erro(nameof(PasswordRequiresDigit), "A senha precisa ter um número.");
    public override IdentityError PasswordRequiresLower() => Erro(nameof(PasswordRequiresLower), "A senha precisa ter uma letra minúscula.");
    public override IdentityError InvalidToken() => Erro(nameof(InvalidToken), "Link inválido ou vencido. Peça um novo.");
    public override IdentityError InvalidEmail(string? email) => Erro(nameof(InvalidEmail), "E-mail inválido.");
    public override IdentityError InvalidUserName(string? userName) => Erro(nameof(InvalidUserName), "E-mail inválido.");
    public override IdentityError DuplicateEmail(string email) => Erro(nameof(DuplicateEmail), "Já existe uma conta com este e-mail.");
    public override IdentityError DuplicateUserName(string userName) => Erro(nameof(DuplicateUserName), "Já existe uma conta com este e-mail.");

    private static IdentityError Erro(string codigo, string descricao) => new() { Code = codigo, Description = descricao };
}
