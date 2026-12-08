namespace VittaNexo.Domain.Entities;

/// <summary>
/// Parâmetro de configuração do sistema (chave e valor).
/// </summary>
public class SettingParameter
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
