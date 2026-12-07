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

/// <summary>
/// Chaves de <see cref="SettingParameter"/>.
/// </summary>
public static class SettingKeys
{
    /// <summary>Lotação usada pelos horários liberados que não têm lotação própria.</summary>
    public const string DefaultSlotCapacity = "Agenda.DefaultSlotCapacity";
}
