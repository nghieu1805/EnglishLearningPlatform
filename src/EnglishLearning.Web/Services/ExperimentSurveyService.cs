using EnglishLearning.Domain.Entities;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace EnglishLearning.Web.Services;

public class ExperimentSurveyService(ApplicationDbContext db, DemoRequest? demo = null)
{
    public async Task<ExperimentSurvey?> GetAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        if (demo?.Student is not null) return demo.Require(userId).Survey;

        return await db.ExperimentSurveys
            .AsNoTracking()
            .SingleOrDefaultAsync(
                survey =>
                    survey.ExperimentSession.UserId == userId,
                cancellationToken);
    }

    public async Task<ExperimentSurvey> SubmitAsync(
        string userId,
        ExperimentSurveyViewModel model,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(model);

        var session = demo?.Student is not null ? demo.Require(userId).Session : await db.ExperimentSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.UserId == userId,
                cancellationToken);

        if (session is null)
        {
            throw new InvalidOperationException(
                "Bạn chưa tạo phiên trải nghiệm.");
        }

        if (session.Phase != ExperimentPhase.Completed)
        {
            throw new InvalidOperationException(
                "Bạn cần hoàn thành phiên trải nghiệm trước khi gửi khảo sát.");
        }

        var existing = await GetAsync(
            userId,
            cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        int mc1 = RequireChoice(model.Mc1Answer, 3, "MC1");
        int mc2 = RequireChoice(model.Mc2Answer, 3, "MC2");

        int predictability = RequireRating(
            model.Q1Rating,
            "Q1");

        int q2 = RequireRating(model.Q2Rating, "Q2");
        int q3 = RequireRating(model.Q3Rating, "Q3");

        int overallSatisfaction = RequireRating(
            model.Q4Rating,
            "Q4");

        int q5 = RequireRating(model.Q5Rating, "Q5");
        int q6 = RequireRating(model.Q6Rating, "Q6");
        int q7 = RequireRating(model.Q7Rating, "Q7");
        int q8 = RequireRating(model.Q8Rating, "Q8");
        int q9 = RequireRating(model.Q9Rating, "Q9");
        int q10 = RequireRating(model.Q10Rating, "Q10");
        int q11 = RequireRating(model.Q11Rating, "Q11");
        int q12 = RequireRating(model.Q12Rating, "Q12");
        int q13 = RequireRating(model.Q13Rating, "Q13");
        int q14 = RequireRating(model.Q14Rating, "Q14");
        int q15 = RequireRating(model.Q15Rating, "Q15");

        if (model.Comment is { Length: > 2000 })
        {
            throw new ArgumentException(
                "Góp ý không được vượt quá 2.000 ký tự.");
        }

        string? comment = string.IsNullOrWhiteSpace(model.Comment)
            ? null
            : model.Comment.Trim();

        var survey = new ExperimentSurvey
        {
            ExperimentSessionId = session.Id,
            Mc1Answer = mc1,
            Mc2Answer = mc2,
            PredictabilityRating = predictability,
            Q1Rating = predictability,
            Q2Rating = q2,
            Q3Rating = q3,
            // Keep legacy fields synchronized for compatibility with old exports/data.
            SubmitFindabilityRating = q2,
            LayoutSatisfactionRating = q3,
            OverallSatisfactionRating = overallSatisfaction,
            Q4Rating = overallSatisfaction,
            Q5Rating = q5,
            Q6Rating = q6,
            Q7Rating = q7,
            Q8Rating = q8,
            Q9Rating = q9,
            Q10Rating = q10,
            Q11Rating = q11,
            Q12Rating = q12,
            Q13Rating = q13,
            Q14Rating = q14,
            Q15Rating = q15,
            Comment = comment,
            SubmittedAtUtc = DateTime.UtcNow
        };

        if (demo?.Student is not null)
        {
            survey.Id = 1;
            survey.ExperimentSession = session;
            demo.Require(userId).Survey = survey;
            return survey;
        }
        db.ExperimentSurveys.Add(survey);

        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return survey;
        }
        catch (DbUpdateException)
        {
            // Hai yêu cầu có thể cùng gửi khảo sát cho một phiên.
            // Index duy nhất giữ lại một bản trả lời.
            db.Entry(survey).State = EntityState.Detached;

            var savedByAnotherRequest = await GetAsync(
                userId,
                cancellationToken);

            if (savedByAnotherRequest is not null)
            {
                return savedByAnotherRequest;
            }

            // Nếu chưa có bản khảo sát, giữ nguyên lỗi database.
            throw;
        }
    }

    private static int RequireRating(
        int? rating,
        string question)
    {
        if (rating is not int value || value < 1 || value > 5)
        {
            throw new ArgumentException(
                $"Vui lòng chọn điểm từ 1 đến 5 cho {question}.");
        }

        return value;
    }

    private static int RequireChoice(
        int? answer,
        int max,
        string question)
    {
        if (answer is not int value || value < 1 || value > max)
        {
            throw new ArgumentException(
                $"Vui lòng chọn một phương án hợp lệ cho {question}.");
        }

        return value;
    }
}
