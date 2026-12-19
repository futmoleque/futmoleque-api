using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FutMoleque.Api.Testes;

public class ContasTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private const string Senha = "senha1234";
    private readonly HttpClient cliente = fabrica.CreateClient();
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cadastro_cria_a_conta_e_envia_o_email_de_confirmacao()
    {
        var email = NovoEmail();

        var resposta = await Cadastrar(email);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var perfil = await resposta.Content.ReadFromJsonAsync<PerfilResposta>(Cancelamento);
        Assert.Equal(email, perfil!.Email);
        var enviado = fabrica.Emails.Para(email).Single();
        Assert.Contains("http://localhost:5173/confirmar-email?email=", enviado.Texto);
        Assert.Contains("href=\"http://localhost:5173/confirmar-email?email=", enviado.Html);
    }

    [Fact]
    public async Task Cadastro_com_email_repetido_responde_409()
    {
        var email = NovoEmail();
        await Cadastrar(email);

        var resposta = await Cadastrar(email);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Theory]
    [InlineData("nao-e-email", Senha, "Email")]
    [InlineData(null, "curta1", "Senha")]
    [InlineData(null, "semnumero", "senha")]
    public async Task Cadastro_invalido_responde_400_com_o_campo(string? email, string senha, string campo)
    {
        var resposta = await Cadastrar(email ?? NovoEmail(), senha);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento);
        Assert.Contains(problema!.Errors.Keys, chave => chave.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Login_antes_de_confirmar_responde_403()
    {
        var email = NovoEmail();
        await Cadastrar(email);

        var resposta = await Entrar(email, Senha);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public async Task Confirmar_com_token_invalido_responde_400()
    {
        var email = NovoEmail();
        await Cadastrar(email);

        var resposta = await Post("/contas/confirmar-email", new ConfirmarEmailRequisicao(email, "token-errado"));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Fluxo_completo_cadastro_confirmacao_login_e_perfil()
    {
        var email = NovoEmail();
        await Cadastrar(email);
        var confirmacao = await Post("/contas/confirmar-email", new ConfirmarEmailRequisicao(email, fabrica.Emails.TokenDoUltimoEmail(email)));
        Assert.Equal(HttpStatusCode.NoContent, confirmacao.StatusCode);

        var token = await EntrarComSucesso(email, Senha);
        var perfil = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", token), Cancelamento);
        var atualizado = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil", token, new AtualizarPerfilRequisicao("Novo Nome")), Cancelamento);

        Assert.Equal("Jogador Teste", (await perfil.Content.ReadFromJsonAsync<PerfilResposta>(Cancelamento))!.Nome);
        Assert.Equal("Novo Nome", (await atualizado.Content.ReadFromJsonAsync<PerfilResposta>(Cancelamento))!.Nome);
    }

    [Fact]
    public async Task Jwt_tem_as_claims_do_contrato()
    {
        var email = await CriarContaConfirmada();

        var jwt = new JsonWebToken(await EntrarComSucesso(email, Senha));

        Assert.Equal("futmoleque-api", jwt.Issuer);
        Assert.Equal("futmoleque", jwt.Audiences.Single());
        Assert.Equal(email, jwt.GetClaim("email").Value);
        Assert.Equal("Jogador Teste", jwt.GetClaim("name").Value);
        Assert.True(Guid.TryParse(jwt.Subject, out _));
        Assert.Equal("HS256", jwt.Alg);
    }

    [Fact]
    public async Task Login_com_senha_errada_responde_401_e_bloqueia_na_quinta_vez()
    {
        var email = await CriarContaConfirmada();

        for (var tentativa = 1; tentativa <= 4; tentativa++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(email, "errada123")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Entrar(email, "errada123")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Entrar(email, Senha)).StatusCode);
    }

    [Fact]
    public async Task Recuperar_senha_troca_a_senha_e_o_link_serve_uma_vez()
    {
        var email = await CriarContaConfirmada();
        Assert.Equal(HttpStatusCode.Accepted, (await Post("/contas/recuperar-senha", new RecuperarSenhaRequisicao(email))).StatusCode);
        var token = fabrica.Emails.TokenDoUltimoEmail(email);

        var troca = await Post("/contas/redefinir-senha", new RedefinirSenhaRequisicao(email, token, "novasenha99"));
        var reuso = await Post("/contas/redefinir-senha", new RedefinirSenhaRequisicao(email, token, "outrasenha99"));

        Assert.Equal(HttpStatusCode.NoContent, troca.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reuso.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar(email, Senha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Entrar(email, "novasenha99")).StatusCode);
    }

    [Fact]
    public async Task Recuperar_senha_de_email_sem_conta_responde_202_sem_enviar()
    {
        var email = NovoEmail();

        var resposta = await Post("/contas/recuperar-senha", new RecuperarSenhaRequisicao(email));

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Empty(fabrica.Emails.Para(email));
    }

    [Fact]
    public async Task Reenviar_confirmacao_manda_um_novo_link()
    {
        var email = NovoEmail();
        await Cadastrar(email);

        var resposta = await Post("/contas/reenviar-confirmacao", new ReenviarConfirmacaoRequisicao(email));

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Equal(2, fabrica.Emails.Para(email).Count);
    }

    [Fact]
    public async Task Perfil_sem_token_responde_401()
    {
        var resposta = await cliente.GetAsync("/contas/perfil", Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    private static string NovoEmail() => $"jogador-{Guid.NewGuid():N}@teste.com";

    private Task<HttpResponseMessage> Post<T>(string rota, T corpo) => cliente.PostAsJsonAsync(rota, corpo, Cancelamento);

    private Task<HttpResponseMessage> Cadastrar(string email, string senha = Senha) =>
        Post("/contas/cadastro", new CadastroRequisicao("Jogador Teste", email, senha));

    private Task<HttpResponseMessage> Entrar(string email, string senha) => Post("/contas/login", new LoginRequisicao(email, senha));

    private async Task<string> CriarContaConfirmada()
    {
        var email = NovoEmail();
        await Cadastrar(email);
        await Post("/contas/confirmar-email", new ConfirmarEmailRequisicao(email, fabrica.Emails.TokenDoUltimoEmail(email)));
        return email;
    }

    private async Task<string> EntrarComSucesso(string email, string senha)
    {
        var resposta = await Entrar(email, senha);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<LoginResposta>(Cancelamento))!.Token;
    }

    private static HttpRequestMessage ComToken<T>(HttpMethod metodo, string rota, string token, T corpo) =>
        new(metodo, rota) { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }, Content = JsonContent.Create(corpo) };

    private static HttpRequestMessage ComToken(HttpMethod metodo, string rota, string token) =>
        new(metodo, rota) { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) } };
}
