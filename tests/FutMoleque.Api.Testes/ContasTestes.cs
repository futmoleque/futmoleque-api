using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Empty(await resposta.Content.ReadAsStringAsync(Cancelamento));
        var enviado = fabrica.Emails.Para(email).Single();
        Assert.Contains("http://localhost:5173/confirmar-email?email=", enviado.Texto);
        Assert.Contains("href=\"http://localhost:5173/confirmar-email?email=", enviado.Html);
    }

    [Fact]
    public async Task Cadastro_com_email_de_conta_confirmada_responde_igual_e_avisa_o_dono()
    {
        var email = await CriarContaConfirmada();
        var antes = fabrica.Emails.Para(email).Count;

        var resposta = await Cadastrar(email, "outrasenha9");

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.Empty(await resposta.Content.ReadAsStringAsync(Cancelamento));
        var aviso = fabrica.Emails.Para(email)[antes];
        Assert.Equal("Você já tem conta no FutMoleque", aviso.Assunto);
        Assert.Contains("http://localhost:5173/entrar", aviso.Texto);
        Assert.Equal(HttpStatusCode.OK, (await Entrar(email, Senha)).StatusCode);
    }

    [Fact]
    public async Task Cadastro_com_email_ainda_nao_confirmado_reenvia_a_confirmacao()
    {
        var email = NovoEmail();
        await Cadastrar(email);

        var resposta = await Cadastrar(email);

        Assert.Equal(HttpStatusCode.Accepted, resposta.StatusCode);
        Assert.All(fabrica.Emails.Para(email), enviado => Assert.Contains("/confirmar-email?email=", enviado.Texto));
        Assert.Equal(2, fabrica.Emails.Para(email).Count);
    }

    [Fact]
    public async Task Cadastro_com_senha_fraca_responde_400_mesmo_com_email_ja_cadastrado()
    {
        var email = await CriarContaConfirmada();

        var resposta = await Cadastrar(email, "curta1");

        await AssertCampoInvalido(resposta, "senha");
    }

    [Fact]
    public async Task Resposta_de_sucesso_com_token_traz_um_token_renovado_de_1_hora()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", token), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var renovado = resposta.Headers.GetValues(RenovacaoDoToken.CabecalhoDoToken).Single();
        Assert.NotEqual(token, renovado);
        var expiraEm = DateTimeOffset.Parse(resposta.Headers.GetValues(RenovacaoDoToken.CabecalhoDaValidade).Single(), System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(expiraEm - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(59), TimeSpan.FromMinutes(61));

        var comORenovado = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", renovado), Cancelamento);
        Assert.Equal(HttpStatusCode.OK, comORenovado.StatusCode);
    }

    [Fact]
    public async Task Sem_token_ou_com_erro_nao_renova()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var semToken = await cliente.GetAsync("/estados", Cancelamento);
        var comErro = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil/foto", token), Cancelamento);
        var tokenInvalido = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", "token-falso"), Cancelamento);

        Assert.False(semToken.Headers.Contains(RenovacaoDoToken.CabecalhoDoToken));
        Assert.Equal(HttpStatusCode.NotFound, comErro.StatusCode);
        Assert.False(comErro.Headers.Contains(RenovacaoDoToken.CabecalhoDoToken));
        Assert.Equal(HttpStatusCode.Unauthorized, tokenInvalido.StatusCode);
        Assert.False(tokenInvalido.Headers.Contains(RenovacaoDoToken.CabecalhoDoToken));
    }

    [Fact]
    public async Task Login_devolve_token_de_1_hora()
    {
        var resposta = await Entrar(await CriarContaConfirmada(), Senha);

        var login = (await resposta.Content.ReadFromJsonAsync<LoginResposta>(Cancelamento))!;
        Assert.InRange(login.ExpiraEm - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(59), TimeSpan.FromMinutes(61));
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
        var perfil = await LerPerfil(await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", token), Cancelamento));

        Assert.Equal(email, perfil.Email);
        Assert.False(perfil.CadastroCompleto);
        Assert.Null(perfil.Dados);
        Assert.Null(perfil.Posicoes);
    }

    [Fact]
    public async Task Cadastro_completo_salva_dados_pe_posicoes_e_atributos_e_fica_completo()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var dados = DadosValidos();
        var comDados = await LerPerfil(await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, dados), Cancelamento));
        var comPe = await LerPerfil(await cliente.SendAsync(
            ComToken(HttpMethod.Put, "/contas/perfil/pe", token, new PeDoJogador(PeDominante.Esquerdo)), Cancelamento));
        var comPosicoes = await LerPerfil(await cliente.SendAsync(
            ComToken(HttpMethod.Put, "/contas/perfil/posicoes", token, new Posicoes(Posicao.MEI, Posicao.ATA)), Cancelamento));
        var completo = await LerPerfil(await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/atributos", token, AtributosValidos), Cancelamento));

        Assert.False(comDados.CadastroCompleto);
        Assert.Null(comDados.PeDominante);
        Assert.False(comPe.CadastroCompleto);
        Assert.Equal(PeDominante.Esquerdo, comPe.PeDominante);
        Assert.False(comPosicoes.CadastroCompleto);
        Assert.Equal(AtributosValidos, completo.Atributos);
        Assert.Equal(new DadosDoJogador("José da Silva", dados.Apelido, new DateOnly(1995, 5, 20), "11987654321", "SP", SaoPaulo, "São Paulo"), comDados.Dados);
        Assert.True(completo.CadastroCompleto);
        Assert.Equal(new Posicoes(Posicao.MEI, Posicao.ATA), completo.Posicoes);
        var jwt = new JsonWebToken(await EntrarComSucesso(completo.Email, Senha));
        Assert.Equal(dados.Apelido, jwt.GetClaim("name").Value);
    }

    [Fact]
    public async Task Dados_pe_e_posicoes_vao_em_portugues_no_json()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, DadosValidos()), Cancelamento);
        await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/pe", token, new { peDominante = "direito" }), Cancelamento);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/posicoes", token, new { principal = "GOL" }), Cancelamento);

        var json = await resposta.Content.ReadAsStringAsync(Cancelamento);
        Assert.Contains("\"principal\":\"GOL\"", json);
        Assert.Contains("\"peDominante\":\"direito\"", json);
        Assert.Contains("\"dataNascimento\":\"1995-05-20\"", json);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("canhoto")]
    public async Task Pe_invalido_responde_400(string? pe)
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/pe", token, new { peDominante = pe }), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory]
    [InlineData("nome", "", "Zé Moleque", "2000-01-01", "11987654321", "SP")]
    [InlineData("apelido", "José da Silva", "Um apelido longo demais", "2000-01-01", "11987654321", "SP")]
    [InlineData("dataNascimento", "José da Silva", "Zé", "2015-01-01", "11987654321", "SP")]
    [InlineData("celular", "José da Silva", "Zé", "2000-01-01", "1187654321", "SP")]
    [InlineData("uf", "José da Silva", "Zé", "2000-01-01", "11987654321", "XX")]
    public async Task Dados_invalidos_respondem_400_com_o_campo(string campo, string nome, string apelido, string nascimento, string celular, string uf)
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        var dados = new DadosPessoais(nome, apelido, DateOnly.Parse(nascimento), celular, uf, SaoPaulo);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, dados), Cancelamento);

        await AssertCampoInvalido(resposta, campo);
    }

    [Fact]
    public async Task Cidade_de_outra_uf_responde_400_no_campo_da_cidade()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, DadosValidos() with { Uf = "MG" }), Cancelamento);

        await AssertCampoInvalido(resposta, "cidadeId");
    }

    [Fact]
    public async Task Apelido_de_outro_jogador_mesmo_com_outras_maiusculas_da_400_no_apelido()
    {
        var dados = DadosValidos();
        var primeiro = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        var segundo = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", primeiro, dados), Cancelamento);

        var resposta = await cliente.SendAsync(
            ComToken(HttpMethod.Put, "/contas/perfil/dados", segundo, dados with { Apelido = $" {dados.Apelido!.ToUpperInvariant()} " }), Cancelamento);

        var problema = await AssertCampoInvalido(resposta, "apelido");
        Assert.Equal("Esse apelido já está em uso.", problema.Errors.First().Value.Single());
    }

    [Fact]
    public async Task O_proprio_jogador_salva_de_novo_o_mesmo_apelido()
    {
        var dados = DadosValidos();
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, dados), Cancelamento);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, dados), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_apelido_o_nome_de_exibicao_e_o_primeiro_nome()
    {
        var email = await CriarContaConfirmada();
        var token = await EntrarComSucesso(email, Senha);

        var perfil = await LerPerfil(await cliente.SendAsync(
            ComToken(HttpMethod.Put, "/contas/perfil/dados", token, DadosValidos() with { Apelido = null }), Cancelamento));

        Assert.Null(perfil.Dados!.Apelido);
        Assert.Equal("José", new JsonWebToken(await EntrarComSucesso(email, Senha)).GetClaim("name").Value);
    }

    [Fact]
    public async Task Nome_ja_salvo_vem_no_perfil_antes_do_passo_1_para_pre_preencher()
    {
        var email = await CriarContaConfirmada();
        using (var escopo = fabrica.Services.CreateScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<FutMolequeDb>();
            await db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(u => u.SetProperty(x => x.Nome, "José da Silva"), Cancelamento);
        }

        var perfil = await LerPerfil(await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", await EntrarComSucesso(email, Senha)), Cancelamento));

        Assert.False(perfil.CadastroCompleto);
        Assert.Equal(new DadosDoJogador("José da Silva", null, null, null, null, null, null), perfil.Dados);
    }

    [Fact]
    public async Task Cinco_pontos_por_atributo_e_soma_15_sao_permitidos()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var perfil = await LerPerfil(await cliente.SendAsync(
            ComToken(HttpMethod.Put, "/contas/perfil/atributos", token, new Atributos(5, 5, 0, 0, 0, 0, 5)), Cancelamento));

        Assert.Equal(new Atributos(5, 5, 0, 0, 0, 0, 5), perfil.Atributos);
    }

    [Theory]
    [InlineData(5, 5, 5, 0, 0, 0, 1, "soma")]
    [InlineData(6, 0, 0, 0, 0, 0, 0, "velocidade")]
    [InlineData(0, 0, 0, 0, 0, -1, 0, "fisico")]
    [InlineData(0, 0, 0, 0, 0, 0, 6, "folego")]
    public async Task Atributos_invalidos_respondem_400_com_o_campo(int velocidade, int chute, int passe, int drible, int defesa, int fisico, int folego, string campo)
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/atributos", token,
            new Atributos(velocidade, chute, passe, drible, defesa, fisico, folego)), Cancelamento);

        await AssertCampoInvalido(resposta, campo);
    }

    [Fact]
    public async Task Menor_de_18_anos_e_recusado_com_mensagem_clara()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        var dados = DadosValidos() with { DataNascimento = DateOnly.FromDateTime(DateTime.Today).AddYears(-17) };

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/dados", token, dados), Cancelamento);

        var problema = await AssertCampoInvalido(resposta, "dataNascimento");
        Assert.Contains("18 anos", problema.Errors.Single().Value.Single());
    }

    [Theory]
    [InlineData(null, "ATA", "principal")]
    [InlineData("MEI", "MEI", "secundaria")]
    public async Task Posicoes_invalidas_respondem_400_com_o_campo(string? principal, string? secundaria, string campo)
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Put, "/contas/perfil/posicoes", token, new { principal, secundaria }), Cancelamento);

        await AssertCampoInvalido(resposta, campo);
    }

    [Fact]
    public async Task Jwt_tem_as_claims_do_contrato()
    {
        var email = await CriarContaConfirmada();

        var jwt = new JsonWebToken(await EntrarComSucesso(email, Senha));

        Assert.Equal("futmoleque-api", jwt.Issuer);
        Assert.Equal("futmoleque", jwt.Audiences.Single());
        Assert.Equal(email, jwt.GetClaim("email").Value);
        Assert.Equal(email, jwt.GetClaim("name").Value);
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

    [Fact]
    public async Task Perfil_novo_vem_com_cartinha_bronze_sem_partidas_e_sem_foto()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil", token), Cancelamento);

        Assert.Contains("\"cartinha\":{\"categoria\":\"bronze\",\"partidas\":0,\"fotoAtualizadaEm\":null}",
            await resposta.Content.ReadAsStringAsync(Cancelamento));
    }

    [Fact]
    public async Task Foto_enviada_volta_com_o_tipo_e_marca_a_cartinha()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var perfil = await LerPerfil(await cliente.SendAsync(ComFoto(token, WebpMinima), Cancelamento));
        var foto = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil/foto", token), Cancelamento);

        Assert.NotNull(perfil.Cartinha.FotoAtualizadaEm);
        Assert.Equal(HttpStatusCode.OK, foto.StatusCode);
        Assert.Equal("image/webp", foto.Content.Headers.ContentType!.MediaType);
        Assert.True(foto.Headers.CacheControl is { Private: true, NoCache: true });
        Assert.Equal(WebpMinima, await foto.Content.ReadAsByteArrayAsync(Cancelamento));
    }

    [Theory]
    [InlineData(false, 100)]
    [InlineData(true, Foto.TamanhoMaximo + 1)]
    public async Task Foto_que_nao_e_imagem_ou_acima_de_1_mb_responde_400(bool comAssinaturaJpeg, int tamanho)
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);
        var bytes = new byte[tamanho];
        if (comAssinaturaJpeg)
            new byte[] { 0xFF, 0xD8, 0xFF }.CopyTo(bytes, 0);

        var problema = await AssertCampoInvalido(await cliente.SendAsync(ComFoto(token, bytes), Cancelamento), "foto");

        Assert.Equal(Foto.Erro, problema.Errors["foto"].Single());
    }

    [Fact]
    public async Task Foto_sem_envio_responde_404()
    {
        var token = await EntrarComSucesso(await CriarContaConfirmada(), Senha);

        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Get, "/contas/perfil/foto", token), Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task Foto_sem_token_responde_401()
    {
        var envio = await cliente.PutAsync("/contas/perfil/foto", Multipart(WebpMinima), Cancelamento);
        var busca = await cliente.GetAsync("/contas/perfil/foto", Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, envio.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, busca.StatusCode);
    }

    /// <summary>Cabeçalho de um WebP: "RIFF", tamanho, "WEBP" e o início do bloco VP8.</summary>
    private static readonly byte[] WebpMinima = [.. "RIFF"u8, 0x0C, 0, 0, 0, .. "WEBPVP8 "u8];

    private static MultipartFormDataContent Multipart(byte[] bytes) =>
        new() { { new ByteArrayContent(bytes), "foto", "foto.webp" } };

    private static HttpRequestMessage ComFoto(string token, byte[] bytes) =>
        new(HttpMethod.Put, "/contas/perfil/foto") { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) }, Content = Multipart(bytes) };

    private static string NovoEmail() => $"jogador-{Guid.NewGuid():N}@teste.com";

    private Task<HttpResponseMessage> Post<T>(string rota, T corpo) => cliente.PostAsJsonAsync(rota, corpo, Cancelamento);

    private Task<HttpResponseMessage> Cadastrar(string email, string senha = Senha) =>
        Post("/contas/cadastro", new CadastroRequisicao(email, senha));

    /// <summary>Dados válidos com um apelido novo a cada chamada (o apelido é único no banco dos testes).</summary>
    private static DadosPessoais DadosValidos() =>
        new("José da Silva", ApelidoNovo(), new DateOnly(1995, 5, 20), "11987654321", "SP", SaoPaulo);

    private static string ApelidoNovo() => $"Zé {Guid.NewGuid():N}"[..12];

    private static readonly Atributos AtributosValidos = new(3, 2, 2, 1, 1, 1, 2);

    /// <summary>Código do IBGE de São Paulo (SP).</summary>
    private const int SaoPaulo = 3550308;

    private static async Task<PerfilResposta> LerPerfil(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<PerfilResposta>(Cancelamento))!;
    }

    private static async Task<ValidationProblemDetails> AssertCampoInvalido(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = (await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento))!;
        Assert.Contains(problema.Errors.Keys, chave => chave.Equals(campo, StringComparison.OrdinalIgnoreCase));
        return problema;
    }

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
