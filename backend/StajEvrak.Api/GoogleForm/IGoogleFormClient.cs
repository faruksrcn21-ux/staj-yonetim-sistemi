namespace StajEvrak.Api.GoogleForm;

// Soyutlama: Google Form okuma ve yanıt gönderme işlemleri bu arayüz üzerinden yürütülür.
// Çok biçimlilik: testlerde sahte/çevrimdışı istemci ile kolayca değiştirilebilir.
public interface IGoogleFormClient
{
    Task<GoogleFormFetchResult> FetchFormAsync(string url, CancellationToken cancellationToken = default);

    Task<GoogleFormSubmitResult> SubmitAsync(
        GoogleFormDefinition form,
        IReadOnlyList<MatchedFormAnswer> answers,
        CancellationToken cancellationToken = default);
}
