using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ViaPermanente.Dominio.Ia;
using ViaPermanente.Dominio.Ia.Dtos;

namespace ViaPermanente.Dados.Ia;

/// <summary>
/// A conversa com o container da IA (Python) por HTTP: POST /analisar e GET /hc, em http://ia:8045 no Docker.
/// Fora do ar, demora ou erro viram IaSemRespostaException com o motivo; a foto fica em processamento (Victor, 2026-12-03).
/// </summary>
public class IaRepository(HttpClient http, IaOpcoes opcoes) : IIaRepository
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<RespostaIa> Analisar(int pedido, byte[] foto, string extensao, CancellationToken ct = default)
    {
        // O formulário que a porta da IA espera: o número do pedido e o arquivo da foto.
        using var formulario = new MultipartFormDataContent
        {
            { new StringContent(pedido.ToString()), "pedido" },
            { new ByteArrayContent(foto), "foto", "foto" + extensao }
        };
        HttpResponseMessage resposta;
        try
        {
            resposta = await http.PostAsync("analisar", formulario, ct);
        }
        catch (HttpRequestException)
        {
            // Recusou a conexão ou o nome "ia" não existe: o container está parado.
            throw new IaSemRespostaException("IA fora do ar", false);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            // O prazo do HttpClient estourou (o back não estava parando).
            throw new IaSemRespostaException($"IA demorou mais de {opcoes.PrazoSegundos} s", false);
        }

        using (resposta)
        {
            // 503: a IA subiu mas os modelos não carregaram; é como estar fora do ar (não é culpa da foto).
            if (resposta.StatusCode == HttpStatusCode.ServiceUnavailable)
                throw new IaSemRespostaException("IA fora do ar", false);
            if (!resposta.IsSuccessStatusCode)
                throw new IaSemRespostaException($"IA devolveu erro: {(int)resposta.StatusCode} {await resposta.Content.ReadAsStringAsync(ct)}", true);
            try
            {
                return await resposta.Content.ReadFromJsonAsync<RespostaIa>(Json, ct)
                    ?? throw new IaSemRespostaException("IA devolveu erro: resposta vazia", true);
            }
            catch (JsonException e)
            {
                throw new IaSemRespostaException($"IA devolveu erro: resposta que não é o contrato ({e.Message})", true);
            }
        }
    }

    public async Task<bool> EstaNoAr(CancellationToken ct = default)
    {
        // Qualquer coisa que não seja 200 no /hc (inclusive não responder) é "fora do ar".
        try
        {
            using var resposta = await http.GetAsync("hc", ct);
            return resposta.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return false;
        }
    }
}
