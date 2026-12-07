using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>
/// Mensalidades da plataforma (somente ADM): geração do mês e pagamentos registrados manualmente.
/// </summary>
[ApiController]
[Route("api/admin/invoices")]
[Authorize(Roles = "Admin")]
public class AdminInvoicesController : ControllerBase
{
    private readonly IClientInvoiceService _invoiceService;

    public AdminInvoicesController(IClientInvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    /// <summary>
    /// Gera a mensalidade do mês atual para cada Cliente ativo que ainda não a tem (idempotente).
    /// O Portal chama ao abrir as telas do ADM.
    /// </summary>
    [HttpPost("ensure-current-month")]
    public async Task<ActionResult<EnsureInvoicesResultDto>> EnsureCurrentMonth()
    {
        var result = await _invoiceService.EnsureCurrentMonthAsync();
        return Ok(result);
    }

    /// <summary>Registra o pagamento de uma mensalidade da plataforma.</summary>
    [HttpPost("{id:guid}/payment")]
    public async Task<ActionResult<ClientInvoiceDto>> RegisterPayment(
        Guid id, [FromBody] RegisterClientInvoicePaymentRequest request)
    {
        try
        {
            return Ok(await _invoiceService.RegisterPaymentAsync(id, request));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Desfaz o pagamento registrado de uma mensalidade da plataforma.</summary>
    [HttpDelete("{id:guid}/payment")]
    public async Task<ActionResult<ClientInvoiceDto>> UndoPayment(Guid id)
    {
        try
        {
            return Ok(await _invoiceService.UndoPaymentAsync(id));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
