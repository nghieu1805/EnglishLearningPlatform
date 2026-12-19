using System.ComponentModel.DataAnnotations;

namespace EnglishLearning.Domain.Entities;

public class ExperimentSurvey
{
    public int Id { get; set; }

    public int ExperimentSessionId { get; set; }

    public ExperimentSession ExperimentSession { get; set; } = null!;

    [Range(1, 3)]
    public int? Mc1Answer { get; set; }

    [Range(1, 3)]
    public int? Mc2Answer { get; set; }

    [Range(1, 5)]
    public int PredictabilityRating { get; set; }

    [Range(1, 5)]
    public int? Q1Rating { get; set; }

    [Range(1, 5)]
    public int? Q2Rating { get; set; }

    [Range(1, 5)]
    public int? Q3Rating { get; set; }

    [Range(1, 5)]
    public int SubmitFindabilityRating { get; set; }

    [Range(1, 5)]
    public int LayoutSatisfactionRating { get; set; }

    [Range(1, 5)]
    public int OverallSatisfactionRating { get; set; }

    [Range(1, 5)]
    public int? Q4Rating { get; set; }

    [Range(1, 5)]
    public int? Q5Rating { get; set; }

    [Range(1, 5)]
    public int? Q6Rating { get; set; }

    [Range(1, 5)]
    public int? Q7Rating { get; set; }

    [Range(1, 5)]
    public int? Q8Rating { get; set; }

    [Range(1, 5)]
    public int? Q9Rating { get; set; }

    [Range(1, 5)]
    public int? Q10Rating { get; set; }

    [Range(1, 5)]
    public int? Q11Rating { get; set; }

    [Range(1, 5)]
    public int? Q12Rating { get; set; }

    [Range(1, 5)]
    public int? Q13Rating { get; set; }

    [Range(1, 5)]
    public int? Q14Rating { get; set; }

    [Range(1, 5)]
    public int? Q15Rating { get; set; }

    [MaxLength(2000)]
    public string? Comment { get; set; }

    public DateTime SubmittedAtUtc { get; set; }
}
