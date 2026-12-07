namespace VittaNexo.Application.DTOs;

public class UserDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? StudentId { get; set; }
}

public class LoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

/// <summary>Troca de senha feita pelo próprio usuário (obrigatória ou voluntária).</summary>
public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class LoginResponse
{
    public string Token { get; set; } = string.Empty;
    public UserDto User { get; set; } = new();

    /// <summary>Verdadeiro quando o usuário precisa criar uma senha nova antes de usar o sistema.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Cliente do usuário; nulo para o ADM.</summary>
    public Guid? ClientId { get; set; }
}

/// <summary>Motivo da recusa do login.</summary>
public enum LoginFailureReason
{
    None = 0,
    /// <summary>Usuário inexistente, inativo ou senha incorreta.</summary>
    CredenciaisInvalidas = 1,
    /// <summary>Usuário com perfil Client cujo Cliente está desativado.</summary>
    ClienteInativo = 2,
    /// <summary>Aluno cujo Cliente está desativado.</summary>
    AlunoDeClienteInativo = 3
}

/// <summary>Resultado do login: a resposta com o token ou o motivo da recusa.</summary>
public sealed class LoginResult
{
    private LoginResult(LoginResponse? response, LoginFailureReason failure)
    {
        Response = response;
        Failure = failure;
    }

    public LoginResponse? Response { get; }
    public LoginFailureReason Failure { get; }
    public bool Succeeded => Response != null;

    public static LoginResult Success(LoginResponse response) =>
        new(response ?? throw new ArgumentNullException(nameof(response)), LoginFailureReason.None);

    public static LoginResult Fail(LoginFailureReason reason) =>
        reason == LoginFailureReason.None
            ? throw new ArgumentException("Uma recusa precisa de motivo.", nameof(reason))
            : new(null, reason);
}