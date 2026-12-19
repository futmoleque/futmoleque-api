using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Testes;

public class CartinhaTestes
{
    [Theory]
    [InlineData(0, CategoriaDaCartinha.Bronze)]
    [InlineData(19, CategoriaDaCartinha.Bronze)]
    [InlineData(20, CategoriaDaCartinha.Prata)]
    [InlineData(69, CategoriaDaCartinha.Prata)]
    [InlineData(70, CategoriaDaCartinha.Ouro)]
    public void Categoria_vem_das_partidas(int partidas, CategoriaDaCartinha categoria) =>
        Assert.Equal(categoria, CategoriasDaCartinha.Para(partidas));

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0x10, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, null)]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46 }, null)]
    public void Tipo_da_imagem_vem_da_assinatura(byte[] bytes, string? tipo) =>
        Assert.Equal(tipo, Foto.TipoDaImagem(bytes));
}
