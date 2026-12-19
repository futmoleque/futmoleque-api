using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Localidades;
using FutMoleque.Api.Infra;
using FutMoleque.Api.Infra.Banco;
using FutMoleque.Api.Infra.Email;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var banco = builder.Configuration.GetConnectionString("Banco")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Banco (user-secrets no PC, ConnectionStrings__Banco no servidor).");
builder.Services.AddDbContext<FutMolequeDb>(opcoes => opcoes.UseNpgsql(banco));

builder.Services.AddOpenApiDoFutMoleque();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddHealthChecks();
builder.Services.AddAutenticacaoJwt(builder.Configuration);
builder.Services.AddContas();
builder.Services.AddEnvioDeEmail(builder.Configuration);
builder.Services.AddCorsDoFront(builder.Configuration);
builder.Services.AddLimiteDeTentativas(builder.Configuration);
builder.Services.AddSegurancaDaApi();
FrontEmDesenvolvimento.Registrar(builder);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var escopo = app.Services.CreateScope();
    escopo.ServiceProvider.GetRequiredService<FutMolequeDb>().Database.Migrate();
}

app.UseSegurancaDaApi();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRenovacaoDoToken();
app.UseRateLimiter();

if (app.Environment.PublicaDocumentacao())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
app.MapHealthChecks("/saude");
app.MapContas();
app.MapLocalidades();

app.Run();
