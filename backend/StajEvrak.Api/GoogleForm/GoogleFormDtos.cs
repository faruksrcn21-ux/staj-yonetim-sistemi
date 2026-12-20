namespace StajEvrak.Api.GoogleForm;

// PUT /api/students/me/google-form isteğinin gövdesi.
public class GoogleFormUrlRequest
{
    public string? Url { get; set; }
}

// GET ve PUT /api/students/me/google-form yanıt gövdesi.
public sealed record GoogleFormUrlResponse(string? Url);
