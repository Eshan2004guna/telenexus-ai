namespace TeleNexus.Application.Copilot;

public sealed record CopilotEvidence(
    string Label, string Value, string Detail, string Source,
    string Route, DateTime? ObservedAtUtc = null);

public sealed record CopilotAnswer(
    string Intent, string Answer, DateTime AnsweredAtUtc,
    IReadOnlyList<CopilotEvidence> Evidence,
    IReadOnlyList<string> FollowUps);
