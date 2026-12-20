using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using StajEvrak.Api.Dtos;
using StajEvrak.Api.GoogleForm;
using StajEvrak.Api.Models;

namespace StajEvrak.Api.Controllers;

// İnce öğrenci HTTP katmanı: yalnızca giriş yapan öğrencinin kendi Google Form adresini yönetir.
[ApiController]
[Route("api/students/me/google-form")]
[Authorize(Roles = Roles.Student)]
public class GoogleFormController : ControllerBase
{
    private readonly GoogleFormUrlService _urls;

    public GoogleFormController(GoogleFormUrlService urls) => _urls = urls;

    private int CurrentUserId => int.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await _urls.GetAsync(CurrentUserId, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        [FromBody] GoogleFormUrlRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await _urls.UpdateAsync(CurrentUserId, request?.Url, cancellationToken);
        return ToActionResult(result);
    }

    private IActionResult ToActionResult(GoogleFormUrlOperationResult result) => result.Status switch
    {
        GoogleFormOperationStatus.Success => Ok(new GoogleFormUrlResponse(result.Url)),
        GoogleFormOperationStatus.BadRequest => BadRequest(new ErrorResponse(result.Message!)),
        GoogleFormOperationStatus.NotFound => NotFound(new ErrorResponse(result.Message!)),
        _ => StatusCode(StatusCodes.Status500InternalServerError),
    };
}
