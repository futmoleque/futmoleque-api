using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>data_criacao e data_atualizacao (Issue #63) em todas as tabelas, preenchidas sozinhas.</summary>
public class DatasDoRegistroTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    [Fact]
    public async Task Todas_as_tabelas_do_banco_tem_as_duas_datas()
    {
        var semAsDatas = await Banco(db => db.Database.SqlQuery<string>($"""
            SELECT t.table_name AS "Value" FROM information_schema.tables t
            WHERE t.table_schema = 'public' AND t.table_type = 'BASE TABLE' AND t.table_name <> '__EFMigrationsHistory'
              AND (SELECT count(*) FROM information_schema.columns c
                   WHERE c.table_schema = t.table_schema AND c.table_name = t.table_name
                     AND c.column_name IN ('data_criacao', 'data_atualizacao')) <> 2
            """).ToListAsync(Cancelamento));

        Assert.Empty(semAsDatas);
    }

    [Fact]
    public async Task Atualizacao_fica_vazia_ate_a_primeira_alteracao_e_muda_a_cada_uma()
    {
        var antes = DateTimeOffset.UtcNow.AddSeconds(-1);
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));

        var criado = await Datas(mensal.Id);
        Assert.InRange(criado.Criacao, antes, DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Null(criado.Atualizacao);

        await Renomear(mensal.Id, "Primeira");
        var primeira = await Datas(mensal.Id);
        Assert.Equal(criado.Criacao, primeira.Criacao);
        Assert.True(primeira.Atualizacao > criado.Criacao);

        await Renomear(mensal.Id, "Segunda");
        var segunda = await Datas(mensal.Id);
        Assert.Equal(criado.Criacao, segunda.Criacao);
        Assert.True(segunda.Atualizacao > primeira.Atualizacao);
    }

    [Fact]
    public async Task Dados_carregados_pela_migracao_tem_a_data_de_criacao()
    {
        var semData = await Banco(db => db.DiasDaSemana.CountAsync(
            d => EF.Property<DateTimeOffset>(d, DatasDoRegistro.Criacao) < DateTimeOffset.UtcNow.AddDays(-1), Cancelamento));

        Assert.Equal(0, semData);
        Assert.Equal(7, await Banco(db => db.DiasDaSemana.CountAsync(Cancelamento)));
    }

    private Task Renomear(Guid mensalId, string nome) => Banco(async db =>
    {
        (await db.Mensais.SingleAsync(m => m.Id == mensalId, Cancelamento)).Nome = nome;
        await db.SaveChangesAsync(Cancelamento);
    });

    private Task<Registro> Datas(Guid mensalId) => Banco(db => db.Mensais.Where(m => m.Id == mensalId)
        .Select(m => new Registro(
            EF.Property<DateTimeOffset>(m, DatasDoRegistro.Criacao), EF.Property<DateTimeOffset?>(m, DatasDoRegistro.Atualizacao)))
        .SingleAsync(Cancelamento));

    private record Registro(DateTimeOffset Criacao, DateTimeOffset? Atualizacao);
}
