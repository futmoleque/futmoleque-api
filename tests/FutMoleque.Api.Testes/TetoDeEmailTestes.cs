using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FutMoleque.Api.Testes;

/// <summary>O teto de e-mails nunca deixa o provedor passar do plano grátis, e a pessoa vê a mensagem de instabilidade.</summary>
public class TetoDeEmailTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cota_para_no_teto_das_ultimas_24_horas()
    {
        using var escopo = fabrica.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<FutMolequeDb>();
        await db.EmailsEnviados.ExecuteDeleteAsync(Cancelamento);
        db.EmailsEnviados.Add(new EmailEnviado { EnviadoEm = DateTimeOffset.UtcNow.AddHours(-25) });
        await db.SaveChangesAsync(Cancelamento);
        var cota = new CotaDeEmailNoBanco(db, new EmailOpcoes { LimiteDiario = 2 });

        Assert.True(await cota.ReservarAsync(Cancelamento));
        Assert.True(await cota.ReservarAsync(Cancelamento));
        Assert.False(await cota.ReservarAsync(Cancelamento));
    }

    [Fact]
    public async Task Sem_email_o_cadastro_responde_instabilidade_e_nao_fica_criado()
    {
        var cliente = fabrica.CreateClient();
        var cadastro = new CadastroRequisicao("Jogador Teto", "teto@exemplo.com", "senha1234");

        fabrica.Emails.Indisponivel = true;
        var resposta = await cliente.PostAsJsonAsync("/contas/cadastro", cadastro, Cancelamento);
        fabrica.Emails.Indisponivel = false;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento);
        Assert.Equal(TratadorDeEmailIndisponivel.Mensagem, problema!.Detail);

        var depois = await cliente.PostAsJsonAsync("/contas/cadastro", cadastro, Cancelamento);
        Assert.Equal(HttpStatusCode.Created, depois.StatusCode);
    }
}
