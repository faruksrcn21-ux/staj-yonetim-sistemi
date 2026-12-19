namespace StajEvrak.Api.Validation.Rules;

// Kalıtım: tüm kurallar sorunu aynı biçimde üretir; tekrar eden kod burada bir kez yazılır.
// Soyut sınıf olduğu için otomatik kayıt bunu atlar, sadece somut kurallar çalışır.
public abstract class ValidationRuleBase : IValidationRule
{
    public abstract IEnumerable<ValidationIssue> Validate(ValidationContext context);

    protected static ValidationIssue Error(string code, string group, string field,
                                           string message, string? suggestion = null) =>
        new(code, group, field, IssueSeverity.Error, message, suggestion);

    protected static ValidationIssue Warning(string code, string group, string field,
                                             string message, string? suggestion = null) =>
        new(code, group, field, IssueSeverity.Warning, message, suggestion);
}