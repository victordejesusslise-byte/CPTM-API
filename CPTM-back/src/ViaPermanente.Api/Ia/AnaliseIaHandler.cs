using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ViaPermanente.Api.Helpers;
using ViaPermanente.Dominio.Ia;
using ViaPermanente.Dominio.Ia.Dtos;
using ViaPermanente.Dominio.Ia.Models;
using ViaPermanente.Dominio.Pessoas.Models;

namespace ViaPermanente.Api.Ia;

/// <summary>
/// A tela "IA dos dormentes": manda a foto (câmera, arquivo ou exemplo), vê o resultado, o histórico e lê de novo.
/// Rotas em /api/ia; quem chama: Técnico, Operador da via e Supervisor. É a IA do dormente na via, do Campo; nada do
/// Especialista nem da Peça (Victor, 2026-12-03). A IA não é chamada por aqui direto: o service grava o pedido e conversa com o container dela.
/// </summary>
[ApiController]
[Route("api/ia")]
[Authorize(Roles = $"{nameof(Cargo.Tecnico)},{nameof(Cargo.OperadorVia)},{nameof(Cargo.Supervisor)}")]
public class AnaliseIaHandler(AnaliseIaService ia, IExemploIaRepository exemplos) : ControllerBase
{
    private const long TamanhoMaximo = 20_000_000;

    /// <summary>Manda a foto (campo "foto") à IA; 201 com a análise, concluída ou em processamento (IA fora do ar não é erro).</summary>
    [HttpPost("analises")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TamanhoMaximo + 100_000)]
    public async Task<ActionResult<AnaliseIaDto>> Analisar(IFormFile foto, [FromForm] OrigemAnaliseIa origem, [FromForm] int? idDormente)
    {
        // Foto acima de 20 MB nem vai para a IA.
        if (foto.Length > TamanhoMaximo)
            return Problem("A foto passa de 20 MB.", statusCode: StatusCodes.Status413PayloadTooLarge);
        using var memoria = new MemoryStream();
        await foto.CopyToAsync(memoria);
        // Sem o cancelamento da requisição: se a pessoa fechar a tela, a análise segue e fica gravada.
        var analise = await ia.Analisar(memoria.ToArray(), Path.GetExtension(foto.FileName), origem, idDormente, TokenHelper.IdUsuario(User));
        return StatusCode(StatusCodes.Status201Created, analise);
    }

    /// <summary>Uma análise com os dormentes; 404 se não existe.</summary>
    [HttpGet("analises/{id:int}")]
    public async Task<ActionResult<AnaliseIaDto>> Buscar(int id)
        => await ia.Buscar(id) is { } analise ? analise : NotFound();

    /// <summary>As últimas 20 análises, para o histórico.</summary>
    [HttpGet("analises")]
    public Task<IReadOnlyList<AnaliseIaDto>> Ultimas() => ia.Ultimas();

    /// <summary>"Ler de novo": volta para a fila e já tenta; 404 se não existe, 400 se já foi concluída.</summary>
    [HttpPost("analises/{id:int}/ler-de-novo")]
    public async Task<ActionResult<AnaliseIaDto>> LerDeNovo(int id)
        => await ia.LerDeNovo(id) is { } analise ? analise : NotFound();

    /// <summary>A foto da análise; 404 se não existe.</summary>
    [HttpGet("analises/{id:int}/foto")]
    public async Task<IActionResult> Foto(int id)
        => await ia.Foto(id) is { } foto ? File(foto.Conteudo, foto.Tipo) : NotFound();

    /// <summary>A IA está no ar? Pela API (e não pelo /hc) para funcionar também no app, pelo Tailscale.</summary>
    [HttpGet("saude")]
    public Task<SaudeIaDto> Saude() => ia.Saude();

    /// <summary>Os nomes das fotos de exemplo da demonstração.</summary>
    [HttpGet("exemplos")]
    public IReadOnlyList<string> Exemplos() => exemplos.Nomes();

    /// <summary>Uma foto de exemplo; 404 se o nome não é um dos exemplos.</summary>
    [HttpGet("exemplos/{nome}")]
    public IActionResult Exemplo(string nome)
        => exemplos.Ler(nome) is { } foto
            ? File(foto, nome.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg")
            : NotFound();
}
