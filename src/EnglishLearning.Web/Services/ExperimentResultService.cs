using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Infrastructure.Identity;
using EnglishLearning.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace EnglishLearning.Web.Services;

public class ExperimentResultService(ApplicationDbContext db)
{
    public async Task<List<ExperimentResultViewModel>> GetAsync(
        ExperimentMode? mode = null,
        int? minSessionId = null,
        int? maxSessionId = null,
        CancellationToken cancellationToken = default)
    {
        if (mode.HasValue &&
            !Enum.IsDefined(typeof(ExperimentMode), mode.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        var sessions = db.ExperimentSessions
            .AsNoTracking()
            .AsQueryable();

        if (mode.HasValue)
        {
            sessions = sessions.Where(
                session => session.Mode == mode.Value);
        }
        if (minSessionId.HasValue) sessions = sessions.Where(session => session.Id >= minSessionId.Value);
        if (maxSessionId.HasValue) sessions = sessions.Where(session => session.Id <= maxSessionId.Value);

        var measurementTasks = db.ExperimentTasks
            .AsNoTracking()
            .Where(task =>
                task.Phase == ExperimentPhase.Measurement &&
                task.TaskNumber == 1);

        var surveys = db.ExperimentSurveys
            .AsNoTracking();

        var query =
            from session in sessions

            join task in measurementTasks
                on session.Id equals task.ExperimentSessionId
                into taskGroup

            from task in taskGroup.DefaultIfEmpty()

            join survey in surveys
                on session.Id equals survey.ExperimentSessionId
                into surveyGroup

            from survey in surveyGroup.DefaultIfEmpty()

            orderby session.Id descending

            select new ExperimentResultViewModel
            {
                SessionId = session.Id,
                DisplayName = db.Users.Where(user => user.Id == session.UserId).Select(user => user.DisplayName).FirstOrDefault(),
                Email = db.Users.Where(user => user.Id == session.UserId).Select(user => user.Email).FirstOrDefault(),
                Mode = session.Mode,
                Phase = session.Phase,
                AdaptationApplied = session.AdaptationApplied,
                AdaptationAccepted = session.AdaptationAccepted,
                CreatedAtUtc = session.CreatedAtUtc,
                CompletedAtUtc = session.CompletedAtUtc,

                MeasurementTaskId = task == null
                    ? (int?)null
                    : task.Id,

                ExerciseId = task == null
                    ? (int?)null
                    : task.ExerciseId,

                SubmitMoved = task == null
                    ? (bool?)null
                    : task.SubmitMoved,

                TaskStartedAtUtc = task == null
                    ? (DateTime?)null
                    : task.StartedAtUtc,

                TaskCompletedAtUtc = task == null
                    ? (DateTime?)null
                    : task.CompletedAtUtc,

                DurationMilliseconds = task == null
                    ? (long?)null
                    : task.DurationMilliseconds,

                TimeToSubmitMilliseconds = task == null
                    ? (long?)null
                    : task.TimeToSubmitMilliseconds,

                OldSubmitLocationClickCount = task == null
                    ? (int?)null
                    : task.OldSubmitLocationClickCount,

                IncompleteSubmitCount = task == null
                    ? (int?)null
                    : task.IncompleteSubmitCount,

                Mc1Answer = survey == null ? (int?)null : survey.Mc1Answer,
                Mc2Answer = survey == null ? (int?)null : survey.Mc2Answer,

                PredictabilityRating = survey == null
                    ? (int?)null
                    : survey.PredictabilityRating,

                Q1Rating = survey == null ? (int?)null : survey.Q1Rating,

                Q2Rating = survey == null ? (int?)null : survey.Q2Rating,
                Q3Rating = survey == null ? (int?)null : survey.Q3Rating,

                SubmitFindabilityRating = survey == null
                    ? (int?)null
                    : survey.SubmitFindabilityRating,

                LayoutSatisfactionRating = survey == null
                    ? (int?)null
                    : survey.LayoutSatisfactionRating,

                OverallSatisfactionRating = survey == null
                    ? (int?)null
                    : survey.OverallSatisfactionRating,

                Q4Rating = survey == null ? (int?)null : survey.Q4Rating,

                Q5Rating = survey == null ? (int?)null : survey.Q5Rating,
                Q6Rating = survey == null ? (int?)null : survey.Q6Rating,
                Q7Rating = survey == null ? (int?)null : survey.Q7Rating,
                Q8Rating = survey == null ? (int?)null : survey.Q8Rating,
                Q9Rating = survey == null ? (int?)null : survey.Q9Rating,
                Q10Rating = survey == null ? (int?)null : survey.Q10Rating,
                Q11Rating = survey == null ? (int?)null : survey.Q11Rating,
                Q12Rating = survey == null ? (int?)null : survey.Q12Rating,
                Q13Rating = survey == null ? (int?)null : survey.Q13Rating,
                Q14Rating = survey == null ? (int?)null : survey.Q14Rating,
                Q15Rating = survey == null ? (int?)null : survey.Q15Rating,

                Comment = survey == null
                    ? null
                    : survey.Comment,

                SurveySubmittedAtUtc = survey == null
                    ? (DateTime?)null
                    : survey.SubmittedAtUtc
            };

        return await query.ToListAsync(cancellationToken);
    }
}
