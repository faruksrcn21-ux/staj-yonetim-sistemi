using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using StajEvrak.Api.Dtos;
using StajEvrak.Api.Models;
using StajEvrak.Api.Services;

namespace StajEvrak.Api.Controllers;

/// <summary>
/// PUT /api/documents/{id}/manualdata: elle girilen bilgileri yüklemeden sonra kaydeder.
/// Öğrenci Tamamlandı belgede 403 alır; admin düzenleyebilir.
/// </summary>
[ApiController]
[Route("api/documents")]
public class ManualDataController : ControllerBase
{
    private readonly ManualDataService _manualData;

    public ManualDataController(ManualDataService manualData) => _manualData = manualData;

    private int CurrentUserId => int.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    [Authorize(Roles = Roles.Student + "," + Roles.Admin)]
    [HttpPut("{id:int}/manualdata")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateManualDataRequest request)
    {
        var result = await _manualData.UpdateAsync(id, CurrentUserId, request.ManualFormData);

        // 404 / 403 (başkasının belgesi, Tamamlandı) ortak çeviriciyle verilir.
        if (result.AccessDenied is not null)
            return DocumentResults.ToActionResult(this, result.AccessDenied);

        if (result.InvalidMessage is not null)
            return BadRequest(new ErrorResponse(result.InvalidMessage));

        return Ok(DocumentResponse.From(result.Document!));
    }
}