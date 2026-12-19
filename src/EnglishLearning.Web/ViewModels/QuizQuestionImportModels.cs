using Microsoft.AspNetCore.Http;

namespace EnglishLearning.Web.ViewModels;

public class QuizQuestionImportUploadViewModel
{
    public int ExerciseId { get; set; }

    public IFormFile? File { get; set; }

    public string Mode { get; set; } = "preview";
}

public class QuizQuestionImportRow
{
    public int RowNumber { get; set; }

    public string Prompt { get; set; } = string.Empty;

    public List<string> Answers { get; set; } = [];

    public int CorrectAnswer { get; set; }

    public List<string> Errors { get; set; } = [];

    public bool IsValid => Errors.Count == 0;
}

public class QuizQuestionImportViewModel
{
    public int ExerciseId { get; set; }

    public string ExerciseTitle { get; set; } = string.Empty;

    public IFormFile? File { get; set; }

    public int TotalRows { get; set; }

    public int ValidRows { get; set; }

    public int ErrorRows { get; set; }

    public int ImportedRows { get; set; }

    public bool WasImported { get; set; }

    public string FileName { get; set; } = string.Empty;

    public List<QuizQuestionImportRow> Rows { get; set; } = [];
}
