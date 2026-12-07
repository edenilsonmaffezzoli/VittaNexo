namespace VittaNexo.Api.Middleware;

/// <summary>
/// Códigos e mensagens de erro da situação da conta, usados no login e no
/// <see cref="AccountStatusMiddleware"/>. O Portal e o App reagem pelo código.
/// </summary>
public static class AccountStatusErrors
{
    /// <summary>Token emitido antes de uma troca ou redefinição de senha, ou de usuário removido ou inativo.</summary>
    public const string SessaoInvalidaCode = "SESSAO_INVALIDA";
    public const string SessaoInvalidaMessage = "Sessão expirada. Entre novamente";

    /// <summary>Cliente desativado pelo ADM (vale para o Cliente e para os Alunos dele).</summary>
    public const string ClienteInativoCode = "CLIENTE_INATIVO";
    public const string ClienteInativoClientMessage = "Acesso do cliente desativado. Fale com o suporte do VittaNexo";
    public const string ClienteInativoStudentMessage = "Acesso desativado. Fale com o seu estúdio";

    /// <summary>Usuário com senha provisória que ainda não criou a senha nova.</summary>
    public const string TrocaDeSenhaObrigatoriaCode = "TROCA_DE_SENHA_OBRIGATORIA";
    public const string TrocaDeSenhaObrigatoriaMessage = "Crie uma senha nova para continuar";
}
