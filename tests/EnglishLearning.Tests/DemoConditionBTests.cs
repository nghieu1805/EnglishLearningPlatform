using EnglishLearning.Application.Services;
using EnglishLearning.Domain.Entities;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Infrastructure.Identity;
using EnglishLearning.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EnglishLearning.Tests;

public class DemoConditionBTests
{
    [Fact]
    public async Task FreshStudentsCanRepeatConditionBAcceptAndRejectWithoutChangingEarlierSessions()
    {
        using var factory = new CustomWebApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var experiments = scope.ServiceProvider.GetRequiredService<ExperimentService>();
        var tasks = scope.ServiceProvider.GetRequiredService<ExperimentTaskService>();
        var quizzes = scope.ServiceProvider.GetRequiredService<QuizService>();
        var topic = new Topic { Name = "Demo learning", IsPublished = true,
            Grade = new Grade { Number = 6, Name = "Grade 6" } };
        foreach (var id in new[] { 12, 13, 14 })
            db.Exercises.Add(new Exercise { Id = id, Topic = topic, Title = "Assignment " + id,
                Questions = [new Question { Prompt = "Choose the English word.",
                    Answers = [new Answer { Text = "Book", IsCorrect = true }, new Answer { Text = "Other" }] }] });
        await db.SaveChangesAsync();

        var previousSessionIds = new List<int>();
        foreach (var accepted in new[] { true, false })
        {
            var student = new ApplicationUser { UserName = "demo-" + Guid.NewGuid() + "@ulearn.invalid",
                DisplayName = "Isolated demo test", EmailConfirmed = true };
            student.Email = student.UserName;
            Assert.True((await users.CreateAsync(student)).Succeeded);
            var session = await experiments.CreateTestSessionAsync(student.Id, ExperimentMode.B);
            foreach (var id in new[] { 12, 13 }) await CompleteQuiz(id, student.Id);
            Assert.Equal(ExperimentPhase.Adaptation, (await experiments.GetAsync(student.Id))!.Phase);
            Assert.Null((await experiments.GetAsync(student.Id))!.AdaptationAccepted);

            await experiments.DecideAdaptationAsync(student.Id, accepted);
            Assert.Equal(ExperimentPhase.Measurement, (await experiments.GetAsync(student.Id))!.Phase);
            var measurement = await tasks.StartOrResumeAsync(student.Id, 14)
                ?? throw new InvalidOperationException("Measurement task missing.");
            Assert.Equal(accepted, measurement.SubmitMoved);
            await CompleteQuiz(14, student.Id);
            Assert.Equal(ExperimentPhase.Completed, (await experiments.GetAsync(student.Id))!.Phase);
            Assert.Equal(accepted, (await experiments.GetAsync(student.Id))!.AdaptationAccepted);
            // The existing mechanism must preserve a group's assignment and first decision.
            Assert.Equal(ExperimentMode.B, (await experiments.CreateTestSessionAsync(student.Id, ExperimentMode.A)).Mode);
            await experiments.DecideAdaptationAsync(student.Id, !accepted);
            Assert.Equal(accepted, (await experiments.GetAsync(student.Id))!.AdaptationAccepted);
            foreach (var earlier in previousSessionIds)
            {
                var preserved = await db.ExperimentSessions.AsNoTracking().SingleAsync(item => item.Id == earlier);
                Assert.Equal(ExperimentPhase.Completed, preserved.Phase);
                Assert.True(preserved.AdaptationAccepted);
            }
            previousSessionIds.Add(session.Id);
        }
        Assert.Equal(2, await db.ExperimentSessions.CountAsync());
        Assert.Equal(6, await db.QuizAttempts.CountAsync());

        async Task CompleteQuiz(int id, string userId)
        {
            var task = await tasks.StartOrResumeAsync(userId, id)
                ?? throw new InvalidOperationException("Experiment task missing.");
            var questions = await db.Questions.Include(item => item.Answers).Where(item => item.ExerciseId == id).ToListAsync();
            var selections = questions.ToDictionary(item => item.Id, item => item.Answers.Single(answer => answer.IsCorrect).Id);
            var attempt = await quizzes.SubmitAsync(id, userId, selections);
            Assert.NotNull(attempt);
            await tasks.CompleteAsync(userId, task.AttemptToken, attempt.Value);
        }
    }
}
