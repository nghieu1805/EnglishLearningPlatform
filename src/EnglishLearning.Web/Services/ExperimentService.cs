
using System.Security.Cryptography;
using EnglishLearning.Domain.Entities;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnglishLearning.Web.Services;

public class ExperimentService(ApplicationDbContext db, DemoRequest? demo = null, DemoExperiment? demoExperiment = null)
{
    public async Task<ExperimentSession?> GetAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        if (demo?.Student is not null) return demo.Require(userId).Session;

        return await db.ExperimentSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                session => session.UserId == userId,
                cancellationToken);
    }

    public async Task<ExperimentSession> GetOrCreateAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        // Giữ nguyên nhóm và tiến trình nếu đã có phiên.
        var existing = await GetAsync(
            userId,
            cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        ExperimentMode[] modes =
        [
            ExperimentMode.A,
            ExperimentMode.B,
            ExperimentMode.C,
            ExperimentMode.D
        ];

        var mode = modes[
            RandomNumberGenerator.GetInt32(modes.Length)];

        return await CreateSessionAsync(
            userId,
            mode,
            cancellationToken);
    }

    public async Task<ExperimentSession> CreateTestSessionAsync(
        string userId,
        ExperimentMode mode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        if (!Enum.IsDefined(typeof(ExperimentMode), mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        // Không thay đổi nhóm của tài khoản đã có phiên.
        var existing = await GetAsync(
            userId,
            cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        return await CreateSessionAsync(
            userId,
            mode,
            cancellationToken);
    }

    public static bool RequiresApproval(
        ExperimentMode mode)
    {
        return mode is
            ExperimentMode.B or ExperimentMode.D;
    }

    public static bool IsSubmitFixed(
        ExperimentMode mode)
    {
        return mode is
            ExperimentMode.C or ExperimentMode.D;
    }

    public async Task TriggerAdaptationAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var session = await GetAsync(
            userId,
            cancellationToken);

        if (session is null)
        {
            throw new InvalidOperationException(
                "Bạn chưa tạo phiên trải nghiệm.");
        }

        // Chỉ xử lý khi phiên vẫn đang làm quen.
        if (session.Phase != ExperimentPhase.Familiarisation)
        {
            return;
        }
if (demo?.Student is not null)
{
    if (demo.Require(userId).Tasks.Count(task => task.Phase == ExperimentPhase.Familiarisation
        && task.CompletedAtUtc != null && task.QuizAttemptId != null) < 2)
        throw new InvalidOperationException("Cần hoàn thành hai quiz làm quen trước khi adaptation.");
    return; // Normal task completion already performs the transition.
}
var completedCount = await db.ExperimentTasks
    .CountAsync(
        task =>
            task.ExperimentSessionId == session.Id &&
            task.Phase == ExperimentPhase.Familiarisation &&
            task.CompletedAtUtc != null &&
            task.QuizAttemptId != null,
        cancellationToken);

if (completedCount < 2)
{
    throw new InvalidOperationException(
        "Cần hoàn thành hai quiz làm quen trước khi adaptation.");
}

var needsApproval = RequiresApproval(session.Mode);

        var now = DateTime.UtcNow;

        // Chức năng này dành cho kiểm thử trong Development.
        // Không thay thế luồng adaptation chính thức sau hai quiz.
        await db.ExperimentSessions
            .Where(item =>
                item.UserId == userId &&
                item.Phase == ExperimentPhase.Familiarisation)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        item => item.Phase,
                        needsApproval
                            ? ExperimentPhase.Adaptation
                            : ExperimentPhase.Measurement)
                    .SetProperty(
                        item => item.AdaptationApplied,
                        !needsApproval)
                    .SetProperty(
                        item => item.AdaptationAppliedAtUtc,
                        needsApproval
                            ? (DateTime?)null
                            : now),
                cancellationToken);
    }

    public async Task DecideAdaptationAsync(
        string userId,
        bool accepted,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        if (demo?.Student is not null) { demoExperiment!.Decide(userId, accepted); return; }

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        // Chỉ chấp nhận quyết định đầu tiên của phiên B/D
        // đang thực sự chờ người dùng lựa chọn.
        var session = await db.ExperimentSessions
            .SingleOrDefaultAsync(
                item =>
                    item.UserId == userId &&
                    item.Phase == ExperimentPhase.Adaptation &&
                    item.AdaptationAccepted == null &&
                    (item.Mode == ExperimentMode.B ||
                     item.Mode == ExperimentMode.D),
                cancellationToken);

        if (session is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return;
        }

        // Adaptation log phải được tạo khi hai quiz làm quen
        // đã hoàn thành và phiên chuyển sang Adaptation.
        var log = await db.ExperimentAdaptationLogs
            .SingleOrDefaultAsync(
                item => item.ExperimentSessionId == session.Id,
                cancellationToken);

        if (log is null)
        {
            throw new InvalidOperationException(
                "Không tìm thấy adaptation log của phiên.");
        }

        var now = DateTime.UtcNow;
        ApplyDecision(session, log, accepted, now);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<ExperimentSession> CreateSessionAsync(
        string userId,
        ExperimentMode mode,
        CancellationToken cancellationToken)
    {
        if (demo?.Student is not null) return demoExperiment!.Create(userId, mode);

        var userExists = await db.Users.AnyAsync(
            user => user.Id == userId,
            cancellationToken);

        if (!userExists)
        {
            throw new InvalidOperationException(
                "Không tìm thấy tài khoản người dùng.");
        }

        var session = new ExperimentSession
        {
            UserId = userId,
            Mode = mode,
            Phase = ExperimentPhase.Familiarisation,
            AdaptationApplied = false,
            AdaptationAccepted = null,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.ExperimentSessions.Add(session);

        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return session;
        }
        catch (DbUpdateException)
        {
            // Hai yêu cầu đồng thời có thể cùng tạo phiên.
            db.Entry(session).State = EntityState.Detached;

            var concurrentSession = await GetAsync(
                userId,
                cancellationToken);

            if (concurrentSession is not null)
            {
                return concurrentSession;
            }

            // Giữ nguyên lỗi nếu không có phiên được tạo đồng thời.
            throw;
        }
    }
    internal static void ApplyDecision(ExperimentSession session, ExperimentAdaptationLog log, bool accepted, DateTime now)
    {
        var submitFixed = IsSubmitFixed(session.Mode);

        // Accept: sử dụng layout được đề xuất.
        // Reject: giữ layout ban đầu.
        var afterLayout = accepted
            ? log.ProposedLayoutJson
            : log.BeforeLayoutJson;

        // Cập nhật trạng thái phiên.
        session.AdaptationAccepted = accepted;
        session.AdaptationApplied = accepted;
        session.AdaptationAppliedAtUtc =
            accepted ? now : null;
        session.Phase = ExperimentPhase.Measurement;

        // Cập nhật adaptation log của chính phiên này.
        log.UserAccepted = accepted;
        log.AdaptationApplied = accepted;
        log.SubmitMoved = accepted && !submitFixed;
        log.AfterLayoutJson = afterLayout;
        log.RecordedAtUtc = now;

    }

    internal static ExperimentAdaptationLog NewAdaptationLog(ExperimentSession session, DateTime now)
    {
        var approval = RequiresApproval(session.Mode);
        var fixedSubmit = IsSubmitFixed(session.Mode);
        var before = System.Text.Json.JsonSerializer.Serialize(new { menuOrder = new[] { "Home", "Dictionary", "Dashboard", "Experiment" }, submitPosition = "bottom" });
        var proposed = System.Text.Json.JsonSerializer.Serialize(new { menuOrder = new[] { "Experiment", "Dashboard", "Home", "Dictionary" }, submitPosition = fixedSubmit ? "bottom" : "top" });
        return new ExperimentAdaptationLog
        {
            ExperimentSessionId = session.Id, BeforeLayoutJson = before, ProposedLayoutJson = proposed,
            AfterLayoutJson = approval ? before : proposed, ConfirmationRequired = approval,
            AdaptationApplied = !approval, SubmitMoved = !approval && !fixedSubmit, RecordedAtUtc = now
        };
    }

}
