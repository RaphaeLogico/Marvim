namespace MarvimAssistant.Tests;

public sealed class DinheiroTests
{
    [Theory]
    [InlineData(249L, "2,49 €")]
    [InlineData(5L, "0,05 €")]
    [InlineData(0L, "0,00 €")]
    [InlineData(100L, "1,00 €")]
    [InlineData(123400L, "1234,00 €")]
    [InlineData(-50L, "-0,50 €")]
    [InlineData(-1299L, "-12,99 €")]
    public void Formata_em_euros_pt_PT_sem_separador_de_milhar(long centimos, string esperado)
    {
        Assert.Equal(esperado, Dinheiro.Format(centimos));
    }

    [Fact]
    public void O_sufixo_do_Item_e_ponto_medio_e_valor()
    {
        Assert.Equal(" · 2,49 €", Dinheiro.Sufixo(249));
    }

    [Theory]
    [InlineData("arroz · 2,49 €", "arroz", 249L)]
    [InlineData("leite meio gordo · 0,89 €", "leite meio gordo", 89L)]
    [InlineData("desconto · -0,50 €", "desconto", -50L)]
    [InlineData("arroz   ·   2,49   €", "arroz", 249L)]
    public void Separa_o_sufixo_de_valor_do_texto(string linha, string texto, long centimos)
    {
        var (resto, valor) = Dinheiro.SepararSufixo(linha);

        Assert.Equal(texto, resto);
        Assert.Equal(centimos, valor);
    }

    [Theory]
    [InlineData("arroz")]
    [InlineData("arroz · 2 €")]
    [InlineData("arroz · 2.49 €")]
    [InlineData("arroz · 2,4 €")]
    [InlineData("arroz · 2,499 €")]
    [InlineData("arroz · 2,49 EUR")]
    [InlineData("arroz · 2,49 € a mais")]
    [InlineData("· 2,49 €")]
    [InlineData("arroz 2,49 €")]
    public void O_que_so_parece_valor_fica_no_texto(string linha)
    {
        var (resto, valor) = Dinheiro.SepararSufixo(linha);

        Assert.Equal(linha, resto);
        Assert.Null(valor);
    }

    [Fact]
    public void Formatar_e_separar_sao_inversos()
    {
        foreach (var centimos in new[] { 1L, 99L, 249L, 100000L, -5L })
        {
            var (resto, valor) = Dinheiro.SepararSufixo("item" + Dinheiro.Sufixo(centimos));

            Assert.Equal("item", resto);
            Assert.Equal(centimos, valor);
        }
    }
}
