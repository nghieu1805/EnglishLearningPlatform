
using System.ComponentModel.DataAnnotations;

namespace EnglishLearning.Domain.Entities;

public class ExperimentEvent
{
    public long Id { get; set; }

    // Mã duy nhất cho mỗi sự kiện, dùng chống ghi trùng.
    public Guid EventId { get; set; } = Guid.NewGuid();

    // Liên kết với tác vụ thực nghiệm.
    public int ExperimentTaskId { get; set; }

    public ExperimentTask ExperimentTask { get; set; } = null!;

    // Ví dụ: wrong_target_click, successful_submit.
    [Required]
    [MaxLength(64)]
    public string EventType { get; set; } = string.Empty;

    // Thời điểm server nhận và ghi nhận sự kiện.
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    // Thời gian elapsed từ trình duyệt, nếu còn hợp lệ.
    public long? ClientElapsedMilliseconds { get; set; }

    // Trạng thái giao diện khi sự kiện xảy ra.
    [MaxLength(100)]
    public string? LayoutState { get; set; }
}
