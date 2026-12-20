using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajEvrak.Api.Dtos;
using StajEvrak.Api.Ek17;
using StajEvrak.Api.Models;

namespace StajEvrak.Api.Controllers;

// İnce HTTP katmanı: tüm iş kuralları Ek17Service içinde yürütülür.
[ApiController]
[Route("api/admin/ek17")]
[Authorize(Roles = Roles.Admin)]
public class Ek17Controller : ControllerBase
{
    private readonly Ek17Service _ek17;

    public Ek17Controller(Ek17Service ek17) => _ek17 = ek17;

    [HttpPost]
    public async Task<IActionResult> Generate(
        [FromBody] Ek17GenerateRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await _ek17.GenerateAsync(request?.DocumentIds, cancellationToken);

        return result.Status switch
        {
            Ek17GenerationStatus.Success => File(result.FileBytes!, result.ContentType!, result.FileName!),
            Ek17GenerationStatus.BadRequest => BadRequest(new ErrorResponse(result.Message!)),
            Ek17GenerationStatus.NotFound => NotFound(new ErrorResponse(result.Message!)),
            Ek17GenerationStatus.Conflict => Conflict(new ErrorResponse(result.Message!)),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }
}
