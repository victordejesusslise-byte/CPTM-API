using ViaPermanente.Dados;
using ViaPermanente.Dados.Ia;
using ViaPermanente.Dados.Laudos;
using ViaPermanente.Dados.Pessoas;
using ViaPermanente.Dominio.Comum;
using ViaPermanente.Dominio.Ia;
using ViaPermanente.Dominio.Ia.Dtos;
using ViaPermanente.Dominio.Ia.Models;
using ViaPermanente.Dominio.Pessoas;
using ViaPermanente.Dominio.Pessoas.Dtos;
using ViaPermanente.Dominio.Pessoas.Models;
using ViaPermanente.Testes.Ia;

namespace ViaPermanente.Testes.Banco;

/// <summary>
/// A análise da IA dos dormentes no SQL Server, com a IA falsa: resposta boa, IA fora do ar ou lenta, erro da própria IA,
/// "qual é qual", a releitura e a regra do Victor (2026-12-03): não existe "falhou", a foto fica em processamento com o motivo.
/// </summary>
[Trait("Categoria", "Banco")]
[Collection("Banco")]
public class AnaliseIaNoBancoTestes : IAsyncLifetime
{
    private readonly ViaPermanenteContext db = BancoDeTeste.Contexto();
    private readonly string fotos = Path.Combine(Path.GetTempPath(), "via-ia-fotos-" + Guid.NewGuid().ToString("N"));
    private readonly IaFalsa ia = new();
    private static readonly byte[] Foto = Helpers.FotoHelperTestes.JpegMinimo();
    private int idUsuario;

    public async Task InitializeAsync()
    {
        await BancoDeTeste.Recriar(db);
        idUsuario = (await new UsuarioService(new UsuarioRepository(db)).Criar(new NovoUsuarioDto
            { Nome = "T", Email = "t@teste.local", Senha = "senha-boa-1", Cargo = Cargo.Tecnico })).Id;
    }

    public async Task DisposeAsync()
    {
        await BancoDeTeste.Apagar(db);
        if (Directory.Exists(fotos)) Directory.Delete(fotos, true);
    }

    private AnaliseIaService Servico() => new(new AnaliseIaRepository(db), ia, new FotoRepository(fotos), new IaOpcoes());
    private Task<AnaliseIaDto> Mandar() => Servico().Analisar(Foto, ".jpg", OrigemAnaliseIa.Arquivo, null, idUsuario);

    [Fact]
    public async Task Resposta_boa_grava_os_dormentes_e_conclui()
    {
        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.Concluida, a.Situacao);
        Assert.Null(a.Motivo);
        Assert.Equal(1, a.Tentativas);
        Assert.Equal("best.pt abc1234567", a.VersaoDetector);
        Assert.Equal(2, a.Dormentes.Count);
        var critico = a.Dormentes[1];
        Assert.Equal((0, 200, 600, 70), (critico.X, critico.Y, critico.Largura, critico.Altura));
        Assert.Equal(QualidadeDormenteIa.Critico, critico.Qualidade);
        Assert.Equal(0.55m, critico.ConfiancaQualidade);
        Assert.True(critico.Cortado);
        Assert.Equal(["detecção incerta", "qualidade incerta"], critico.Revisar);
        Assert.Equal([a.Id], ia.Pedidos);
    }

    [Fact]
    public async Task Ia_fora_do_ar_fica_em_processamento_com_o_motivo()
    {
        ia.Erro = new IaSemRespostaException("IA fora do ar", false);

        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.EmProcessamento, a.Situacao);
        Assert.Equal("IA fora do ar", a.Motivo);
        Assert.True(a.NaFila);
        Assert.Empty(a.Dormentes);
        Assert.NotNull(new FotoRepository(fotos).Ler((await db.FindAsync<AnaliseIa>(a.Id))!.FotoArquivo));
    }

    [Fact]
    public async Task Prazo_estourado_fica_em_processamento()
    {
        ia.Erro = new IaSemRespostaException("IA demorou mais de 20 s", false);

        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.EmProcessamento, a.Situacao);
        Assert.Equal("IA demorou mais de 20 s", a.Motivo);
    }

    [Fact]
    public async Task Resposta_de_outro_pedido_fica_em_processamento()
    {
        ia.Responder = p => IaFalsa.DoisDormentes(p + 1);

        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.EmProcessamento, a.Situacao);
        Assert.StartsWith("IA devolveu erro: resposta do pedido", a.Motivo);
        Assert.Empty(a.Dormentes);
    }

    [Fact]
    public async Task Qualidade_desconhecida_fica_em_processamento()
    {
        ia.Responder = p => { var r = IaFalsa.DoisDormentes(p); r.Dormentes[0].Qualidade = "pinus"; return r; };

        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.EmProcessamento, a.Situacao);
        Assert.Equal("IA devolveu erro: qualidade desconhecida 'pinus'", a.Motivo);
        Assert.Empty(a.Dormentes);
    }

    [Fact]
    public async Task Erro_da_ia_tres_vezes_sai_da_fila()
    {
        ia.Erro = new IaSemRespostaException("IA devolveu erro: 500", true);
        var a = await Mandar();

        await Servico().Releitura(default);
        await Servico().Releitura(default);
        var depois = (await Servico().Buscar(a.Id))!;

        Assert.Equal(SituacaoAnaliseIa.EmProcessamento, depois.Situacao);
        Assert.Equal("A IA não conseguiu ler esta foto (3 tentativas)", depois.Motivo);
        Assert.False(depois.NaFila);
        Assert.Equal(0, await Servico().Releitura(default));
        Assert.Equal(3, ia.Pedidos.Count);
    }

    [Fact]
    public async Task Ler_de_novo_volta_para_a_fila_e_le()
    {
        ia.Erro = new IaSemRespostaException("IA devolveu erro: 500", true);
        var a = await Mandar();
        await Servico().Releitura(default);
        await Servico().Releitura(default);
        ia.Erro = null;

        var lida = (await Servico().LerDeNovo(a.Id))!;

        Assert.Equal(SituacaoAnaliseIa.Concluida, lida.Situacao);
        Assert.Equal(2, lida.Dormentes.Count);
        await Assert.ThrowsAsync<RegraDeNegocioException>(() => Servico().LerDeNovo(a.Id));
    }

    [Fact]
    public async Task Releitura_conclui_da_mais_antiga_para_a_mais_nova()
    {
        ia.Erro = new IaSemRespostaException("IA fora do ar", false);
        var primeira = await Mandar();
        var segunda = await Mandar();
        ia.Erro = null;
        ia.Pedidos.Clear();

        Assert.Equal(2, await Servico().Releitura(default));

        Assert.Equal([primeira.Id, segunda.Id], ia.Pedidos);
        Assert.Equal(SituacaoAnaliseIa.Concluida, (await Servico().Buscar(segunda.Id))!.Situacao);
    }

    [Fact]
    public async Task Releitura_com_ia_fora_do_ar_nao_tenta()
    {
        ia.Erro = new IaSemRespostaException("IA fora do ar", false);
        var a = await Mandar();
        ia.NoAr = false;

        Assert.Equal(0, await Servico().Releitura(default));
        Assert.Equal(1, (await Servico().Buscar(a.Id))!.Tentativas);
    }

    [Fact]
    public async Task Foto_sem_dormente_conclui_sem_dormentes()
    {
        ia.Responder = p => new RespostaIa { Pedido = p, FotoLegivel = true, Largura = 10, Altura = 10 };

        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.Concluida, a.Situacao);
        Assert.True(a.FotoLegivel);
        Assert.Empty(a.Dormentes);
    }

    [Fact]
    public async Task Foto_ilegivel_conclui_com_foto_ilegivel()
    {
        ia.Responder = p => new RespostaIa { Pedido = p, FotoLegivel = false };

        var a = await Mandar();

        Assert.Equal(SituacaoAnaliseIa.Concluida, a.Situacao);
        Assert.False(a.FotoLegivel);
    }

    [Fact]
    public async Task Extensao_invalida_e_recusada()
        => await Assert.ThrowsAsync<RegraDeNegocioException>(() => Servico().Analisar(Foto, ".gif", OrigemAnaliseIa.Arquivo, null, idUsuario));

    [Fact]
    public async Task Foto_cortada_e_recusada_antes_de_guardar_e_de_ir_a_ia()
    {
        // O celular mandou fotos deitadas sem o final do arquivo (2026-12-03): a IA respondia "não conseguiu ler".
        var cortada = Helpers.FotoHelperTestes.JpegMinimo(comFim: false);

        var erro = await Assert.ThrowsAsync<RegraDeNegocioException>(() => Servico().Analisar(cortada, ".jpg", OrigemAnaliseIa.Arquivo, null, idUsuario));

        Assert.Contains("cortada", erro.Message);
        Assert.Empty(ia.Pedidos);
        Assert.Empty(db.Set<AnaliseIa>());
        Assert.False(Directory.Exists(fotos));
    }

    [Fact]
    public async Task Peca_que_nao_existe_e_recusada()
        => await Assert.ThrowsAsync<RegraDeNegocioException>(() => Servico().Analisar(Foto, ".jpg", OrigemAnaliseIa.Arquivo, 999_999, idUsuario));

    [Fact]
    public async Task Concluir_duas_vezes_grava_os_dormentes_uma_vez()
    {
        ia.Erro = new IaSemRespostaException("IA fora do ar", false);
        var a = await Mandar();
        var repositorio = new AnaliseIaRepository(db);
        var resposta = IaFalsa.DoisDormentes(a.Id);
        AnaliseIaDormente Um() => new() { IdAnalise = a.Id, Numero = 1, CaixaLargura = 1, CaixaAltura = 1, ConfiancaDeteccao = 0.9m, ConfiancaQualidade = 0.9m };

        Assert.True(await repositorio.Concluir(a.Id, resposta, [Um()], DateTime.Now, 5));
        Assert.False(await repositorio.Concluir(a.Id, resposta, [Um()], DateTime.Now, 5));

        Assert.Single(await repositorio.Dormentes([a.Id]));
    }
}
