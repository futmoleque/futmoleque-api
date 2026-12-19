using System.Text;

namespace FutMoleque.Api.Infra.Banco;

/// <summary>
/// SQL com os estados e municípios do IBGE, lidos dos arquivos versionados em Infra/Banco/Dados
/// (baixados uma vez de servicodados.ibge.gov.br/api/v1/localidades). Usado pela migração CriaEstadoECidade.
/// </summary>
public static class CargaDeLocalidades
{
    public static string Sql() =>
        Inserir("estado", "id, uf, nome", Linhas("estados.csv"), c => $"{c[0]}, {Texto(c[1])}, {Texto(c[2])}")
        + Inserir("cidade", "id, estado_id, nome", Linhas("cidades.csv"), c => $"{c[0]}, {c[1]}, {Texto(c[2])}");

    private static string Inserir(string tabela, string colunas, IEnumerable<string[]> linhas, Func<string[], string> valores)
    {
        var sql = new StringBuilder($"INSERT INTO {tabela} ({colunas}) VALUES\n");
        sql.AppendJoin(",\n", linhas.Select(c => $"({valores(c)})"));
        return sql.Append(";\n").ToString();
    }

    private static IEnumerable<string[]> Linhas(string arquivo)
    {
        using var leitor = new StreamReader(typeof(CargaDeLocalidades).Assembly.GetManifestResourceStream(arquivo)
            ?? throw new InvalidOperationException($"Recurso {arquivo} não encontrado."));
        return leitor.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(';')).ToList();
    }

    private static string Texto(string valor) => $"'{valor.Replace("'", "''")}'";
}
