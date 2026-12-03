// Program.cs: liga e sobe o back do YBYRA na porta 8045. Lê o .env e registra o banco, os repositórios e os services.
// Tudo exige login (o token da pessoa ou a chave do carro), menos o que tem [AllowAnonymous]; o cargo de cada rota fica no handler.
// Na primeira subida, aplica as migrações (se pedido) e cria o supervisor do .env.
using System.Text.Json.Serialization;
using DotNetEnv;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using ViaPermanente.Api.Campo;
using ViaPermanente.Api.Ia;
using ViaPermanente.Dados.Ia;
using ViaPermanente.Dominio.Ia;
using ViaPermanente.Api.Via;
using ViaPermanente.Api.Comum;
using ViaPermanente.Api.Helpers;
using ViaPermanente.Api.Models;
using ViaPermanente.Dados;
using ViaPermanente.Dados.Ambiental;
using ViaPermanente.Dados.Apresentacao;
using ViaPermanente.Dados.Armazens;
using ViaPermanente.Dados.Campo;
using ViaPermanente.Dados.Catalogos;
using ViaPermanente.Dados.Chegadas;
using ViaPermanente.Dados.Indicadores;
using ViaPermanente.Dados.Integracoes;
using ViaPermanente.Dados.Laudos;
using ViaPermanente.Dados.Pecas;
using ViaPermanente.Dados.Pedidos;
using ViaPermanente.Dados.Pessoas;
using ViaPermanente.Dados.Via;
using ViaPermanente.Dominio.Ambiental;
using ViaPermanente.Dominio.Apresentacao;
using ViaPermanente.Dominio.Armazens;
using ViaPermanente.Dominio.Campo;
using ViaPermanente.Dominio.Catalogos;
using ViaPermanente.Dominio.Chegadas;
using ViaPermanente.Dominio.Indicadores;
using ViaPermanente.Dominio.Integracoes;
using ViaPermanente.Dominio.Laudos;
using ViaPermanente.Dominio.Pecas;
using ViaPermanente.Dominio.Pedidos;
using ViaPermanente.Dominio.Pessoas;
using ViaPermanente.Dominio.Via;

// Segredos (conexão do banco, chave do JWT, supervisor inicial) vêm do .env, que fica fora do git.
// Variável de ambiente já definida (Docker, testes) vale mais que o .env.
Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// No Docker, o log sai no console em JSON e o próprio Docker guarda (docker compose logs).
if (builder.Configuration.GetValue<bool>("Logs:Json"))
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(o => o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffzzz ");
}

// Sem a conexão do banco o back não tem o que fazer: para logo, com a mensagem de onde configurar.
var conexao = builder.Configuration.GetConnectionString("ViaPermanente");
if (string.IsNullOrWhiteSpace(conexao))
    throw new InvalidOperationException("Falta ConnectionStrings__ViaPermanente no .env (veja .env.exemplo).");

// Chave do JWT curta deixaria o token fácil de forjar: com menos de 32 caracteres o back não sobe.
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOpcoes>() ?? new JwtOpcoes();
if (jwt.Chave.Length < 32)
    throw new InvalidOperationException("Jwt__Chave no .env precisa ter pelo menos 32 caracteres.");
builder.Services.AddSingleton(jwt);

// O banco é o SQL Server (decisão: SQL Server no lugar do MySQL), com um contexto do EF Core por chamada.
builder.Services.AddDbContext<ViaPermanenteContext>(o => o.UseSqlServer(conexao));

// Repositórios (projeto Dados): cada interface do Dominio ligada à sua implementação, um por chamada HTTP (Scoped).
builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
builder.Services.AddScoped<ICatalogoRepository, CatalogoRepository>();
builder.Services.AddScoped<IParametroRepository, ParametroRepository>();
builder.Services.AddScoped<IApresentacaoRepository, ApresentacaoRepository>();
builder.Services.AddScoped<IPedidoRepository, PedidoRepository>();
builder.Services.AddScoped<IOfertaRepository, OfertaRepository>();
builder.Services.AddScoped<INotaFiscalRepository, NotaFiscalRepository>();
builder.Services.AddScoped<IChegadaRepository, ChegadaRepository>();
builder.Services.AddScoped<IPecaRepository, PecaRepository>();
builder.Services.AddScoped<IClassificacaoRepository, ClassificacaoRepository>();
builder.Services.AddScoped<IFotoPecaRepository, FotoPecaRepository>();
builder.Services.AddScoped<ISinaisPecaRepository, SinaisPecaRepository>();
builder.Services.AddScoped<IPassagemConsultaRepository, PassagemConsultaRepository>();
builder.Services.AddScoped<ITrechoMapaRepository, TrechoMapaRepository>();
builder.Services.AddScoped<IVarreduraRepository, VarreduraRepository>();
builder.Services.AddScoped<IAlertaRepository, AlertaRepository>();
builder.Services.AddScoped<IInspecaoRepository, InspecaoRepository>();
builder.Services.AddScoped<ITrocaRepository, TrocaRepository>();
builder.Services.AddScoped<ILoteTrocaRepository, LoteTrocaRepository>();
builder.Services.AddScoped<IRelatorioAmbientalRepository, RelatorioAmbientalRepository>();
builder.Services.AddScoped<IParticaoRepository, ParticaoRepository>();
builder.Services.AddScoped<IArmazemRepository, ArmazemRepository>();
builder.Services.AddScoped<IHistoricoRepository, HistoricoRepository>();
builder.Services.AddScoped<ICadastroRepository, CadastroRepository>();
builder.Services.AddScoped<IPlanilhaNotaRepository, PlanilhaNotaRepository>();
builder.Services.AddScoped<IIntegracaoLogRepository, IntegracaoLogRepository>();
builder.Services.AddScoped<IPlanilhaExportacaoRepository, PlanilhaExportacaoRepository>();
builder.Services.AddScoped<IDocumentoPdfRepository, DocumentoPdfRepository>();
builder.Services.AddScoped<IIndicadorRepository, IndicadorRepository>();
builder.Services.AddScoped<ILeituraOcrRepository, LeituraOcrRepository>();
// O tessdata e a pasta das fotos ficam na raiz do CPTM-back, a não ser que o .env diga outra coisa.
var raiz = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", ".."));
builder.Services.AddSingleton<IOcrRepository>(new TesseractOcrRepository(builder.Configuration["Ocr:Tessdata"] ?? Path.Combine(raiz, "tessdata")));
builder.Services.AddSingleton<IFotoRepository>(new FotoRepository(builder.Configuration["Fotos:Pasta"] ?? Path.Combine(raiz, "fotos")));
// Services (projeto Dominio): as regras de negócio de cada etapa do fluxo, também um por chamada HTTP.
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<CatalogoService>();
builder.Services.AddScoped<ParametroService>();
builder.Services.AddScoped<ApresentacaoService>();
builder.Services.AddScoped<DemonstracaoService>();
builder.Services.AddScoped<PedidoService>();
builder.Services.AddScoped<OfertaService>();
builder.Services.AddScoped<NotaFiscalService>();
builder.Services.AddScoped<ChegadaService>();
builder.Services.AddScoped<PecaService>();
builder.Services.AddScoped<ClassificacaoService>();
builder.Services.AddScoped<FotoPecaService>();
builder.Services.AddScoped<PassagemConsultaService>();
builder.Services.AddScoped<TrechoMapaService>();
builder.Services.AddScoped<LeituraService>();
builder.Services.AddScoped<QualidadeService>();
builder.Services.AddScoped<ArmazemService>();
builder.Services.AddScoped<VarreduraService>();
builder.Services.AddScoped<AlertaService>();
builder.Services.AddScoped<InspecaoService>();
builder.Services.AddScoped<TrocaService>();
builder.Services.AddScoped<LoteTrocaService>();
builder.Services.AddScoped<FotoCampoService>();
builder.Services.AddScoped<PlanoCampoService>();
builder.Services.AddScoped<LinhaCampoService>();
builder.Services.AddScoped<OperadorCampoService>();
// A cópia das linhas (app, Entrega 2) vai compactada: até dezenas de MB de JSON viram poucos MB no 4G.
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
// O ao vivo do campo: o celular logado recebe os avisos do trabalho da noite (CampoHub em /hub/campo).
builder.Services.AddSignalR();
builder.Services.AddSingleton<AvisoAoVivo>();
builder.Services.AddScoped<RelatorioAmbientalService>();
builder.Services.AddScoped<ManutencaoLeituraViaService>();
builder.Services.AddScoped<ConferenciaService>();
builder.Services.AddScoped<VinculoTagService>();
builder.Services.AddScoped<HistoricoService>();
builder.Services.AddScoped<CadastroService>();
builder.Services.AddScoped<ImportacaoNotaService>();
builder.Services.AddScoped<ExportacaoService>();
builder.Services.AddScoped<LaudoService>();
builder.Services.AddScoped<IndicadorService>();
builder.Services.AddScoped<OcrPlacaService>();
// A IA dos dormentes (container Python, decisão de 2026-12-03): onde ela responde, o prazo e a releitura (seção Ia; no Docker, Ia__*).
// O endereço é o nome do serviço na rede do Docker (http://ia:8045); a IA nunca chama o back nem o banco.
var opcoesIa = builder.Configuration.GetSection("Ia").Get<IaOpcoes>() ?? new IaOpcoes();
opcoesIa.Exemplos = builder.Configuration["Ia:Exemplos"] ?? Path.Combine(raiz, "ia-exemplos");
builder.Services.AddSingleton(opcoesIa);
builder.Services.AddHttpClient<IIaRepository, IaRepository>(c =>
{
    c.BaseAddress = new Uri(opcoesIa.Endereco.TrimEnd('/') + "/");
    c.Timeout = TimeSpan.FromSeconds(opcoesIa.PrazoSegundos);
});
builder.Services.AddScoped<IAnaliseIaRepository, AnaliseIaRepository>();
builder.Services.AddSingleton<IExemploIaRepository>(new ExemploIaRepository(opcoesIa.Exemplos));
builder.Services.AddScoped<AnaliseIaService>();
// Tarefa de fundo: relê o que ficou em processamento quando a IA volta.
builder.Services.AddHostedService<ReleituraIaHandler>();
// Tarefa de fundo: uma vez por dia, a manutenção das partições semanais das leituras do carro (decisão: 90 dias de passagem).
builder.Services.AddHostedService<ManutencaoDiariaHandler>();

// Dois jeitos de se identificar: o token JWT da pessoa (padrão) e a chave de máquina do carro da via (esquema próprio).
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        // Mantém os nomes curtos dos dados do token (sub, role), sem trocar pelos nomes longos da Microsoft.
        o.MapInboundClaims = false;
        o.TokenValidationParameters = TokenHelper.Parametros(jwt);
        // A cada chamada: conta ativa e sessão atual (sair e desativar derrubam o token na hora).
        o.Events = Seguranca.EventosDoToken();
    })
    .AddScheme<AuthenticationSchemeOptions, ChaveCarroHandler>(ChaveCarroHandler.Esquema, null);
// Tudo exige login, a não ser o que tem [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Origens do appsettings; em desenvolvimento (Cors:RedeLocal) também o front aberto pelo celular no mesmo Wi-Fi.
var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
var redeLocal = builder.Configuration.GetValue<bool>("Cors:RedeLocal");
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(origem => origens.Contains(origem) || (redeLocal && RedeLocalHelper.EhFrontDaRede(origem)))
    .AllowAnyHeader()
    .AllowAnyMethod()));

// No máximo N tentativas de login por minuto por aparelho (Seguranca:TentativasPorMinuto, padrão 10).
builder.Services.AddLimiteDeLogin(builder.Configuration.GetValue("Seguranca:TentativasPorMinuto", 10));
// Erro no formato padrão (ProblemDetails); a regra de negócio quebrada vira 400 com a mensagem (ErroHandler).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErroHandler>();
// O /hc confere o banco (BancoHealthCheck: fora, 503) e a IA (IaHealthCheck: fora, só "degradado", continua 200).
builder.Services.AddHealthChecks()
    .AddCheck<BancoHealthCheck>("banco")
    .AddCheck<IaHealthCheck>("ia", failureStatus: HealthStatus.Degraded);
// Enum como texto no JSON: o Angular manda e recebe "Tecnico", não 1.
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Swagger (só no desenvolvimento): a página de testar a API, com o campo para colar o token do login.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Via Permanente API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Cole o token de POST /api/auth/login"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
    });
});

var app = builder.Build();

// HTTPS de produção (Seguranca:ExigirHttps: verdadeiro no appsettings, falso no Development e no Docker local).
app.UseHttpsDeProducao(builder.Configuration.GetValue("Seguranca:ExigirHttps", false));
app.UseCabecalhosDeSeguranca();
// Compacta só a cópia das linhas (resposta grande, sem nada que o usuário digite refletido nela).
app.UseWhen(c => c.Request.Path.StartsWithSegments("/api/campo/linha"), a => a.UseResponseCompression());

// A ordem importa: primeiro o tratamento de erro, depois o CORS, o limite, o login e a permissão.
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<CampoHub>("/hub/campo");
// GET /hc: o back subiu e alcança o banco? Sem login (padrão do Victor: porta 8045 e /hc em todo back).
app.MapHealthChecks("/hc", Saude.Opcoes()).AllowAnonymous();

// Primeira subida: aplica as migrações (no Docker) e cria o supervisor do .env se o banco ainda não tem usuário.
using (var escopo = app.Services.CreateScope())
{
    // Só migra quando a configuração pede (o Docker liga Banco__MigrarAoIniciar).
    if (builder.Configuration.GetValue<bool>("Banco:MigrarAoIniciar"))
        await escopo.ServiceProvider.GetRequiredService<ViaPermanenteContext>().Database.MigrateAsync();
    var inicial = builder.Configuration.GetSection("UsuarioInicial");
    await escopo.ServiceProvider.GetRequiredService<UsuarioService>()
        .GarantirSupervisorInicial(inicial["Nome"], inicial["Email"], inicial["Senha"]);
}

app.Run();

/// <summary>Aberta para os testes que sobem a API inteira (WebApplicationFactory).</summary>
public partial class Program;
