using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using EnglishLearning.Domain.Entities;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace EnglishLearning.Web.Services;

public class QuizQuestionImportService(ApplicationDbContext db)
{
    private const long MaxFileSize = 5 * 1024 * 1024;
    private const int MaxRows = 1000;

    public async Task<QuizQuestionImportViewModel> ProcessAsync(
        int exerciseId,
        IFormFile? file,
        bool import,
        CancellationToken cancellationToken = default)
    {
        var result = new QuizQuestionImportViewModel
        {
            ExerciseId = exerciseId,
            File = file
        };

        var exercise = await db.Exercises
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == exerciseId,
                cancellationToken);

        if (exercise is null)
        {
            AddError(result, "Không tìm thấy quiz.");
            return result;
        }

        result.ExerciseTitle = exercise.Title;

        if (file is null || file.Length == 0)
        {
            AddError(result, "Vui lòng chọn file CSV.");
            return result;
        }

        result.FileName = Path.GetFileName(file.FileName);
        if (!string.Equals(Path.GetExtension(file.FileName), ".csv",
                StringComparison.OrdinalIgnoreCase))
        {
            AddError(result, "Chỉ chấp nhận file có định dạng .csv.");
            return result;
        }

        if (file.Length > MaxFileSize)
        {
            AddError(result, "File CSV không được lớn hơn 5 MB.");
            return result;
        }

        await ReadCsvAsync(file, result, cancellationToken);
        if (result.Rows.Count == 0)
        {
            if (result.ErrorRows == 0)
                AddError(result, "File CSV không có dữ liệu.");
            return result;
        }

        ValidateRows(result);
        result.TotalRows = result.Rows.Count;
        result.ValidRows = result.Rows.Count(row => row.IsValid);
        result.ErrorRows = result.Rows.Count(row => !row.IsValid);

        if (!import || result.ErrorRows > 0)
            return result;

        await using var transaction = await db.Database
            .BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var row in result.Rows)
            {
                var question = new Question
                {
                    ExerciseId = exerciseId,
                    Prompt = row.Prompt
                };

                for (int index = 0; index < row.Answers.Count; index++)
                {
                    question.Answers.Add(new Answer
                    {
                        Text = row.Answers[index],
                        IsCorrect = index + 1 == row.CorrectAnswer
                    });
                }

                db.Questions.Add(question);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            result.ImportedRows = result.Rows.Count;
            result.WasImported = true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return result;
    }

    private static async Task ReadCsvAsync(
        IFormFile file,
        QuizQuestionImportViewModel result,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = file.OpenReadStream();
            using var reader = new StreamReader(stream,
                new UTF8Encoding(false, true),
                detectEncodingFromByteOrderMarks: true);
            using var csv = new CsvReader(reader,
                new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    TrimOptions = TrimOptions.Trim,
                    BadDataFound = null,
                    MissingFieldFound = null,
                    HeaderValidated = null,
                    PrepareHeaderForMatch = args => args.Header.Trim()
                });

            if (!await csv.ReadAsync())
            {
                AddError(result, "Không đọc được file CSV.");
                return;
            }

            csv.ReadHeader();
            var headers = csv.HeaderRecord ?? [];
            var headerSet = headers.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!headerSet.Contains("Prompt") ||
                !headerSet.Contains("CorrectAnswer"))
            {
                AddError(result,
                    "File cần có các cột Prompt, Answer1, Answer2 và CorrectAnswer.");
                return;
            }

            var answerHeaders = headers
                .Select(header => header.Trim())
                .Where(header => header.StartsWith("Answer",
                    StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(header.AsSpan("Answer".Length), out _))
                .OrderBy(header => int.Parse(header.AsSpan("Answer".Length),
                    CultureInfo.InvariantCulture))
                .ToList();

            if (answerHeaders.Count < 2 || answerHeaders.Count > 10)
            {
                AddError(result, "CSV cần có từ Answer1 đến Answer10, tối thiểu 2 đáp án.");
                return;
            }

            int expected = 1;
            foreach (var header in answerHeaders)
            {
                int number = int.Parse(header.AsSpan("Answer".Length),
                    CultureInfo.InvariantCulture);
                if (number != expected++)
                {
                    AddError(result, "Các cột đáp án phải liên tục từ Answer1.");
                    return;
                }
            }

            while (await csv.ReadAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var parser = csv.Context.Parser;
                var row = new QuizQuestionImportRow
                {
                    RowNumber = parser?.Row ?? result.Rows.Count + 2,
                    Prompt = csv.GetField("Prompt")?.Trim() ?? string.Empty,
                    Answers = answerHeaders
                        .Select(header => csv.GetField(header)?.Trim() ?? string.Empty)
                        .ToList()
                };

                string correct = csv.GetField("CorrectAnswer")?.Trim() ?? string.Empty;
                int correctAnswer;
                if (!int.TryParse(correct, NumberStyles.None,
                        CultureInfo.InvariantCulture, out correctAnswer))
                    row.Errors.Add("CorrectAnswer phải là số thứ tự đáp án.");
                else
                    row.CorrectAnswer = correctAnswer;

                if (string.IsNullOrWhiteSpace(row.Prompt) &&
                    row.Answers.All(string.IsNullOrWhiteSpace))
                    continue;

                result.Rows.Add(row);
                if (result.Rows.Count > MaxRows)
                {
                    AddError(result, $"Mỗi lần chỉ được import tối đa {MaxRows} câu hỏi.");
                    return;
                }
            }
        }
        catch (DecoderFallbackException)
        {
            AddError(result, "File không phải UTF-8 hợp lệ. Hãy lưu dưới dạng CSV UTF-8.");
        }
        catch (CsvHelperException exception)
        {
            AddError(result, "Không thể đọc CSV: " + exception.Message);
        }
        catch (IOException)
        {
            AddError(result, "Không thể đọc file CSV.");
        }
    }

    private static void ValidateRows(QuizQuestionImportViewModel result)
    {
        foreach (var row in result.Rows)
        {
            if (string.IsNullOrWhiteSpace(row.Prompt))
                row.Errors.Add("Prompt không được để trống.");
            else if (row.Prompt.Length > 1000)
                row.Errors.Add("Prompt không được vượt quá 1000 ký tự.");

            for (int index = 0; index < row.Answers.Count; index++)
            {
                string answer = row.Answers[index];
                if (string.IsNullOrWhiteSpace(answer))
                    continue;
                if (answer.Length > 500)
                    row.Errors.Add($"Answer{index + 1} không được vượt quá 500 ký tự.");
            }

            int answerCount = row.Answers.FindLastIndex(
                answer => !string.IsNullOrWhiteSpace(answer)) + 1;
            if (row.Answers.Take(answerCount)
                .Any(string.IsNullOrWhiteSpace))
                row.Errors.Add("Không được bỏ trống đáp án ở giữa các cột Answer.");

            var nonEmptyAnswers = row.Answers.Take(answerCount).ToList();
            if (nonEmptyAnswers.Count < 2)
                row.Errors.Add("Mỗi câu hỏi cần ít nhất 2 đáp án.");
            if (nonEmptyAnswers.Distinct(StringComparer.OrdinalIgnoreCase).Count() !=
                nonEmptyAnswers.Count)
                row.Errors.Add("Các đáp án trong một câu hỏi không được trùng nhau.");

            if (row.CorrectAnswer < 1 || row.CorrectAnswer > row.Answers.Count ||
                string.IsNullOrWhiteSpace(row.Answers.ElementAtOrDefault(row.CorrectAnswer - 1)))
                row.Errors.Add("CorrectAnswer phải trỏ đến một đáp án đã nhập.");

            row.Answers = nonEmptyAnswers;
        }
    }

    private static void AddError(QuizQuestionImportViewModel result, string message)
    {
        result.Rows.Add(new QuizQuestionImportRow
        {
            RowNumber = 0,
            Errors = [message]
        });
        result.TotalRows = result.Rows.Count;
        result.ErrorRows = result.Rows.Count;
    }
}
