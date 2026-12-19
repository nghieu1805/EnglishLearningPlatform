using System.ComponentModel.DataAnnotations;

namespace EnglishLearning.Web.ViewModels;

public class ExperimentSurveyViewModel
{
    [Required(ErrorMessage = "Vui lòng trả lời MC1.")]
    [Range(1, 3, ErrorMessage = "Lựa chọn MC1 không hợp lệ.")]
    public int? Mc1Answer { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời MC2.")]
    [Range(1, 3, ErrorMessage = "Lựa chọn MC2 không hợp lệ.")]
    public int? Mc2Answer { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q1.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q1Rating { get; set; }

    // Legacy storage field retained for existing survey records.
    public int? PredictabilityRating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q2.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q2Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q3.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q3Rating { get; set; }

    // Legacy storage field retained for existing survey records.
    public int? SubmitFindabilityRating { get; set; }

    // Legacy storage field retained for existing survey records.
    public int? LayoutSatisfactionRating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q4.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q4Rating { get; set; }

    // Legacy storage field retained for existing survey records.
    public int? OverallSatisfactionRating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q5.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q5Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q6.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q6Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q7.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q7Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q8.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q8Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q9.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q9Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q10.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q10Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q11.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q11Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q12.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q12Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q13.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q13Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q14.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q14Rating { get; set; }

    [Required(ErrorMessage = "Vui lòng trả lời Q15.")]
    [Range(1, 5, ErrorMessage = "Điểm phải từ 1 đến 5.")]
    public int? Q15Rating { get; set; }

    [StringLength(
        2000,
        ErrorMessage = "Góp ý không được vượt quá 2.000 ký tự.")]
    [Display(Name = "Góp ý thêm (không bắt buộc)")]
    public string? Comment { get; set; }
}
