using System.ComponentModel.DataAnnotations;

namespace ClinicHub.Api.Common.Messaging;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    /// <summary>Run the background dispatcher in this process (disable to run it elsewhere, or in tests).</summary>
    public bool Enabled { get; set; } = true;

    [Range(1, 3600)]
    public int PollIntervalSeconds { get; set; } = 5;

    [Range(1, 500)]
    public int BatchSize { get; set; } = 20;

    /// <summary>After this many failed attempts a message is parked (left unprocessed with its last error).</summary>
    [Range(1, 50)]
    public int MaxAttempts { get; set; } = 5;

    /// <summary>How long a claimed message is invisible to other dispatcher instances.</summary>
    [Range(5, 3600)]
    public int LeaseSeconds { get; set; } = 60;

    /// <summary>Exponential backoff base: retry after base * 2^(attempt-1), capped at one hour.</summary>
    [Range(1, 3600)]
    public int RetryBaseDelaySeconds { get; set; } = 10;
}
