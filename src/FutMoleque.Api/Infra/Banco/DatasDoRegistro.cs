using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FutMoleque.Api.Infra.Banco;

/// <summary>
/// Toda tabela tem data_criacao (gravada na criação e nunca mais mudada) e data_atualizacao (vazia até a primeira
/// alteração; muda a cada nova alteração). São propriedades de sombra: ficam só no banco, sem aparecer nas entidades.
/// </summary>
public static class DatasDoRegistro
{
    public const string Criacao = "DataCriacao";
    public const string Atualizacao = "DataAtualizacao";

    public static void Aplicar(ModelBuilder modelo)
    {
        foreach (var entidade in modelo.Model.GetEntityTypes())
        {
            var criacao = entidade.AddProperty(Criacao, typeof(DateTimeOffset));
            criacao.SetDefaultValueSql("now()"); // para o que entra sem passar pelo EF (carga das migrações)
            criacao.ValueGenerated = ValueGenerated.OnAdd;
            criacao.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
            entidade.AddProperty(Atualizacao, typeof(DateTimeOffset?));
        }
    }

    /// <summary>Chamado antes de salvar: a criação no registro novo e a atualização no alterado.</summary>
    public static void Preencher(ChangeTracker rastreador, DateTimeOffset agora)
    {
        foreach (var registro in rastreador.Entries())
        {
            if (registro.State == EntityState.Added)
                registro.Property(Criacao).CurrentValue = agora;
            else if (registro.State == EntityState.Modified)
                registro.Property(Atualizacao).CurrentValue = agora;
        }
    }
}
