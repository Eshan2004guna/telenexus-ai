namespace TeleNexus.Application.Incidents;

public enum IncidentManagementErrorKind
{
    InvalidRequest,
    NotFound,
    Conflict,
    Forbidden
}

public sealed class IncidentManagementException :
    Exception
{
    public IncidentManagementException(
        IncidentManagementErrorKind kind,
        string message)
        : base(message)
    {
        Kind = kind;
    }

    public IncidentManagementErrorKind Kind { get; }
}
