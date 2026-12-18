using System.Net;
using FutMoleque.Api.Infra.Email;

namespace FutMoleque.Api.Testes;

public class LayoutDoEmailTestes
{
    private const string Link = "http://localhost:5173/confirmar-email?email=ze%40exemplo.com&token=abc_123";
    private const string Nome = "Zé <b>Moleque</b> & cia";

    private static readonly ConteudoDoEmail Conteudo = new(
        "Confirme seu e-mail", "Falta pouco", $"Olá, {Nome}!", "Confirmar e-mail", Link, "O link vale 24 horas.");

    [Fact]
    public void Html_tem_o_link_no_botao_e_em_texto_e_o_nome_escapado()
    {
        var html = LayoutDoEmail.Html(Conteudo, urlDoEscudo: null);

        var linkNoHtml = WebUtility.HtmlEncode(Link);
        Assert.Contains($"href=\"{linkNoHtml}\"", html);
        Assert.Contains($">{linkNoHtml}</a>", html);
        Assert.Contains(WebUtility.HtmlEncode(Nome), html);
        Assert.DoesNotContain("<b>Moleque</b>", html);
        Assert.Contains("CONFIRME SEU E-MAIL", html);
        Assert.Contains(LayoutDoEmail.Rodape, html);
    }

    [Fact]
    public void Escudo_so_aparece_com_a_url_configurada()
    {
        var url = "https://futmoleque.github.io/logo.png";

        Assert.DoesNotContain("<img", LayoutDoEmail.Html(Conteudo, urlDoEscudo: null));
        Assert.Contains($"<img src=\"{url}\"", LayoutDoEmail.Html(Conteudo, url));
    }

    [Fact]
    public void Texto_puro_tem_o_link_sem_escapar()
    {
        var email = LayoutDoEmail.Montar("ze@exemplo.com", "Assunto", Conteudo, urlDoEscudo: null);

        Assert.Contains($"Confirmar e-mail: {Link}", email.Texto);
        Assert.Contains(Nome, email.Texto);
    }
}
