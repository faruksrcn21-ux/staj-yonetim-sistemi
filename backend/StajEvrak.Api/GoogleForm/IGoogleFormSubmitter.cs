using StajEvrak.Api.Models;

namespace StajEvrak.Api.GoogleForm;

// Soyutlama: DocumentService.ApproveAsync ve AdminGoogleFormController bu arayüz üzerinden gönderim yapar.
public interface IGoogleFormSubmitter
{
    // Onay sonrası otomatik gönderim: hata fırlatmaz, belgeyi Tamamlandı durumundan çıkarmaz.
    Task TrySubmitAfterApprovalAsync(Document document, CancellationToken cancellationToken = default);

    // Admin tekrar gönderim isteği (POST /api/admin/documents/{id}/googleform).
    Task<GoogleFormResendResult> ResendAsync(int documentId, CancellationToken cancellationToken = default);
}
