using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VittaNexo.Application.DTOs;
using VittaNexo.Application.Services;

namespace VittaNexo.Api.Controllers;

/// <summary>Painel do ADM: receita, situações, uso do limite de alunos e atrasos dos Clientes.</summary>
[ApiController]
[Route("api/admin/dashboard")]
[Authorize(Roles = "Admin")]
public class AdminDashboardController : ControllerBase
{
    private readonly IAdminDashboardService _dashboardService;

    public AdminDashboardController(IAdminDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    /// <summary>Indicadores e gráficos do período de 6 (padrão) ou 12 meses.</summary>
    [HttpGet]
    public async Task<ActionResult<AdminDashboardDto>> Get([FromQuery] int months = 6)
    {
        if (!DashboardCalculator.IsValidPeriod(months))
            return BadRequest(new { message = "Período inválido. Use 6 ou 12 meses" });

        return Ok(await _dashboardService.GetAsync(months));
    }
}
