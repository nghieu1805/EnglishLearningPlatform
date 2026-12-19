using EnglishLearning.Domain.Entities;
using EnglishLearning.Domain.Enums;

namespace EnglishLearning.Web.Services;

// The same assignment phases, quiz scorer and condition policy drive the existing MVC views.
// Requests for each student are serialized by the demo middleware.
public sealed class DemoExperiment(DemoRequest request)
{
    public ExperimentSession Create(string userId, ExperimentMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        var student = request.Require(userId);
        return student.Session ??= new ExperimentSession
        {
            Id = 1, UserId = userId, Mode = mode, Phase = ExperimentPhase.Familiarisation,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    public ExperimentTask? Owned(string userId, Guid token)
        => request.Require(userId).Tasks.SingleOrDefault(task => task.AttemptToken == token);

    public ExperimentTask? Start(string userId, Exercise exercise)
    {
        var student = request.Require(userId);
        var session = student.Session;
        if (session is null) return null;
        if (session.Phase is ExperimentPhase.Adaptation or ExperimentPhase.Completed)
            throw new InvalidOperationException("Phiên hiện tại chưa cho phép bắt đầu bài kiểm tra.");
        var tasks = student.Tasks.Where(task => task.Phase == session.Phase).ToList();
        if (tasks.FirstOrDefault(task => task.CompletedAtUtc is null) is { } unfinished)
        {
            if (unfinished.ExerciseId != exercise.Id)
                throw new InvalidOperationException("Hãy hoàn thành bài đang làm trước khi mở bài khác.");
            return unfinished;
        }
        var completed = tasks.Count(task => task.CompletedAtUtc.HasValue);
        if (completed >= (session.Phase == ExperimentPhase.Familiarisation ? 2 : 1))
            throw new InvalidOperationException("Các tác vụ của giai đoạn này đã hoàn thành.");
        var task = new ExperimentTask
        {
            Id = student.Tasks.Count + 1, ExperimentSessionId = session.Id, ExperimentSession = session,
            ExerciseId = exercise.Id, Exercise = exercise, Phase = session.Phase,
            TaskNumber = completed + 1, AttemptToken = Guid.NewGuid(),
            AdaptationApplied = session.AdaptationApplied,
            SubmitMoved = session.AdaptationApplied && !ExperimentService.IsSubmitFixed(session.Mode),
            StartedAtUtc = DateTime.UtcNow
        };
        student.Tasks.Add(task);
        return task;
    }

    public void Complete(string userId, Guid token, int attemptId)
    {
        var student = request.Require(userId);
        var task = Owned(userId, token) ?? throw new InvalidOperationException("Không tìm thấy tác vụ của tài khoản này.");
        var session = student.Session!;
        if (task.CompletedAtUtc.HasValue)
        {
            if (task.QuizAttemptId != attemptId) throw new InvalidOperationException("Tác vụ đã được liên kết với một kết quả khác.");
            return;
        }
        if (session.Phase != task.Phase || !student.Attempts.Any(attempt => attempt.Id == attemptId
            && attempt.UserId == userId && attempt.ExerciseId == task.ExerciseId))
            throw new InvalidOperationException("Kết quả quiz hoặc giai đoạn không hợp lệ.");
        var now = DateTime.UtcNow;
        task.CompletedAtUtc = now;
        task.QuizAttemptId = attemptId;
        task.DurationMilliseconds = Math.Max(0, (long)(now - task.StartedAtUtc).TotalMilliseconds);
        var elapsed = task.SubmitStartedElapsedMilliseconds - task.AllQuestionsAnsweredElapsedMilliseconds;
        task.TimeToSubmitMilliseconds = elapsed is >= 0 and <= 86_400_000 ? elapsed : null;
        if (task.Phase == ExperimentPhase.Familiarisation
            && student.Tasks.Count(item => item.Phase == task.Phase && item.CompletedAtUtc != null && item.QuizAttemptId != null) >= 2)
        {
            var approval = ExperimentService.RequiresApproval(session.Mode);
            session.Phase = approval ? ExperimentPhase.Adaptation : ExperimentPhase.Measurement;
            session.AdaptationApplied = !approval;
            session.AdaptationAppliedAtUtc = approval ? null : now;
            student.Adaptation = ExperimentService.NewAdaptationLog(session, now);
        }
        else if (task.Phase == ExperimentPhase.Measurement)
        {
            session.Phase = ExperimentPhase.Completed;
            session.CompletedAtUtc = now;
        }
    }

    public void Decide(string userId, bool accepted)
    {
        var student = request.Require(userId);
        var session = student.Session;
        if (session is null || session.Phase != ExperimentPhase.Adaptation || session.AdaptationAccepted != null
            || !ExperimentService.RequiresApproval(session.Mode)) return;
        var log = student.Adaptation ?? throw new InvalidOperationException("Không tìm thấy adaptation log của phiên.");
        ExperimentService.ApplyDecision(session, log, accepted, DateTime.UtcNow);
    }
}
