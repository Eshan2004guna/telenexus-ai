using TeleNexus.Application.Incidents;
using TeleNexus.Application.NetworkMonitoring;

namespace TeleNexus.Application.Forecasting;

/// <summary>Binary logistic regression, trained from scratch with a chronological holdout.</summary>
public sealed class ForecastEngine(IncidentManagementOptions thresholds, NetworkMonitoringOptions monitoring)
{
    public const int HorizonMinutes = 60;
    public const int MaxSamplesPerSite = 500;
    public const int MaxSites = 100;
    private static readonly string[] FeatureNames = [
        "Latency", "Packet loss", "Utilization", "Availability deficit",
        "Latency change (10 min)", "Packet loss change (10 min)",
        "Utilization change (10 min)", "Availability deficit change (10 min)"
    ];
    private sealed record Example(TowerTelemetryDto Current, DateTime TargetTime,
        double[] Features, bool Label, bool Persistent);
    private sealed record Model(double[] Mean, double[] Scale, double[] Weights, double Bias)
    {
        public double[] Standardize(double[] features) =>
            features.Select((v, i) => Math.Clamp((v - Mean[i]) / Scale[i], -6, 6)).ToArray();
        public double Predict(double[] features)
        {
            var z = Standardize(features);
            return Sigmoid(Bias + z.Select((v, i) => v * Weights[i]).Sum());
        }
    }

    public ForecastReport Run(IEnumerable<TowerTelemetryDto> samples, string source,
        DateTime now, CancellationToken cancellationToken = default)
    {
        // Never train or score real network records with a simulation-trained model.
        var sites = samples.Where(s => s.IsSimulated && Valid(s) && s.TimestampUtc <= now &&
                s.TimestampUtc >= now.AddHours(-24))
            .GroupBy(s => s.TowerId).OrderBy(g => g.Key).Take(MaxSites)
            .Select(g => g.OrderByDescending(s => s.TimestampUtc).DistinctBy(s => s.TimestampUtc)
                .Take(MaxSamplesPerSite).OrderBy(s => s.TimestampUtc).ToArray()).ToArray();
        var rows = new List<Example>();
        foreach (var site in sites)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var nextOrigin = DateTime.MinValue;
            int past = -1, future = 0;
            for (var i = 0; i < site.Length; i++)
            {
                var s = site[i];
                if (s.TimestampUtc < nextOrigin) continue;
                while (past + 1 < i && site[past + 1].TimestampUtc <= s.TimestampUtc.AddMinutes(-10))
                    past++;
                if (past < 0 || site[past].TimestampUtc < s.TimestampUtc.AddMinutes(-15)) continue;
                var target = s.TimestampUtc.AddMinutes(HorizonMinutes);
                while (future < site.Length && site[future].TimestampUtc < target) future++;
                if (future == site.Length || site[future].TimestampUtc > target.AddMinutes(5)) continue;
                rows.Add(new(s, site[future].TimestampUtc, Features(s, site[past]),
                    HighRisk(site[future]), HighRisk(s)));
                nextOrigin = s.TimestampUtc.AddMinutes(5);
            }
        }

        var origins = rows.Select(r => r.Current.TimestampUtc).Distinct().OrderBy(t => t).ToArray();
        var split = origins.Length >= 2 ? origins[(int)((origins.Length - 1) * 0.7)] : (DateTime?)null;
        // Purge examples whose future labels touch or cross the holdout boundary.
        Example[] train = split.HasValue ? rows.Where(r => r.TargetTime < split.Value).ToArray() : [];
        Example[] test = split.HasValue ? rows.Where(r => r.Current.TimestampUtc >= split.Value).ToArray() : [];
        var trainPositive = train.Count(r => r.Label);
        var testPositive = test.Count(r => r.Label);
        int purged = rows.Count - train.Length - test.Length;

        ForecastReport Report(string status, string message, ForecastMetrics? m = null,
            ForecastMetrics? baseline = null, IReadOnlyList<TowerForecast>? forecasts = null)
            => new(source, status, message, now, HorizonMinutes, sites.Length, sites.Sum(s => s.Length),
                train.Length, trainPositive, test.Length, testPositive, purged, split, m, baseline, forecasts ?? []);

        if (train.Length < 30 || test.Length < 10 || trainPositive < 5 ||
            train.Length - trainPositive < 5 || testPositive < 3 || test.Length - testPositive < 3)
            return Report("Collecting",
                "Insufficient separated history or class diversity. Collect several hours of samples with both normal and high-risk target states, or run the isolated scenario benchmark.");

        var model = Fit(train, cancellationToken);
        var actual = test.Select(r => r.Label).ToArray();
        var evaluated = Metrics(actual, test.Select(r => model.Predict(r.Features) >= 0.5));
        var persistence = Metrics(actual, test.Select(r => r.Persistent));

        var forecasts = new List<TowerForecast>();
        foreach (var site in sites)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var latest = site[^1];
            if (now - latest.TimestampUtc > TimeSpan.FromSeconds(Math.Max(300, 3d * monitoring.IntervalSeconds)))
                continue;
            var before = site.LastOrDefault(s => s.TimestampUtc <= latest.TimestampUtc.AddMinutes(-10)
                && s.TimestampUtc >= latest.TimestampUtc.AddMinutes(-15));
            if (before is null) continue;
            var features = Features(latest, before);
            var z = model.Standardize(features);
            var probability = model.Predict(features);
            var drivers = FeatureNames.Select((name, i) => new ForecastDriver(name,
                    Math.Round(z[i] * model.Weights[i], 3)))
                .OrderByDescending(d => Math.Abs(d.Contribution)).Take(3).ToArray();
            forecasts.Add(new(latest.TowerId, latest.TowerCode, latest.TowerName, latest.Region,
                latest.TimestampUtc, latest.TimestampUtc.AddMinutes(HorizonMinutes), HighRisk(latest),
                Math.Round(probability * 100, 2), probability >= 0.5 ? "Elevated" : "Lower", drivers));
        }

        return Report("Ready", "Chronological holdout complete. Scores are uncalibrated model outputs, not outage probabilities.",
            evaluated, persistence, forecasts.OrderByDescending(f => f.Score).ThenBy(f => f.TowerCode).ToArray());
    }

    private bool HighRisk(TowerTelemetryDto sample) =>
        IncidentSeverityEvaluator.Evaluate(sample, thresholds) is "High" or "Critical";

    private static bool Valid(TowerTelemetryDto s) => s.LatencyMs >= 0 && s.LatencyMs <= 10000 &&
        s.PacketLossPercent is >= 0 and <= 100 && s.AvailabilityPercent is >= 0 and <= 100 &&
        s.NetworkUtilizationPercent is >= 0 and <= 100 && s.HealthState != "Unknown";
    private static double[] Features(TowerTelemetryDto s, TowerTelemetryDto prev)
    {
        double[] Values(TowerTelemetryDto t) => [(double)t.LatencyMs, (double)t.PacketLossPercent,
            (double)t.NetworkUtilizationPercent, (double)(100 - t.AvailabilityPercent)];
        var a = Values(s);
        var b = Values(prev);
        return [.. a, .. a.Select((v, i) => v - b[i])];
    }

    private static Model Fit(Example[] train, CancellationToken cancellationToken)
    {
        int n = train.Length, p = FeatureNames.Length;
        var mean = Enumerable.Range(0, p).Select(j => train.Average(r => r.Features[j])).ToArray();
        var scale = Enumerable.Range(0, p).Select(j =>
            Math.Max(1e-6, Math.Sqrt(train.Average(r => Math.Pow(r.Features[j] - mean[j], 2))))).ToArray();
        var weights = new double[p];
        var model = new Model(mean, scale, weights, 0);
        var x = train.Select(r => model.Standardize(r.Features)).ToArray();
        double bias = 0;
        const double rate = 0.15, regularization = 0.01;
        for (var epoch = 0; epoch < 250; epoch++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var grad = new double[p];
            double bg = 0;
            for (var i = 0; i < n; i++)
            {
                var logit = bias;
                for (var j = 0; j < p; j++) logit += weights[j] * x[i][j];
                var error = Sigmoid(logit) - (train[i].Label ? 1 : 0);
                bg += error;
                for (var j = 0; j < p; j++) grad[j] += error * x[i][j];
            }
            bias -= rate * bg / n;
            for (var j = 0; j < p; j++)
                weights[j] -= rate * (grad[j] / n + regularization * weights[j]);
        }
        return new(mean, scale, weights, bias);
    }

    private static double Sigmoid(double z) => 1 / (1 + Math.Exp(-Math.Clamp(z, -40, 40)));
    public static ForecastMetrics Metrics(IEnumerable<bool> actual, IEnumerable<bool> predicted)
    {
        var pairs = actual.Zip(predicted).ToArray();
        int tp = pairs.Count(p => p.First && p.Second), tn = pairs.Count(p => !p.First && !p.Second),
            fp = pairs.Count(p => !p.First && p.Second), fn = pairs.Count(p => p.First && !p.Second);
        double? precision = tp + fp == 0 ? null : (double)tp / (tp + fp);
        double recall = tp + fn == 0 ? 0 : (double)tp / (tp + fn);
        double f1 = 2 * tp + fp + fn == 0 ? 0 : (double)(2 * tp) / (2 * tp + fp + fn);
        return new(tp, tn, fp, fn, pairs.Length == 0 ? 0 : (double)(tp + tn) / pairs.Length, precision, recall, f1);
    }
}
