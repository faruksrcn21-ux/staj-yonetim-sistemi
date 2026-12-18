namespace StajEvrak.Api.Validation;

// Kayıtlı bütün kuralları sırayla çalıştırır ve sonuçlarını birleştirir.
// Bir kural hata fırlatırsa yükleme bozulmaz: kural atlanır ve uyarı olarak raporlanır.
public class ValidationEngine
{
    private readonly IEnumerable<IValidationRule> _rules;
    private readonly ILogger<ValidationEngine> _logger;

    public ValidationEngine(IEnumerable<IValidationRule> rules, ILogger<ValidationEngine> logger)
    {
        _rules = rules;
        _logger = logger;
    }

    public IReadOnlyList<ValidationIssue> Validate(ValidationContext context)
    {
        var issues = new List<ValidationIssue>();
        foreach (var rule in _rules)
        {
            try
            {
                issues.AddRange(rule.Validate(context));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Rule} kuralı çalışırken hata oluştu.", rule.GetType().Name);
                issues.Add(new ValidationIssue("RULE_FAILED", IssueGroup.Diger, string.Empty,
                    IssueSeverity.Warning, $"{rule.GetType().Name} kontrol edilemedi."));
            }
        }
        return issues;
    }
}
