using VittaNexo.Domain.Entities;

namespace VittaNexo.Application.Services;

/// <summary>
/// Regras de senha num só lugar: senha provisória, senha nova, hash e troca obrigatória.
/// As funções só alteram a entidade <see cref="User"/> em memória; gravar no banco é tarefa de quem chama.
/// Erros de regra saem como <see cref="InvalidOperationException"/>, que os controllers traduzem para 400.
/// </summary>
public static class PasswordService
{
    public const int TemporaryMinLength = 6;
    public const int TemporaryMaxLength = 100;
    public const int NewMinLength = 8;
    public const int NewMaxLength = 100;

    public const string TemporaryLengthMessage = "A senha provisória deve ter de 6 a 100 caracteres";
    public const string NewLengthMessage = "A nova senha deve ter de 8 a 100 caracteres";
    public const string SameAsCurrentMessage = "A nova senha deve ser diferente da atual";
    public const string WrongCurrentMessage = "Senha atual incorreta";

    private const int BcryptWorkFactor = 12;

    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, BcryptWorkFactor);

    public static bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrEmpty(passwordHash))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(password ?? string.Empty, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // Hash corrompido ou em formato desconhecido: tratado como senha incorreta
            return false;
        }
    }

    /// <summary>Senha provisória: de 6 a 100 caracteres.</summary>
    public static void ValidateTemporary(string? password)
    {
        var length = password?.Length ?? 0;
        if (length < TemporaryMinLength || length > TemporaryMaxLength)
            throw new InvalidOperationException(TemporaryLengthMessage);
    }

    /// <summary>Senha nova: de 8 a 100 caracteres e diferente da atual.</summary>
    public static void ValidateNew(string? currentPassword, string? newPassword)
    {
        var length = newPassword?.Length ?? 0;
        if (length < NewMinLength || length > NewMaxLength)
            throw new InvalidOperationException(NewLengthMessage);

        if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
            throw new InvalidOperationException(SameAsCurrentMessage);
    }

    /// <summary>
    /// Define uma senha provisória (cadastro ou redefinição): grava o hash, liga a troca obrigatória
    /// e invalida os tokens emitidos antes.
    /// </summary>
    public static void SetTemporary(User user, string? temporaryPassword)
    {
        ArgumentNullException.ThrowIfNull(user);
        ValidateTemporary(temporaryPassword);

        user.PasswordHash = Hash(temporaryPassword!);
        user.MustChangePassword = true;
        user.TokenVersion++;
        user.UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Troca feita pelo próprio usuário: confere a senha atual, grava o hash da nova, desliga a troca
    /// obrigatória e invalida os tokens emitidos antes.
    /// </summary>
    public static void Change(User user, string? currentPassword, string? newPassword)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!Verify(currentPassword ?? string.Empty, user.PasswordHash))
            throw new InvalidOperationException(WrongCurrentMessage);

        ValidateNew(currentPassword, newPassword);

        user.PasswordHash = Hash(newPassword!);
        user.MustChangePassword = false;
        user.TokenVersion++;
        user.UpdatedAt = DateTime.UtcNow;
    }
}
