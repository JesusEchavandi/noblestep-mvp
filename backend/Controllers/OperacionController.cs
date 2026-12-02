using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NobleStep.Application.Operations;
namespace NobleStep.Api.Controllers;
[ApiController, Authorize(Roles = "Administrador")]
[Route("api/admin/operations")]
public sealed class OperacionController(IOperationHealth health) : ControllerBase
{
    [HttpGet("health")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Read(CancellationToken ct) => Ok(await health.ReadAsync(ct));
}
