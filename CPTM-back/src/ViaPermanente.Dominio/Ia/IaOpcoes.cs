namespace ViaPermanente.Dominio.Ia;

/// <summary>A configuração da IA dos dormentes (seção "Ia" do appsettings; no Docker, as variáveis Ia__*).</summary>
public class IaOpcoes
{
    /// <summary>Onde a IA responde: no Docker, o nome do serviço na rede interna (http://ia:8045).</summary>
    public string Endereco { get; set; } = "http://ia:8045";
    /// <summary>Quanto esperar a resposta da IA, em segundos; passou disso, a foto fica em processamento.</summary>
    public int PrazoSegundos { get; set; } = 20;
    /// <summary>De quanto em quanto tempo o back relê o que ficou em processamento, em segundos.</summary>
    public int ReleituraSegundos { get; set; } = 30;
    /// <summary>Quantos erros da própria IA na mesma foto até ela sair da fila automática.</summary>
    public int TentativasPorFoto { get; set; } = 3;
    /// <summary>A pasta das fotos de exemplo da demonstração.</summary>
    public string Exemplos { get; set; } = "ia-exemplos";
}
