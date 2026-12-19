
using System.ComponentModel.DataAnnotations;

namespace EnglishLearning.Domain.Entities;

public class ExperimentAdaptationLog
{
    public long Id { get; set; }

    public int ExperimentSessionId { get; set; }

    public ExperimentSession ExperimentSession { get; set; } = null!;

    // Layout thực tế trước khi adaptation.
    [Required]
    public string BeforeLayoutJson { get; set; } = "{}";

    // Layout hệ thống đề xuất áp dụng.
    [Required]
    public string ProposedLayoutJson { get; set; } = "{}";

    // Layout thực tế sau khi xử lý Accept/Reject.
    [Required]
    public string AfterLayoutJson { get; set; } = "{}";

    // B và D yêu cầu người dùng xác nhận.
    public bool ConfirmationRequired { get; set; }

    // true = Accept, false = Reject, null = chưa quyết định.
    public bool? UserAccepted { get; set; }

    // Chỉ true khi thay đổi thực tế đã được áp dụng.
    public bool AdaptationApplied { get; set; }

    // Submit có thực sự di chuyển hay không.
    public bool SubmitMoved { get; set; }

    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}
