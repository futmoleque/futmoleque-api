using FutMoleque.Api.Infra;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Contrato das rotas de contas. As respostas de cada rota ficam declaradas aqui.</summary>
public static class ContasEndpoints
{
    public static IEndpointRouteBuilder MapContas(this IEndpointRouteBuilder app)
    {
        var contas = app.MapGroup("/contas").WithTags("Contas");

        contas.MapPost("/cadastro", Cadastro.Cadastrar)
            .WithName("Cadastrar")
            .WithSummary("Pré-cadastro com e-mail e senha; envia o e-mail de confirmação do primeiro acesso.")
            .Produces<PerfilResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ComLimiteDeTentativas();

        contas.MapPost("/confirmar-email", Cadastro.ConfirmarEmail)
            .WithName("ConfirmarEmail")
            .WithSummary("Confirma o e-mail com o token do link enviado no cadastro.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ComLimiteDeTentativas();

        contas.MapPost("/reenviar-confirmacao", Cadastro.ReenviarConfirmacao)
            .WithName("ReenviarConfirmacao")
            .WithSummary("Reenvia o e-mail de confirmação. Responde 202 mesmo se o e-mail não existir.")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ComLimiteDeTentativas();

        contas.MapPost("/login", Login.Entrar)
            .WithName("Entrar")
            .WithSummary("Entra com e-mail e senha e devolve o JWT. Bloqueado até confirmar o e-mail.")
            .Produces<LoginResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ComLimiteDeTentativas();

        contas.MapPost("/recuperar-senha", Senha.Recuperar)
            .WithName("RecuperarSenha")
            .WithSummary("Envia o e-mail com o link para trocar a senha. Responde 202 mesmo se o e-mail não existir.")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ComLimiteDeTentativas();

        contas.MapPost("/redefinir-senha", Senha.Redefinir)
            .WithName("RedefinirSenha")
            .WithSummary("Troca a senha com o token do link enviado por e-mail.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ComLimiteDeTentativas();

        var perfil = contas.MapGroup("/perfil").RequireAuthorization();

        perfil.MapGet("/", Perfil.Obter)
            .WithName("ObterPerfil")
            .WithSummary("Devolve o perfil de quem está logado.")
            .Produces<PerfilResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        perfil.MapPut("/dados", Perfil.SalvarDados)
            .WithName("SalvarDadosDoPerfil")
            .WithSummary("Passo 1 do cadastro: nome completo, apelido, nascimento (18+), celular, UF e cidade (id do IBGE, da UF); apelido opcional.")
            .Produces<PerfilResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        perfil.MapPut("/pe", Perfil.SalvarPe)
            .WithName("SalvarPeDoPerfil")
            .WithSummary("Passo 2 do cadastro: pé dominante (direito, esquerdo ou ambidestro).")
            .Produces<PerfilResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        perfil.MapPut("/posicoes", Perfil.SalvarPosicoes)
            .WithName("SalvarPosicoesDoPerfil")
            .WithSummary("Passo 3 do cadastro: posição principal (obrigatória) e secundária (opcional).")
            .Produces<PerfilResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        perfil.MapPut("/atributos", Perfil.SalvarAtributos)
            .WithName("SalvarAtributosDoPerfil")
            .WithSummary("Passo 4 do cadastro: Velocidade, Chute, Passe, Drible, Defesa, Físico e Fôlego, de 0 a 5 cada e soma de no máximo 15.")
            .Produces<PerfilResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // O JWT vai no header (sem cookie), então o antiforgery do formulário não se aplica.
        perfil.MapPut("/foto", Foto.Salvar)
            .WithName("SalvarFotoDoPerfil")
            .WithSummary("Foto da cartinha: multipart com o arquivo no campo foto, JPG, PNG ou WebP de até 1 MB.")
            .DisableAntiforgery()
            .Produces<PerfilResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        perfil.MapGet("/foto", Foto.Obter)
            .WithName("ObterFotoDoPerfil")
            .WithSummary("Bytes da foto da cartinha, com o tipo salvo (image/jpeg, image/png ou image/webp).")
            .Produces<Stream>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
