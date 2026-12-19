using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FutMoleque.Api.Infra.Banco;

/// <summary>
/// Padrão de nomes do banco, em português e snake_case:
/// tabela com o nome da entidade no singular (definido no ToTable: usuario, usuario_login);
/// coluna com o nome da propriedade (DataNascimento vira data_nascimento);
/// chaves e índices com o prefixo pk_, ak_, fk_ ou ix_, a tabela e as colunas.
/// As propriedades do Identity, que vêm em inglês, são traduzidas na tabela abaixo.
/// </summary>
public static partial class NomesDoBanco
{
    private static readonly Dictionary<string, string> ColunasDoIdentity = new()
    {
        ["UserId"] = "usuario_id",
        ["UserName"] = "nome_usuario",
        ["NormalizedUserName"] = "nome_usuario_normalizado",
        ["NormalizedEmail"] = "email_normalizado",
        ["EmailConfirmed"] = "email_confirmado",
        ["PasswordHash"] = "senha_hash",
        ["SecurityStamp"] = "carimbo_seguranca",
        ["ConcurrencyStamp"] = "carimbo_concorrencia",
        ["PhoneNumber"] = "telefone",
        ["PhoneNumberConfirmed"] = "telefone_confirmado",
        ["TwoFactorEnabled"] = "dois_fatores_ativo",
        ["LockoutEnd"] = "bloqueio_fim",
        ["LockoutEnabled"] = "bloqueio_ativo",
        ["AccessFailedCount"] = "tentativas_falhas",
        ["ClaimType"] = "tipo",
        ["ClaimValue"] = "valor",
        ["LoginProvider"] = "provedor",
        ["ProviderKey"] = "chave_provedor",
        ["ProviderDisplayName"] = "nome_provedor",
        ["Name"] = "nome",
        ["Value"] = "valor",
        ["FriendlyName"] = "nome_amigavel", // chave_protecao_dados (Data Protection)
    };

    public static void Aplicar(ModelBuilder modelo)
    {
        foreach (var entidade in modelo.Model.GetEntityTypes())
        {
            var tabela = entidade.GetTableName()!;

            foreach (var propriedade in entidade.GetProperties())
                propriedade.SetColumnName(Coluna(propriedade.Name));

            foreach (var chave in entidade.GetKeys())
                chave.SetName(chave.IsPrimaryKey() ? $"pk_{tabela}" : $"ak_{tabela}_{Colunas(chave.Properties)}");

            foreach (var estrangeira in entidade.GetForeignKeys())
                estrangeira.SetConstraintName($"fk_{tabela}_{Colunas(estrangeira.Properties)}");

            foreach (var indice in entidade.GetIndexes())
                indice.SetDatabaseName($"ix_{tabela}_{Colunas(indice.Properties)}");
        }
    }

    public static string Coluna(string propriedade) =>
        ColunasDoIdentity.GetValueOrDefault(propriedade) ?? SnakeCase(propriedade);

    public static string SnakeCase(string nome) => MaiusculaNoMeio().Replace(nome, "_$1").ToLowerInvariant();

    private static string Colunas(IEnumerable<IReadOnlyPropertyBase> propriedades) =>
        string.Join("_", propriedades.Select(p => Coluna(p.Name)));

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex MaiusculaNoMeio();
}
