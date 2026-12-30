namespace TeleNexus.Application.Incidents;

public static class IncidentSeverities
{
    public const string Critical = "Critical";

    public const string High = "High";

    public const string Medium = "Medium";

    public const string Low = "Low";

    public static readonly IReadOnlyList<string> Values =
        new[]
        {
            Critical,
            High,
            Medium,
            Low
        };

    public static bool IsValid(string? value)
    {
        return Values.Contains(
            value,
            StringComparer.Ordinal);
    }

    public static int Rank(string severity)
    {
        return severity switch
        {
            Critical => 4,
            High => 3,
            Medium => 2,
            Low => 1,
            _ => 0
        };
    }
}

public static class IncidentStatuses
{
    public const string Open = "Open";

    public const string Acknowledged = "Acknowledged";

    public const string Investigating = "Investigating";

    public const string Resolved = "Resolved";

    public const string Closed = "Closed";

    public static readonly IReadOnlyList<string> Values =
        new[]
        {
            Open,
            Acknowledged,
            Investigating,
            Resolved,
            Closed
        };

    public static bool IsValid(string? value)
    {
        return Values.Contains(
            value,
            StringComparer.Ordinal);
    }

    public static bool CanTransition(
        string current,
        string target)
    {
        return current switch
        {
            Open =>
                target == Acknowledged,

            Acknowledged =>
                target == Investigating,

            Investigating =>
                target == Resolved,

            Resolved =>
                target == Closed,

            _ => false
        };
    }

    public static bool IsTerminal(string status)
    {
        return status is Resolved or Closed;
    }
}

public static class WorkOrderPriorities
{
    public const string Critical = "Critical";

    public const string High = "High";

    public const string Medium = "Medium";

    public const string Low = "Low";

    public static readonly IReadOnlyList<string> Values =
        new[]
        {
            Critical,
            High,
            Medium,
            Low
        };

    public static bool IsValid(string? value)
    {
        return Values.Contains(
            value,
            StringComparer.Ordinal);
    }
}

public static class WorkOrderStatuses
{
    public const string Open = "Open";

    public const string Assigned = "Assigned";

    public const string InProgress = "InProgress";

    public const string Completed = "Completed";

    public const string Closed = "Closed";

    public const string Cancelled = "Cancelled";

    public static readonly IReadOnlyList<string> Values =
        new[]
        {
            Open,
            Assigned,
            InProgress,
            Completed,
            Closed,
            Cancelled
        };

    public static bool IsValid(string? value)
    {
        return Values.Contains(
            value,
            StringComparer.Ordinal);
    }

    public static bool CanTransition(
        string current,
        string target)
    {
        if (target == Cancelled &&
            current is Open or Assigned or InProgress)
        {
            return true;
        }

        return current switch
        {
            Open =>
                target == Assigned,

            Assigned =>
                target == InProgress,

            InProgress =>
                target == Completed,

            Completed =>
                target == Closed,

            _ => false
        };
    }

    public static bool IsTerminal(string status)
    {
        return status is Completed or Closed or Cancelled;
    }
}
