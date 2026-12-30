namespace TeleNexus.Application.Forecasting;

public sealed record ForecastMetrics(
    int TruePositive, int TrueNegative, int FalsePositive, int FalseNegative,
    double Accuracy, double? Precision, double Recall, double F1);

public sealed record ForecastDriver(string Feature, double Contribution);
public sealed record TowerForecast(
    Guid TowerId, string TowerCode, string TowerName, string Region,
    DateTime ObservedAtUtc, DateTime ForecastAtUtc, bool CurrentlyHighRisk,
    double Score, string ForecastClass, IReadOnlyList<ForecastDriver> Drivers);

public sealed record ForecastReport(
    string Source, string Status, string Message, DateTime CompletedAtUtc,
    int HorizonMinutes, int Sites, int SampleCount, int TrainingRows, int TrainingPositive,
    int TestRows, int TestPositive, int PurgedRows, DateTime? SplitUtc,
    ForecastMetrics? ModelMetrics, ForecastMetrics? PersistenceMetrics,
    IReadOnlyList<TowerForecast> Forecasts);

public sealed record ForecastWorkspace(
    ForecastReport? Telemetry, ForecastReport? Scenario, bool IsTraining);
