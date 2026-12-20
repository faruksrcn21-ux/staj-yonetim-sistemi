namespace StajEvrak.Api.Ek17;

// Ek-17 üretim işleminin olası durumları (HTTP karşılıklarıyla uyumlu).
public enum Ek17GenerationStatus
{
    Success,    // 200
    BadRequest, // 400
    NotFound,   // 404
    Conflict,   // 409
}

// İş kuralı sonuçlarını istisna fırlatmak yerine controller'a taşıyan sonuç nesnesi.
public sealed record Ek17GenerationResult
{
    public Ek17GenerationStatus Status { get; }
    public byte[]? FileBytes { get; }
    public string? ContentType { get; }
    public string? FileName { get; }
    public string? Message { get; }

    private Ek17GenerationResult(
        Ek17GenerationStatus status,
        byte[]? fileBytes = null,
        string? contentType = null,
        string? fileName = null,
        string? message = null)
    {
        Status = status;
        FileBytes = fileBytes;
        ContentType = contentType;
        FileName = fileName;
        Message = message;
    }

    public static Ek17GenerationResult Success(byte[] fileBytes, string contentType, string fileName) =>
        new(Ek17GenerationStatus.Success, fileBytes, contentType, fileName);

    public static Ek17GenerationResult BadRequest(string message) =>
        new(Ek17GenerationStatus.BadRequest, message: message);

    public static Ek17GenerationResult NotFound(string message) =>
        new(Ek17GenerationStatus.NotFound, message: message);

    public static Ek17GenerationResult Conflict(string message) =>
        new(Ek17GenerationStatus.Conflict, message: message);
}
