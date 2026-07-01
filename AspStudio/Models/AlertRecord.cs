namespace AspStudio.Models;

public class AlertRecord
{
    public long Id { get; set; }

    public string AlertKey { get; set; } = string.Empty;

    public string AlertType { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public DateTime StartedAtUtc { get; set; }

    public DateTime TriggeredAtUtc { get; set; }

    public DateTime? RecoveredAtUtc { get; set; }

    public bool IsActive { get; set; }

    public bool IsRead { get; set; }

    public long? DiagnosticSnapshotId { get; set; }

    public DiagnosticSnapshot? DiagnosticSnapshot { get; set; }
}
