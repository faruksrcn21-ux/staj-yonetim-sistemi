namespace StajEvrak.Api.Ek17;

// POST /api/admin/ek17 isteğinin gövdesi.
// Doğrulama Ek17Service içinde ErrorResponse ile yapılır.
public class Ek17GenerateRequest
{
    public List<int>? DocumentIds { get; set; }
}
