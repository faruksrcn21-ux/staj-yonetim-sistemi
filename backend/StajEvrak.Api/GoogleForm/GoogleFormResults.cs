using StajEvrak.Api.Models;

namespace StajEvrak.Api.GoogleForm;

// Form okuma ve doğrulama sonuçları.
public enum GoogleFormFetchStatus
{
    Success,
    InvalidUrl,
    Unreachable,
    LoginRequired,
    Closed,
}

public sealed record GoogleFormFetchResult
{
    public GoogleFormFetchStatus Status { get; }
    public GoogleFormDefinition? Form { get; }
    public string? Message { get; }

    public bool IsSuccess => Status == GoogleFormFetchStatus.Success && Form is not null;

    private GoogleFormFetchResult(GoogleFormFetchStatus status, GoogleFormDefinition? form = null, string? message = null)
    {
        Status = status;
        Form = form;
        Message = message;
    }

    public static GoogleFormFetchResult Success(GoogleFormDefinition form) =>
        new(GoogleFormFetchStatus.Success, form);

    public static GoogleFormFetchResult Fail(GoogleFormFetchStatus status, string message) =>
        new(status, message: message);
}

// Bir Google Form sorusuna eşleştirilmiş cevabı temsil eder.
public sealed record MatchedFormAnswer(
    string EntryKey,
    string QuestionTitle,
    GoogleFormQuestionType QuestionType,
    string FieldName,
    string Value);

// Form gönderim sonucu.
public sealed record GoogleFormSubmitResult
{
    public bool IsSuccess { get; }
    public string? ErrorMessage { get; }

    private GoogleFormSubmitResult(bool isSuccess, string? errorMessage = null)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
    }

    public static GoogleFormSubmitResult Success() => new(true);
    public static GoogleFormSubmitResult Fail(string errorMessage) => new(false, errorMessage);
}

// Öğrenci URL kaydetme ve admin tekrar gönderme işlemlerinin HTTP durum karşılıkları.
public enum GoogleFormOperationStatus
{
    Success,    // 200
    BadRequest, // 400
    NotFound,   // 404
    Conflict,   // 409
}

public sealed record GoogleFormUrlOperationResult
{
    public GoogleFormOperationStatus Status { get; }
    public string? Url { get; }
    public string? Message { get; }

    private GoogleFormUrlOperationResult(GoogleFormOperationStatus status, string? url = null, string? message = null)
    {
        Status = status;
        Url = url;
        Message = message;
    }

    public static GoogleFormUrlOperationResult Success(string? url) =>
        new(GoogleFormOperationStatus.Success, url: url);

    public static GoogleFormUrlOperationResult BadRequest(string message) =>
        new(GoogleFormOperationStatus.BadRequest, message: message);

    public static GoogleFormUrlOperationResult NotFound(string message) =>
        new(GoogleFormOperationStatus.NotFound, message: message);
}

public sealed record GoogleFormResendResult
{
    public GoogleFormOperationStatus Status { get; }
    public Document? Document { get; }
    public string? Message { get; }

    private GoogleFormResendResult(GoogleFormOperationStatus status, Document? document = null, string? message = null)
    {
        Status = status;
        Document = document;
        Message = message;
    }

    public static GoogleFormResendResult Success(Document document) =>
        new(GoogleFormOperationStatus.Success, document: document);

    public static GoogleFormResendResult BadRequest(string message) =>
        new(GoogleFormOperationStatus.BadRequest, message: message);

    public static GoogleFormResendResult NotFound(string message) =>
        new(GoogleFormOperationStatus.NotFound, message: message);

    public static GoogleFormResendResult Conflict(string message) =>
        new(GoogleFormOperationStatus.Conflict, message: message);
}
