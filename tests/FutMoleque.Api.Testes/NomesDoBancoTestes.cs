using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FutMoleque.Api.Testes;

/// <summary>Garante o padrão de nomes do banco (ver NomesDoBanco) sem precisar de conexão.</summary>
public class NomesDoBancoTestes
{
    private static readonly IModel Modelo = new FutMolequeDb(
        new DbContextOptionsBuilder<FutMolequeDb>().UseNpgsql("Host=localhost").Options).Model;

    [Fact]
    public void Tabelas_tem_o_nome_da_entidade_no_singular()
    {
        var tabelas = Modelo.GetEntityTypes().Select(e => e.GetTableName()!).Order();

        Assert.Equal(["chave_protecao_dados", "cidade", "dia_semana", "email_enviado", "estado", "jogo", "jogo_avaliacao", "jogo_estatistica", "jogo_experiencia", "jogo_jogador", "jogo_nota", "mensal", "mensal_horario", "mensal_membro", "solicitacao", "usuario", "usuario_claim", "usuario_foto", "usuario_login", "usuario_token"], tabelas);
    }

    [Fact]
    public void Colunas_chaves_e_indices_estao_em_snake_case()
    {
        var nomes = Modelo.GetEntityTypes().SelectMany(e =>
            e.GetProperties().Select(p => p.GetColumnName())
                .Concat(e.GetKeys().Select(k => k.GetName()!))
                .Concat(e.GetForeignKeys().Select(f => f.GetConstraintName()!))
                .Concat(e.GetIndexes().Select(i => i.GetDatabaseName()!)));

        Assert.All(nomes, nome => Assert.Matches("^[a-z]+(_[a-z]+)*$", nome));
    }

    [Theory]
    [InlineData("DataNascimento", "data_nascimento")]
    [InlineData("Nome", "nome")]
    [InlineData("UserId", "usuario_id")]
    [InlineData("EmailConfirmed", "email_confirmado")]
    public void Coluna_vem_da_propriedade(string propriedade, string coluna) =>
        Assert.Equal(coluna, NomesDoBanco.Coluna(propriedade));
}
