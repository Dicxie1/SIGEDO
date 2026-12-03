namespace Asistencia.Documents.Attendance.Models;

/// <summary>Shared title block data used by attendance PDF documents.</summary>
public sealed class AttendancePdfHeaderModel
{
    public string UniversityName { get; init; } = string.Empty;
    public string LogoPath { get; init; } = string.Empty;
    public string ReportTitle { get; init; } = string.Empty;
    public string Campus { get; init; } = string.Empty;
    public string? BadgeText { get; init; }
}

public sealed record AttendanceInfoField(string Label, string Value);

/// <summary>Common course/session information rendered in the same panel.</summary>
public sealed class AttendanceCourseInfoModel
{
    public IReadOnlyList<AttendanceInfoField> Fields { get; init; } = Array.Empty<AttendanceInfoField>();
    public byte[]? QrCodeBytes { get; init; }
}
