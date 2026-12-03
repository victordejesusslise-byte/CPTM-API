using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ViaPermanente.Dominio.Pessoas.Models;

namespace ViaPermanente.Testes.Api;

/// <summary>
/// As rotas da IA pela API inteira, com a IA fora do ar (endereço morto): a foto fica em processamento e nada quebra,
/// só Técnico, Operador da via e Supervisor entram, o /hc continua 200 com a IA degradada e as fotos de exemplo não abrem outro arquivo.
/// </summary>
[Trait("Categoria", "Banco")]
[Collection("Banco")]
public class IaDaApiTestes(ApiDeTeste api) : IClassFixture<ApiDeTeste>
{
    private static MultipartFormDataContent Formulario(byte[] foto, string origem = "Arquivo")
    {
        var arquivo = new ByteArrayContent(foto);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return new MultipartFormDataContent { { arquivo, "foto", "via.jpg" }, { new StringContent(origem), "origem" } };
    }

    [Fact]
    public async Task Tecnico_manda_foto_com_ia_fora_do_ar_e_fica_em_processamento()
    {
        var cliente = api.Cliente(Cargo.Tecnico);

        var resposta = await cliente.PostAsync("/api/ia/analises", Formulario(Helpers.FotoHelperTestes.JpegMinimo()));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("EmProcessamento", json.RootElement.GetProperty("situacao").GetString());
        Assert.Equal("IA fora do ar", json.RootElement.GetProperty("motivo").GetString());
        var id = json.RootElement.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync($"/api/ia/analises/{id}")).StatusCode);
        var foto = await cliente.GetAsync($"/api/ia/analises/{id}/foto");
        Assert.Equal("image/jpeg", foto.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Operador_da_via_entra()
        => Assert.Equal(HttpStatusCode.OK, (await api.Cliente(Cargo.OperadorVia).GetAsync("/api/ia/saude")).StatusCode);

    [Fact]
    public async Task Especialista_nao_entra()
        => Assert.Equal(HttpStatusCode.Forbidden, (await api.Cliente(Cargo.Especialista).PostAsync("/api/ia/analises", Formulario(Helpers.FotoHelperTestes.JpegMinimo()))).StatusCode);

    [Fact]
    public async Task Hc_fica_200_com_ia_degradada()
    {
        var resposta = await api.Cliente().GetAsync("/hc");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("Degraded", json.RootElement.GetProperty("verificacoes").GetProperty("ia").GetProperty("status").GetString());
        Assert.Equal("Healthy", json.RootElement.GetProperty("verificacoes").GetProperty("banco").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Saude_pela_api_diz_que_a_ia_esta_fora_do_ar()
    {
        using var json = JsonDocument.Parse(await api.Cliente(Cargo.Tecnico).GetStringAsync("/api/ia/saude"));
        Assert.False(json.RootElement.GetProperty("noAr").GetBoolean());
    }

    [Fact]
    public async Task Exemplo_com_caminho_da_404()
    {
        var cliente = api.Cliente(Cargo.Supervisor);

        Assert.Contains("exemplo-1.jpg", await cliente.GetStringAsync("/api/ia/exemplos"));
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/ia/exemplos/exemplo-1.jpg")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/api/ia/exemplos/..%2F..%2Fappsettings.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/api/ia/exemplos/..%5Cappsettings.json")).StatusCode);
    }

    [Fact]
    public async Task Foto_cortada_da_400_dizendo_que_veio_cortada()
    {
        var resposta = await api.Cliente(Cargo.Tecnico).PostAsync("/api/ia/analises", Formulario(Helpers.FotoHelperTestes.JpegMinimo(comFim: false)));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("cortada", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Foto_grande_demais_e_recusada()
        => Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await api.Cliente(Cargo.Tecnico).PostAsync("/api/ia/analises", Formulario(new byte[20_000_001]))).StatusCode);
}
