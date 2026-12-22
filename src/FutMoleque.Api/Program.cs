using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;
using FutMoleque.Api.Funcionalidades.Localidades;
using FutMoleque.Api.Infra;
using FutMoleque.Api.Infra.Banco;
using FutMoleque.Api.Infra.Email;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var banco = builder.Configuration.GetConnectionString("Banco")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Banco (user-secrets no PC, ConnectionStrings__Banco no servidor).");
builder.Services.AddDbContext<FutMolequeDb>(opcoes => opcoes.UseNpgsql(ConexaoDoBanco.Normalizar(banco)));

builder.Services.AddOpenApiDoFutMoleque();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddHealthChecks();
builder.Services.AddAutenticacaoJwt(builder.Configuration);
builder.Services.AddContas();
builder.Services.AddEnvioDeEmail(builder.Configuration);
builder.Services.AddCorsDoFront(builder.Configuration);
builder.Services.AddSingleton(Random.Shared); // o sorteio dos times recebe o aleatório, para o teste ser estável
builder.Services.AddAtrasDoProxy();
FrontEmDesenvolvimento.Registrar(builder);

var app = builder.Build();

// No PC e no servidor, a API aplica as migrações novas ao subir (os testes desligam: preparam o banco sozinhos).
if (app.Configuration.GetValue("Banco:MigrarAoSubir", true))
{
    using var escopo = app.Services.CreateScope();
    escopo.ServiceProvider.GetRequiredService<FutMolequeDb>().Database.Migrate();
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference();
app.MapHealthChecks("/saude");
app.MapVersao();
app.MapContas();
app.MapLocalidades();
app.MapJogos();
app.MapPartida();
app.MapSolicitacoes();

app.Run();
