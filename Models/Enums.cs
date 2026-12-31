namespace SmartWard.Models;

public static class AppRoles
{
    public const string Citizen = "Citizen";
    public const string Officer = "Officer";
    public const string Admin = "Admin";

    public const string StaffPolicies = "Officer,Admin";
}

public enum ComplaintUrgency
{
    Normal = 0,
    Urgent = 1,
    Emergency = 2
}

public static class ComplaintStages
{
    public record StagePreset(int Percent, string Label, string Description);

    public static readonly IReadOnlyList<StagePreset> Presets =
    [
        new(0, "Submitted", "Complaint received and awaiting review"),
        new(25, "Verified / Planned", "Reviewed by officer and scheduled for action"),
        new(50, "Work Started", "Field inspection or resolution work is underway"),
        new(75, "Near Completion", "Most work is done; final checks remaining"),
        new(100, "Completed", "Issue resolved and closed")
    ];

    public static string GetStageLabel(int progressPercent) => progressPercent switch
    {
        <= 0 => "Submitted",
        < 50 => "Verified / Planned",
        < 75 => "Work Started",
        < 100 => "Near Completion",
        _ => "Completed"
    };

    public static string GetBadgeCss(int progressPercent) => progressPercent switch
    {
        <= 0 => "stage-submitted",
        < 50 => "stage-planned",
        < 75 => "stage-started",
        < 100 => "stage-near",
        _ => "stage-completed"
    };

    public static string GetUrgencyCss(ComplaintUrgency urgency) => urgency switch
    {
        ComplaintUrgency.Emergency => "urgency-emergency",
        ComplaintUrgency.Urgent => "urgency-urgent",
        _ => "urgency-normal"
    };
}
