namespace ViaPermanente.Dominio.Ia;

/// <summary>As fotos de exemplo da demonstração da IA (fotos de via do teste do dataset Dormente_Detection, CC BY 4.0).</summary>
public interface IExemploIaRepository
{
    /// <summary>Os nomes das fotos de exemplo, em ordem.</summary>
    IReadOnlyList<string> Nomes();
    /// <summary>A foto pelo nome; nula se o nome não é um dos exemplos (nunca abre outro arquivo).</summary>
    byte[]? Ler(string nome);
}
