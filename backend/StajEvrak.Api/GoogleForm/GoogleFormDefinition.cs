namespace StajEvrak.Api.GoogleForm;

// Google Forms FB_PUBLIC_LOAD_DATA_ içindeki soru tür kodları.
public enum GoogleFormQuestionType
{
    Unknown = -1,
    ShortAnswer = 0,
    Paragraph = 1,
    MultipleChoice = 2,
    Dropdown = 3,
    Checkboxes = 4,
    LinearScale = 5,
    Grid = 7,
    Date = 9,
    Time = 10,
}

// Google Form içindeki tek bir sorunun değişmez veri modeli (kapsülleme).
public sealed record GoogleFormQuestion(
    string EntryKey,
    string Title,
    GoogleFormQuestionType Type,
    bool IsRequired,
    IReadOnlyList<string> Options)
{
    public bool HasChoices =>
        Type is GoogleFormQuestionType.MultipleChoice
            or GoogleFormQuestionType.Dropdown
            or GoogleFormQuestionType.Checkboxes
        && Options.Count > 0;
}

// Ayrıştırılmış bir Google Form sayfasının değişmez tanımı.
public sealed record GoogleFormDefinition(
    string FormUrl,
    string ResponseUrl,
    string Title,
    IReadOnlyList<GoogleFormQuestion> Questions,
    IReadOnlyDictionary<string, string> HiddenFields);
