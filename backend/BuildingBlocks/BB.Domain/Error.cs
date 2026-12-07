namespace BB.Domain;

/// <summary>Kind of failure, used by the API layer to choose the HTTP status code.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
}

/// <summary>Domain/application error. <paramref name="Field"/> names the input the error belongs to, if any.</summary>
public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.Validation, string? Field = null)
{
    public static Error Validation(string code, string message, string? field = null) => new(code, message, ErrorType.Validation, field);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message, string? field = null) => new(code, message, ErrorType.Conflict, field);
}
