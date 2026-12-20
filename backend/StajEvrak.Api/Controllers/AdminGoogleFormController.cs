using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajEvrak.Api.Dtos;
using StajEvrak.Api.GoogleForm;
using StajEvrak.Api.Models;

namespace StajEvrak.Api.Controllers;

// İnce admin HTTP katmanı: Tamamlandı belgeleri Google Form'a tekrar gönderir.
[ApiController]
[Route("api/admin/documents")]
[Authorize(Roles = Roles.Admin)]
public class AdminGoogleFormController : ControllerBase
{
    private readonly IGoogleFormSubmitter _submitter;

    public AdminGoogleFormController(IGoogleFormSubmitter submitter) => _submitter = submitter;

    [HttpPost("{id:int}/googleform")]
    public async Task<IActionResult> Resend(int id, CancellationToken cancellationToken)
    {
        var result = await _submitter.ResendAsync(id, cancellationToken);

        return result.Status switch
        {
            GoogleFormOperationStatus.Success => Ok(DocumentResponse.From(result.Document!)),
            GoogleFormOperationStatus.BadRequest => BadRequest(new ErrorResponse(result.Message!)),
            GoogleFormOperationStatus.NotFound => NotFound(new ErrorResponse(result.Message!)),
            GoogleFormOperationStatus.Conflict => Conflict(new ErrorResponse(result.Message!)),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }
}
