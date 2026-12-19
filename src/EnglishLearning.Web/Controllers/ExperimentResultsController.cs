
using System.Globalization;
using System.Text;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnglishLearning.Web.Controllers;

[Authorize(Roles = "Admin")]
[ResponseCache(
    Duration = 0,
    Location = ResponseCacheLocation.None,
    NoStore = true)]
public class ExperimentResultsController(
    ExperimentResultService resultService,
    ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        ExperimentMode? mode,
        CancellationToken cancellationToken,
        string range = "All")
    {
        if (!IsValidMode(mode))
        {
            return BadRequest("Cấu hình trải nghiệm không hợp lệ.");
        }

        if (!TryParseRange(range, out var minId, out var maxId)) return BadRequest("Phạm vi phiên không hợp lệ.");
        var results = await resultService.GetAsync(mode, minId, maxId, cancellationToken);

        ViewData["SelectedMode"] = mode?.ToString();
        ViewData["SelectedRange"] = range;

        return View(results);
    }

    // CSV tổng hợp: một dòng cho mỗi session.
    [HttpGet]
    public async Task<IActionResult> ExportCsv(
        ExperimentMode? mode,
        CancellationToken cancellationToken,
        string range = "All")
    {
        if (!IsValidMode(mode))
        {
            return BadRequest("Cấu hình trải nghiệm không hợp lệ.");
        }

        if (!TryParseRange(range, out var minId, out var maxId)) return BadRequest("Phạm vi phiên không hợp lệ.");
        var results = await resultService.GetAsync(mode, minId, maxId, cancellationToken);

        var csv = new StringBuilder();

        AppendRow(
            csv,
            "ParticipantCode",
            "DisplayName",
            "Email",
            "SessionId",
            "AssignedMode",
            "CriticalFunctionStability",
            "ApprovalRequired",
            "Phase",
            "AdaptationApplied",
            "AdaptationAccepted",
            "SessionCreatedAtUtc",
            "SessionCompletedAtUtc",
            "MeasurementTaskId",
            "ExerciseId",
            "SubmitMoved",
            "TaskStartedAtUtc",
            "TaskCompletedAtUtc",
            "MeasurementCompleted",
            "DurationMilliseconds",
            "TimeToSubmitMilliseconds",
            "OldSubmitLocationClickCount",
            "IncompleteSubmitCount",
            "MC1",
            "MC2",
            "Q1",
            "Q2",
            "Q3",
            "Q4",
            "Q5",
            "Q6",
            "Q7",
            "Q8",
            "Q9",
            "Q10",
            "Q11",
            "Q12",
            "Q13",
            "Q14",
            "Q15",
            "PredictabilityMean",
            "StabilityMean",
            "ControlMean",
            "UsabilityMean",
            "SatisfactionMean",
            "Legacy_PredictabilityRating",
            "Legacy_SubmitFindabilityRating",
            "Legacy_LayoutSatisfactionRating",
            "Legacy_OverallSatisfactionRating",
            "Comment",
            "SurveySubmittedAtUtc",
            "SurveySubmitted");

        foreach (var item in results)
        {
            AppendRow(
                csv,
                item.ParticipantCode,
                item.DisplayName,
                item.Email,
                item.SessionId,
                item.Mode.ToString(),
                item.StabilityText,
                item.RequiresApproval,
                item.Phase.ToString(),
                item.AdaptationApplied,
                item.AdaptationAccepted,
                item.CreatedAtUtc,
                item.CompletedAtUtc,
                item.MeasurementTaskId,
                item.ExerciseId,
                item.SubmitMoved,
                item.TaskStartedAtUtc,
                item.TaskCompletedAtUtc,
                item.MeasurementCompleted,
                item.DurationMilliseconds,
                item.TimeToSubmitMilliseconds,
                item.OldSubmitLocationClickCount,
                item.IncompleteSubmitCount,
                item.Mc1Answer,
                item.Mc2Answer,
                item.Q1Rating,
                item.Q2Rating,
                item.Q3Rating,
                item.Q4Rating,
                item.Q5Rating,
                item.Q6Rating,
                item.Q7Rating,
                item.Q8Rating,
                item.Q9Rating,
                item.Q10Rating,
                item.Q11Rating,
                item.Q12Rating,
                item.Q13Rating,
                item.Q14Rating,
                item.Q15Rating,
                item.PredictabilityMean,
                item.StabilityMean,
                item.ControlMean,
                item.UsabilityMean,
                item.SatisfactionMean,
                item.PredictabilityRating,
                item.SubmitFindabilityRating,
                item.LayoutSatisfactionRating,
                item.OverallSatisfactionRating,
                item.Comment,
                item.SurveySubmittedAtUtc,
                item.SurveySubmitted);
        }

        return CreateCsvFile(
            csv,
            $"experiment-results-{mode?.ToString() ?? "All"}");
    }

    [HttpGet]
    public async Task<IActionResult> ExportReadableSurveyCsv(
        ExperimentMode? mode,
        CancellationToken cancellationToken,
        string range = "All")
    {
        if (!IsValidMode(mode)) return BadRequest("Cấu hình trải nghiệm không hợp lệ.");
        if (!TryParseRange(range, out var minId, out var maxId)) return BadRequest("Phạm vi phiên không hợp lệ.");
        var results = await resultService.GetAsync(mode, minId, maxId, cancellationToken);
        var csv = new StringBuilder();
        var header = new List<object?> { "ParticipantCode", "DisplayName", "Email", "SessionId", "AssignedGroup", "MC1_Question", "MC1_Score", "MC1_Answer", "MC2_Question", "MC2_Score", "MC2_Answer" };
        for (var q = 1; q <= 15; q++) { header.Add($"Q{q}_Question"); header.Add($"Q{q}_Score"); header.Add($"Q{q}_Answer"); }
        header.Add("SurveySubmittedAtUtc");
        AppendRow(csv, header.ToArray());
        foreach (var item in results)
        {
            var row = new List<object?> { item.ParticipantCode, item.DisplayName, item.Email, item.SessionId, item.Mode.ToString(), "Vị trí nút Submit có thay đổi không?", item.Mc1Answer, Mc1Text(item.Mc1Answer), "Hệ thống có yêu cầu xác nhận trước khi thay đổi giao diện không?", item.Mc2Answer, Mc2Text(item.Mc2Answer) };
            for (var q = 1; q <= 15; q++)
            {
                var score = (int?)typeof(EnglishLearning.Web.ViewModels.ExperimentResultViewModel).GetProperty($"Q{q}Rating")!.GetValue(item);
                row.Add(SurveyQuestionText[q - 1]); row.Add(score); row.Add(LikertText(score));
            }
            row.Add(item.SurveySubmittedAtUtc);
            AppendRow(csv, row.ToArray());
        }
        return CreateCsvFile(csv, $"readable-survey-{mode?.ToString() ?? "All"}-{range}");
    }

    private static readonly string[] SurveyQuestionText =
    {
        "Tôi có thể dự đoán vị trí các chức năng cần sử dụng trong bài quiz đo lường.",
        "Tôi dễ dàng xác định vị trí cần thao tác tiếp theo trên giao diện.",
        "Cách bố trí các chức năng trong bài quiz đo lường đúng như tôi dự đoán sau các lượt làm quen.",
        "Vị trí nút Nộp bài trong bài quiz đo lường đúng như tôi mong đợi từ các lượt quiz làm quen.",
        "Tôi có thể dễ dàng tìm thấy nút Nộp bài khi hoàn thành các câu hỏi.",
        "Tôi nhận thấy vị trí nút Nộp bài được duy trì ổn định giữa các lượt quiz.",
        "Tôi nhận biết được khi hệ thống thay đổi cách bố trí giao diện.",
        "Tôi cảm thấy có quyền kiểm soát đối với những thay đổi về bố cục giao diện.",
        "Tôi cảm thấy thoải mái với cách hệ thống thực hiện những thay đổi giao diện.",
        "Tôi có thể dễ dàng di chuyển đến đúng phần cần sử dụng trong bài quiz đo lường.",
        "Tôi có thể thực hiện các thao tác mà không bị nhầm lẫn giữa các nút hoặc mục trên giao diện.",
        "Tôi tự tin rằng mình đã thực hiện đúng thao tác nộp bài.",
        "Tôi cảm thấy quá trình thực hiện bài quiz đo lường trên giao diện này diễn ra thuận lợi.",
        "Tôi hài lòng với trải nghiệm sử dụng giao diện trong phiên thử nghiệm.",
        "Tôi muốn tiếp tục sử dụng cách bố trí giao diện này cho những bài quiz tương tự."
    };

    private static string? Mc1Text(int? value) => value switch { 1 => "Có thay đổi", 2 => "Không thay đổi", 3 => "Không chắc chắn", _ => null };
    private static string? Mc2Text(int? value) => value switch { 1 => "Có", 2 => "Không", 3 => "Không nhớ / Không chắc chắn", _ => null };
    private static string? LikertText(int? value) => value switch { 1 => "Hoàn toàn không đồng ý", 2 => "Không đồng ý", 3 => "Trung lập", 4 => "Đồng ý", 5 => "Hoàn toàn đồng ý", _ => null };

    // CSV event-level: một dòng cho mỗi sự kiện.
    [HttpGet]
    public async Task<IActionResult> ExportEventsCsv(
        ExperimentMode? mode,
        CancellationToken cancellationToken)
    {
        if (!IsValidMode(mode))
        {
            return BadRequest("Cấu hình trải nghiệm không hợp lệ.");
        }

        var query = db.ExperimentEvents
            .AsNoTracking()
            .AsQueryable();

        if (mode.HasValue)
        {
            query = query.Where(
                item =>
                    item.ExperimentTask.ExperimentSession.Mode
                    == mode.Value);
        }

        var events = await query
            .OrderBy(
                item => item.ExperimentTask.ExperimentSessionId)
            .ThenBy(item => item.OccurredAtUtc)
            .ThenBy(item => item.Id)
            .Select(item => new
            {
                item.EventId,
                SessionId =
                    item.ExperimentTask.ExperimentSessionId,
                AssignedMode =
                    item.ExperimentTask.ExperimentSession.Mode,
                item.ExperimentTaskId,
                item.EventType,
                item.OccurredAtUtc,
                item.ClientElapsedMilliseconds,
                item.LayoutState
            })
            .ToListAsync(cancellationToken);

        var csv = new StringBuilder();

        AppendRow(
            csv,
            "EventId",
            "ParticipantCode",
            "SessionId",
            "AssignedMode",
            "ExperimentTaskId",
            "EventType",
            "OccurredAtUtc",
            "ClientElapsedMilliseconds",
            "LayoutState");

        foreach (var item in events)
        {
            AppendRow(
                csv,
                item.EventId,
                $"P{item.SessionId:D4}",
                item.SessionId,
                item.AssignedMode.ToString(),
                item.ExperimentTaskId,
                item.EventType,
                item.OccurredAtUtc,
                item.ClientElapsedMilliseconds,
                item.LayoutState);
        }

        return CreateCsvFile(
            csv,
            $"experiment-events-{mode?.ToString() ?? "All"}");
    }

    // CSV adaptation: một dòng cho mỗi adaptation log.
    [HttpGet]
    public async Task<IActionResult> ExportAdaptationCsv(
        ExperimentMode? mode,
        CancellationToken cancellationToken)
    {
        if (!IsValidMode(mode))
        {
            return BadRequest("Cấu hình trải nghiệm không hợp lệ.");
        }

        var query =
            from log in db.ExperimentAdaptationLogs.AsNoTracking()
            join session in db.ExperimentSessions.AsNoTracking()
                on log.ExperimentSessionId equals session.Id
            select new
            {
                LogId = log.Id,
                SessionId = session.Id,
                session.Mode,
                session.Phase,
                SessionApplied = session.AdaptationApplied,
                session.AdaptationAccepted,
                log.ConfirmationRequired,
                log.UserAccepted,
                LogApplied = log.AdaptationApplied,
                log.SubmitMoved,
                log.BeforeLayoutJson,
                log.ProposedLayoutJson,
                log.AfterLayoutJson,
                log.RecordedAtUtc
            };

        if (mode.HasValue)
        {
            query = query.Where(
                item => item.Mode == mode.Value);
        }

        var logs = await query
            .OrderBy(item => item.SessionId)
            .ToListAsync(cancellationToken);

        var csv = new StringBuilder();

        AppendRow(
            csv,
            "AdaptationLogId",
            "ParticipantCode",
            "SessionId",
            "AssignedMode",
            "SessionPhase",
            "SessionAdaptationApplied",
            "AdaptationAccepted",
            "ConfirmationRequired",
            "UserAccepted",
            "LogAdaptationApplied",
            "SubmitMoved",
            "BeforeLayoutJson",
            "ProposedLayoutJson",
            "AfterLayoutJson",
            "RecordedAtUtc");

        foreach (var item in logs)
        {
            AppendRow(
                csv,
                item.LogId,
                $"P{item.SessionId:D4}",
                item.SessionId,
                item.Mode.ToString(),
                item.Phase.ToString(),
                item.SessionApplied,
                item.AdaptationAccepted,
                item.ConfirmationRequired,
                item.UserAccepted,
                item.LogApplied,
                item.SubmitMoved,
                item.BeforeLayoutJson,
                item.ProposedLayoutJson,
                item.AfterLayoutJson,
                item.RecordedAtUtc);
        }

        return CreateCsvFile(
            csv,
            $"experiment-adaptation-{mode?.ToString() ?? "All"}");
    }

    private bool IsValidMode(ExperimentMode? mode)
    {
        return ModelState.IsValid &&
            (!mode.HasValue ||
             Enum.IsDefined(typeof(ExperimentMode), mode.Value));
    }

    private static bool TryParseRange(string range, out int? minId, out int? maxId)
    {
        minId = null; maxId = null;
        switch (range)
        {
            case "All": return true;
            case "Legacy": maxId = 41; return true;
            case "Recent": minId = 42; return true;
            default: return false;
        }
    }

    private FileContentResult CreateCsvFile(
        StringBuilder csv,
        string namePrefix)
    {
        // UTF-8 BOM giúp Excel nhận diện tiếng Việt.
        var encoding = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: true);

        byte[] preamble = encoding.GetPreamble();
        byte[] content = encoding.GetBytes(csv.ToString());
        byte[] bytes = new byte[preamble.Length + content.Length];

        Buffer.BlockCopy(
            preamble, 0, bytes, 0, preamble.Length);

        Buffer.BlockCopy(
            content, 0, bytes, preamble.Length, content.Length);

        string fileName =
            $"{namePrefix}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";

        return File(
            bytes,
            "text/csv; charset=utf-8",
            fileName);
    }

    private static void AppendRow(
        StringBuilder csv,
        params object?[] values)
    {
        csv.Append(
            string.Join(",", values.Select(ToCsvCell)));

        csv.Append("\r\n");
    }

    private static string ToCsvCell(object? value)
    {
        string text = value switch
        {
            null => string.Empty,

            bool flag => flag ? "true" : "false",

            DateTime date => date.ToString(
                "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'",
                CultureInfo.InvariantCulture),

            IFormattable number => number.ToString(
                null,
                CultureInfo.InvariantCulture) ?? string.Empty,

            _ => value.ToString() ?? string.Empty
        };

        // Ngăn nội dung văn bản được Excel hiểu thành công thức.
        if (value is string)
        {
            string trimmed = text.TrimStart();

            if (trimmed.Length > 0 &&
                "=+-@".Contains(trimmed[0]))
            {
                text = "'" + text;
            }
        }

        // Bao mọi ô trong dấu ngoặc kép và escape dấu kép.
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
