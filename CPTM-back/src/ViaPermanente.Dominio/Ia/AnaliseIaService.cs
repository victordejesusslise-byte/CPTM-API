using System.Diagnostics;
using ViaPermanente.Dominio.Comum;
using ViaPermanente.Dominio.Helpers;
using ViaPermanente.Dominio.Ia.Dtos;
using ViaPermanente.Dominio.Ia.Models;
using ViaPermanente.Dominio.Laudos;

namespace ViaPermanente.Dominio.Ia;

/// <summary>
/// A análise da foto pela IA dos dormentes: guarda a foto, grava o pedido, manda à IA e grava o que ela achou.
/// Se a IA cair, demorar ou errar, não é falha: a foto fica em processamento, com o motivo, e a releitura tenta de novo
/// (Victor, 2026-12-03). A IA nunca toca no banco; só este service grava (Plano da integração da IA).
/// </summary>
public class AnaliseIaService(IAnaliseIaRepository analises, IIaRepository ia, IFotoRepository fotos, IaOpcoes opcoes)
{
    private static readonly string[] Extensoes = [".jpg", ".jpeg", ".png"];
    private const string Esperando = "Esperando a resposta da IA";
    private const int TamanhoMotivo = 1000;

    // As classes como a IA escreve (snake_case do Python) e o enum do sistema.
    private static readonly Dictionary<string, QualidadeDormenteIa> Qualidades = new()
    {
        ["bom"] = QualidadeDormenteIa.Bom, ["razoavel"] = QualidadeDormenteIa.Razoavel, ["ruim"] = QualidadeDormenteIa.Ruim,
        ["critico"] = QualidadeDormenteIa.Critico, ["nao_avaliavel"] = QualidadeDormenteIa.NaoAvaliavel, ["nao_madeira"] = QualidadeDormenteIa.NaoMadeira
    };

    /// <summary>Guarda a foto, grava a análise em processamento e já manda à IA; devolve como ficou (concluída ou em processamento).</summary>
    public async Task<AnaliseIaDto> Analisar(byte[] foto, string extensao, OrigemAnaliseIa origem, int? idDormente, int idUsuario, CancellationToken ct = default)
    {
        // A foto e a peça são conferidas antes de gravar qualquer coisa.
        extensao = extensao.ToLowerInvariant();
        if (!Extensoes.Contains(extensao))
            throw new RegraDeNegocioException("A foto tem de ser JPG ou PNG.");
        if (foto.Length == 0)
            throw new RegraDeNegocioException("A foto está vazia.");
        // Foto que chegou cortada (o celular mandou fotos deitadas sem o final do arquivo): avisa na hora, sem guardar nem ir à IA.
        if (!FotoHelper.Completa(foto))
            throw new RegraDeNegocioException("A foto chegou cortada (faltou parte do arquivo). Escolha a foto de novo ou tire outra.");
        if (idDormente is { } id && !await analises.PecaExiste(id))
            throw new RegraDeNegocioException("A peça escolhida não existe.");

        // A foto e o pedido ficam gravados antes de chamar a IA: se ela cair, nada se perde.
        var analise = await analises.Criar(new AnaliseIa
        {
            IdUsuario = idUsuario, IdDormente = idDormente, FotoArquivo = fotos.Salvar(foto, "ia", extensao), Origem = origem,
            Situacao = SituacaoAnaliseIa.EmProcessamento, Motivo = Esperando, DataPedido = DateTime.Now
        });
        await Ler(analise, foto, ct);
        return (await Buscar(analise.IdAnalise))!;
    }

    /// <summary>A análise com os dormentes; nula se não existe.</summary>
    public async Task<AnaliseIaDto?> Buscar(int idAnalise)
        => await analises.Buscar(idAnalise) is { } a ? (await Montar([a]))[0] : null;

    /// <summary>A IA está no ar? (a etiqueta "IA no ar" da tela).</summary>
    public async Task<SaudeIaDto> Saude(CancellationToken ct = default) => new() { NoAr = await ia.EstaNoAr(ct) };

    /// <summary>As últimas 20 análises, da mais nova para a mais velha, para o histórico da tela.</summary>
    public async Task<IReadOnlyList<AnaliseIaDto>> Ultimas() => await Montar(await analises.Ultimas(20));

    /// <summary>A foto da análise e o tipo dela; nulo se a análise ou o arquivo não existem.</summary>
    public async Task<(byte[] Conteudo, string Tipo)?> Foto(int idAnalise)
    {
        if (await analises.Buscar(idAnalise) is not { } a || fotos.Ler(a.FotoArquivo) is not { } conteudo)
            return null;
        return (conteudo, a.FotoArquivo.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
    }

    /// <summary>"Ler de novo" da tela: zera os erros da IA, põe de volta na fila e já tenta ler; nulo se não existe.</summary>
    public async Task<AnaliseIaDto?> LerDeNovo(int idAnalise, CancellationToken ct = default)
    {
        if (await analises.Buscar(idAnalise) is not { } a)
            return null;
        if (a.Situacao == SituacaoAnaliseIa.Concluida)
            throw new RegraDeNegocioException("Esta análise já foi concluída.");
        await analises.VoltarParaFila(idAnalise, Esperando);
        await Reler(idAnalise, ct);
        return await Buscar(idAnalise);
    }

    /// <summary>
    /// A releitura (job do back): com a IA no ar, manda de novo o que ficou em processamento, da mais antiga para a mais nova,
    /// uma por vez. Para na primeira vez que a IA não responder. Devolve quantas concluiu.
    /// </summary>
    public async Task<int> Releitura(CancellationToken ct)
    {
        var fila = await analises.NaFila(opcoes.TentativasPorFoto, 20);
        // Sem nada na fila ou com a IA fora do ar, nem tenta (não gasta tentativa).
        if (fila.Count == 0 || !await ia.EstaNoAr(ct))
            return 0;
        var concluidas = 0;
        foreach (var id in fila)
        {
            var resultado = await Reler(id, ct);
            if (resultado == Resultado.Concluida) concluidas++;
            else if (resultado == Resultado.ForaDoAr) break;
        }
        return concluidas;
    }

    private enum Resultado { Concluida, ErroDaIa, ForaDoAr }

    /// <summary>Lê a foto guardada da análise e manda à IA de novo.</summary>
    private async Task<Resultado> Reler(int idAnalise, CancellationToken ct)
    {
        if (await analises.Buscar(idAnalise) is not { Situacao: SituacaoAnaliseIa.EmProcessamento } a)
            return Resultado.Concluida;
        // Foto sumida da pasta não se resolve sozinha: conta como erro, para sair da fila depois do limite.
        if (fotos.Ler(a.FotoArquivo) is not { } foto)
            return await Pendurar(a, new IaSemRespostaException("A foto não está mais na pasta de fotos", true));
        return await Ler(a, foto, ct);
    }

    /// <summary>Uma tentativa: manda à IA, confere a resposta e conclui; se não deu, deixa em processamento com o motivo.</summary>
    private async Task<Resultado> Ler(AnaliseIa a, byte[] foto, CancellationToken ct)
    {
        var relogio = Stopwatch.StartNew();
        try
        {
            var resposta = await ia.Analisar(a.IdAnalise, foto, Path.GetExtension(a.FotoArquivo), ct);
            // "Qual é qual": a resposta tem de ser deste pedido, senão iria para a análise errada.
            if (resposta.Pedido != a.IdAnalise)
                throw new IaSemRespostaException($"IA devolveu erro: resposta do pedido {resposta.Pedido}, e não do {a.IdAnalise}", true);
            var dormentes = resposta.Dormentes.Select(d => Converter(a.IdAnalise, d)).ToList();
            await analises.Concluir(a.IdAnalise, resposta, dormentes, DateTime.Now, (int)relogio.ElapsedMilliseconds);
            return Resultado.Concluida;
        }
        catch (IaSemRespostaException e)
        {
            return await Pendurar(a, e);
        }
    }

    /// <summary>Continua em processamento; no limite de erros da própria IA, o motivo diz que ela saiu da fila automática.</summary>
    private async Task<Resultado> Pendurar(AnaliseIa a, IaSemRespostaException e)
    {
        var erros = a.ErrosIa + (e.ErroDaIa ? 1 : 0);
        var motivo = e.ErroDaIa && erros >= opcoes.TentativasPorFoto ? $"A IA não conseguiu ler esta foto ({erros} tentativas)" : e.Motivo;
        await analises.Pendurar(a.IdAnalise, motivo.Length > TamanhoMotivo ? motivo[..TamanhoMotivo] : motivo, e.ErroDaIa);
        return e.ErroDaIa ? Resultado.ErroDaIa : Resultado.ForaDoAr;
    }

    /// <summary>Um dormente da resposta vira a linha do banco: a caixa (x1 y1 x2 y2) vira canto, largura e altura.</summary>
    private static AnaliseIaDormente Converter(int idAnalise, DormenteIa d)
    {
        // Classe que o sistema não conhece (ex.: um modelo novo): não grava nada, fica em processamento com o erro.
        if (!Qualidades.TryGetValue(d.Qualidade, out var qualidade))
            throw new IaSemRespostaException($"IA devolveu erro: qualidade desconhecida '{d.Qualidade}'", true);
        var revisar = string.Join(", ", d.Revisar);
        return new AnaliseIaDormente
        {
            IdAnalise = idAnalise, Numero = d.Numero, CaixaX = d.X1, CaixaY = d.Y1, CaixaLargura = d.X2 - d.X1, CaixaAltura = d.Y2 - d.Y1,
            ConfiancaDeteccao = Confianca(d.ConfiancaDeteccao), Qualidade = qualidade, ConfiancaQualidade = Confianca(d.ConfiancaQualidade),
            Cortado = d.Cortado, Revisar = revisar.Length == 0 ? null : revisar.Length > 200 ? revisar[..200] : revisar
        };
    }

    /// <summary>Confiança de 0 a 1 com 4 casas, como a coluna do banco.</summary>
    private static decimal Confianca(double valor) => Math.Round((decimal)Math.Clamp(valor, 0, 1), 4);

    /// <summary>Monta os DTOs com os dormentes de cada análise, numa consulta só.</summary>
    private async Task<List<AnaliseIaDto>> Montar(IReadOnlyList<AnaliseIa> lista)
    {
        var dormentes = (await analises.Dormentes(lista.Select(a => a.IdAnalise).ToList())).ToLookup(d => d.IdAnalise);
        return lista.Select(a => new AnaliseIaDto
        {
            Id = a.IdAnalise, Situacao = a.Situacao, Motivo = a.Motivo, Origem = a.Origem, IdDormente = a.IdDormente, Tentativas = a.Tentativas,
            NaFila = a.Situacao == SituacaoAnaliseIa.EmProcessamento && a.ErrosIa < opcoes.TentativasPorFoto,
            FotoLegivel = a.FotoLegivel, VersaoDetector = a.VersaoDetector, VersaoQualidade = a.VersaoQualidade,
            DataPedido = a.DataPedido, DataResposta = a.DataResposta, TempoMs = a.TempoMs,
            Dormentes = dormentes[a.IdAnalise].OrderBy(d => d.Numero).Select(d => new AnaliseIaDormenteDto
            {
                Numero = d.Numero, X = d.CaixaX, Y = d.CaixaY, Largura = d.CaixaLargura, Altura = d.CaixaAltura,
                ConfiancaDeteccao = d.ConfiancaDeteccao, Qualidade = d.Qualidade, ConfiancaQualidade = d.ConfiancaQualidade,
                Cortado = d.Cortado, Revisar = d.Revisar is null ? [] : [.. d.Revisar.Split(", ")]
            }).ToList()
        }).ToList();
    }
}
