namespace SE_Library;

/// <summary>Measured flight evidence; linked requirements are references, not blanket verification claims.</summary>
public enum FlightEvidenceOutcome { Inconclusive, Passed, FailedRequirements, ExecutionError }

public sealed class FlightVerification : SE_Test
{
    public string MissionID { get; set; } = "";
    public string EvidenceKind { get; set; } = "Simulated";
    public FlightPlan PlanSnapshot { get; set; } = new();
    public FlightEvidenceOutcome Outcome { get; set; } = FlightEvidenceOutcome.Inconclusive;
    public string Diagnostic { get; set; } = "";
    public bool PassedNumericChecks { get; set; }
    public string SummaryJson { get; set; } = "";
    public string FlightLogPath { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
