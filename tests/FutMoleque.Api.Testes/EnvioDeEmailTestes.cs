using System.Net;
using System.Text.Json;
using FutMoleque.Api.Infra.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FutMoleque.Api.Testes;

public class EnvioDeEmailTestes
{
    private static readonly EmailOpcoes Opcoes = new() { ChaveBrevo = "chave-de-teste", Remetente = "time@exemplo.com" };
    private static readonly Email Email = new("jogador@exemplo.com", "Confirme seu e-mail", "Abra o link", "<p>Abra o link</p>");
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Brevo_recebe_remetente_destinatario_assunto_texto_e_html()
    {
        var brevo = new BrevoFalso(HttpStatusCode.Created);

        await Enviador(brevo).EnviarAsync(Email, Cancelamento);

        Assert.Equal(HttpMethod.Post, brevo.Metodo);
        Assert.Equal("https://api.brevo.com/v3/smtp/email", brevo.Endereco);
        using var corpo = JsonDocument.Parse(brevo.Corpo!);
        var raiz = corpo.RootElement;
        Assert.Equal("time@exemplo.com", raiz.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("FutMoleque", raiz.GetProperty("sender").GetProperty("name").GetString());
        Assert.Equal("jogador@exemplo.com", raiz.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal("Confirme seu e-mail", raiz.GetProperty("subject").GetString());
        Assert.Equal("Abra o link", raiz.GetProperty("textContent").GetString());
        Assert.Equal("<p>Abra o link</p>", raiz.GetProperty("htmlContent").GetString());
    }

    [Fact]
    public async Task Recusa_do_Brevo_nao_derruba_a_requisicao()
    {
        var brevo = new BrevoFalso(HttpStatusCode.BadRequest);

        await Enviador(brevo).EnviarAsync(Email, Cancelamento);

        Assert.NotNull(brevo.Corpo);
    }

    [Fact]
    public void Sem_chave_os_emails_vao_para_o_log()
    {
        var enviador = Resolver([]);

        Assert.IsType<EnviadorDeEmailEmLog>(enviador);
    }

    [Fact]
    public void Com_chave_e_remetente_os_emails_vao_pelo_Brevo()
    {
        var enviador = Resolver(new() { ["Email:ChaveBrevo"] = "chave-de-teste", ["Email:Remetente"] = "time@exemplo.com" });

        Assert.IsType<EnviadorDeEmailBrevo>(enviador);
    }

    [Fact]
    public void Chave_sem_remetente_impede_a_API_de_subir()
    {
        var configuracao = Configuracao(new() { ["Email:ChaveBrevo"] = "chave-de-teste" });

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddEnvioDeEmail(configuracao));
    }

    private static EnviadorDeEmailBrevo Enviador(BrevoFalso brevo) =>
        new(new HttpClient(brevo) { BaseAddress = new Uri(EmailServicos.EnderecoBrevo) }, Opcoes, NullLogger<EnviadorDeEmailBrevo>.Instance);

    private static IEnviadorDeEmail Resolver(Dictionary<string, string?> valores) =>
        new ServiceCollection().AddLogging().AddEnvioDeEmail(Configuracao(valores))
            .BuildServiceProvider().GetRequiredService<IEnviadorDeEmail>();

    private static IConfiguration Configuracao(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

    /// <summary>Guarda a requisição feita ao Brevo e responde com o status escolhido.</summary>
    private class BrevoFalso(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpMethod? Metodo { get; private set; }
        public string? Endereco { get; private set; }
        public string? Corpo { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage requisicao, CancellationToken cancelamento)
        {
            Metodo = requisicao.Method;
            Endereco = requisicao.RequestUri?.ToString();
            Corpo = await requisicao.Content!.ReadAsStringAsync(cancelamento);
            return new HttpResponseMessage(status) { Content = new StringContent("{}") };
        }
    }
}
