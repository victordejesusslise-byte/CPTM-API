using System.Globalization;
using ViaPermanente.Dados.Ia;
using ViaPermanente.Dominio.Ia;

namespace ViaPermanente.Testes.Ia;

/// <summary>Só roda com a IA de verdade no ar (VIA_TESTE_IA, ex.: http://ia:8045 no docker compose --profile testes); sem ela, aparece como ignorado.</summary>
public sealed class FatoComIaDeVerdadeAttribute : FactAttribute
{
    public FatoComIaDeVerdadeAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VIA_TESTE_IA")))
            Skip = "Sem VIA_TESTE_IA: a IA de verdade não está no ar (rode pelo docker compose --profile testes).";
    }
}

/// <summary>
/// O contrato com a IA de verdade (container Python): o /hc responde e as 3 fotos de teste dão o mesmo que o prever.py original
/// (CSV guardado em Recursos/ia-esperado.csv). É a prova de que a porta HTTP não mudou o que a IA responde.
/// </summary>
[Trait("Categoria", "IaDeVerdade")]
public class IaDeVerdadeTestes
{
    private static IaRepository Ia()
    {
        var opcoes = new IaOpcoes { Endereco = Environment.GetEnvironmentVariable("VIA_TESTE_IA")!, PrazoSegundos = 60 };
        return new IaRepository(new HttpClient { BaseAddress = new Uri(opcoes.Endereco.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(60) }, opcoes);
    }

    /// <summary>A pasta ia-exemplos, subindo a partir da pasta dos testes (no PC, CPTM-back; no Docker, /src).</summary>
    private static string Exemplos()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "ia-exemplos"))) return Path.Combine(d.FullName, "ia-exemplos");
        throw new DirectoryNotFoundException("ia-exemplos");
    }

    [FatoComIaDeVerdade]
    public async Task Hc_da_ia_da_200() => Assert.True(await Ia().EstaNoAr());

    [FatoComIaDeVerdade]
    public async Task As_tres_fotos_de_teste_dao_o_mesmo_que_o_prever_py()
    {
        // O CSV do prever.py: ; entre colunas e vírgula decimal (Excel em português).
        var esperado = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Recursos", "ia-esperado.csv")).Skip(1)
            .Select(l => l.Split(';')).ToLookup(c => c[0]);
        static double Numero(string v) => double.Parse(v.Replace(',', '.'), CultureInfo.InvariantCulture);

        for (var i = 1; i <= 3; i++)
        {
            var nome = $"exemplo-{i}.jpg";
            var resposta = await Ia().Analisar(100 + i, await File.ReadAllBytesAsync(Path.Combine(Exemplos(), nome)), ".jpg");
            var linhas = esperado[nome].ToList();

            // "Qual é qual" e o mesmo número de dormentes; cada um com a mesma caixa, classe e confiança do prever.py.
            Assert.Equal(100 + i, resposta.Pedido);
            Assert.Equal(linhas.Count, resposta.Dormentes.Count);
            foreach (var (linha, d) in linhas.Zip(resposta.Dormentes))
            {
                Assert.Equal(int.Parse(linha[1]), d.Numero);
                Assert.InRange(d.X1, int.Parse(linha[2]) - 1, int.Parse(linha[2]) + 1);
                Assert.InRange(d.Y1, int.Parse(linha[3]) - 1, int.Parse(linha[3]) + 1);
                Assert.InRange(d.X2, int.Parse(linha[4]) - 1, int.Parse(linha[4]) + 1);
                Assert.InRange(d.Y2, int.Parse(linha[5]) - 1, int.Parse(linha[5]) + 1);
                Assert.Equal(Numero(linha[6]), d.ConfiancaDeteccao, 0.001);
                Assert.Equal(linha[7], d.Qualidade);
                Assert.Equal(Numero(linha[8]), d.ConfiancaQualidade, 0.001);
                Assert.Equal(linha[10], string.Join(", ", d.Revisar));
            }
        }
    }
}
