using Npgsql;

namespace FutMoleque.Api.Infra.Banco;

/// <summary>
/// Aceita a conexão no formato do Npgsql (Host=...;Database=...) ou a URL que o Neon mostra
/// (postgresql://usuario:senha@host/banco?sslmode=require), para colar o mesmo valor no Render e no GitHub.
/// </summary>
public static class ConexaoDoBanco
{
    public static string Normalizar(string conexao)
    {
        if (!conexao.StartsWith("postgres://") && !conexao.StartsWith("postgresql://"))
            return conexao;

        var url = new Uri(conexao);
        var usuarioESenha = url.UserInfo.Split(':', 2);
        return new NpgsqlConnectionStringBuilder
        {
            Host = url.Host,
            Port = url.Port > 0 ? url.Port : 5432,
            Database = Uri.UnescapeDataString(url.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(usuarioESenha[0]),
            Password = usuarioESenha.Length > 1 ? Uri.UnescapeDataString(usuarioESenha[1]) : null,
            SslMode = SslMode.Require,
        }.ConnectionString;
    }
}
