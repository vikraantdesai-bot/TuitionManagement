namespace TuitionManagement.Services;

// Small payloads exchanged with the HTTP API. Kept here so the client and the
// API project cannot drift apart.

/// <summary>Generic single-value envelope, e.g. a new id or a boolean answer.</summary>
public record ValueResponse<T>(T Value);

/// <summary>Envelope for list-of-ids / counts / strings.</summary>
public record IdResponse(int Id);

public record CountResponse(int Count);

/// <summary>Result of GET /api/health.</summary>
public record HealthResponse(bool Success, string Detail);

/// <summary>Field -> message map returned by the validation endpoints.</summary>
public record ValidationResponse(Dictionary<string, string> Errors);
