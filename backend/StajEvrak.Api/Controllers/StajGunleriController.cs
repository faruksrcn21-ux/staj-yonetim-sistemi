using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajEvrak.Api.Comparison;
using StajEvrak.Api.Dtos;
using StajEvrak.Api.Models;
using StajEvrak.Api.StajGunleri;

namespace StajEvrak.Api.Controllers;

public record StajGunuHesaplaRequest(string? Baslangic, string? Bitis, string? Gunler);

public record TatilResponse(string Tarih, string Ad);

// Tatiller: sözleşmedeki gibi "yyyy-MM-dd" listesi; TatilDetaylari aynı günlerin adlarıyla.
public record StajGunuHesaplaResponse(int GunSayisi, IReadOnlyList<string> Tatiller,
    IReadOnlyList<TatilResponse> TatilDetaylari, string? Uyari);

// Elle giriş ekranı, öğrenci günleri ve tarih aralığını seçtikçe staj gününü anlık gösterir (doküman 6.3).
[ApiController]
[Route("api/staj-gunleri")]
[Authorize(Roles = Roles.Student + "," + Roles.Admin)]
public class StajGunleriController : ControllerBase
{
    [HttpPost("hesapla")]
    public IActionResult Hesapla([FromBody] StajGunuHesaplaRequest request)
    {
        if (!DateField.TryParse(request.Baslangic, out var baslangic) || !DateField.TryParse(request.Bitis, out var bitis))
            return BadRequest(new ErrorResponse("Başlangıç ve bitiş tarihi yyyy-MM-dd biçiminde olmalı."));
        if (bitis < baslangic)
            return BadRequest(new ErrorResponse("Staj bitiş tarihi, başlangıç tarihinden sonra olmalı."));
        if (bitis.DayNumber - baslangic.DayNumber > StajGunuHesaplayici.MaxRangeDays)
            return BadRequest(new ErrorResponse("Tarih aralığı bir yıldan uzun olamaz."));
        if (!StajGunuHesaplayici.TryParseDays(request.Gunler, out var gunler, out var error))
            return BadRequest(new ErrorResponse(error!));

        var sonuc = StajGunuHesaplayici.Hesapla(baslangic, bitis, gunler);
        var uyari = sonuc.BilinmeyenYillar.Count > 0
            ? $"{string.Join(", ", sonuc.BilinmeyenYillar)} yılının dini bayram tarihleri sistemde yok; hesap eksik olabilir."
            : null;

        return Ok(new StajGunuHesaplaResponse(
            sonuc.GunSayisi,
            sonuc.Tatiller.Select(t => t.Tarih.ToString("yyyy-MM-dd")).ToList(),
            sonuc.Tatiller.Select(t => new TatilResponse(t.Tarih.ToString("yyyy-MM-dd"), t.Ad)).ToList(),
            uyari));
    }
}
