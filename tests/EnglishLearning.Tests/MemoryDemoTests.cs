using System.Net;
using System.Security.Claims;
using EnglishLearning.Application.Services;
using EnglishLearning.Domain.Entities;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Data;
using EnglishLearning.Infrastructure.Repositories;
using EnglishLearning.Web.Services;
using EnglishLearning.Web.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EnglishLearning.Tests;

public class MemoryDemoTests
{
    [Theory]
    [InlineData(ExperimentMode.A, true, true)]
    [InlineData(ExperimentMode.B, true, true)]
    [InlineData(ExperimentMode.B, false, false)]
    [InlineData(ExperimentMode.C, true, false)]
    [InlineData(ExperimentMode.D, true, false)]
    [InlineData(ExperimentMode.D, false, false)]
    public async Task RealQuizScoringAndPhasesWorkWithoutIdentityOrResearchWrites(ExperimentMode mode, bool accepted, bool moved)
    {
        using var factory = new CustomWebApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var source = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var topic = new Topic { Name = "Test content", IsPublished = true, Grade = new Grade { Number = 6, Name = "Grade 6" } };
        foreach (var id in new[] { 12, 13, 14 })
            source.Exercises.Add(new Exercise { Id = id, Topic = topic, Title = "Assignment " + id,
                Questions = [new Question { Prompt = "Choose a word.", Answers = [new Answer { Text = "Book", IsCorrect = true }, new Answer { Text = "Other" }] }] });
        await source.SaveChangesAsync(); // Existing isolated SQLite fixture only.
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(source.Database.GetDbConnection())
            .AddInterceptors(new DemoWriteProtection(), new DemoSaveProtection()).Options);
        var memory = new DemoMemory();
        var (token, student) = memory.Create();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Host = new HostString("localhost", 5091);
        context.Request.Headers.Cookie = DemoMemory.Cookie + "=" + token;
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, student.UserId)], DemoMemory.Scheme));
        var modeConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DemoMode:Enabled"] = "true" }).Build();
        var demo = new DemoRequest(new DemoMode(modeConfig, scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>()), memory,
            new HttpContextAccessor { HttpContext = context });
        var engine = new DemoExperiment(demo);
        var experiments = new ExperimentService(db, demo, engine);
        var tasks = new ExperimentTaskService(db, demo, engine);
        var repository = new DemoLearningRepository(new LearningRepository(db), demo);
        var quizzes = new QuizService(repository);

        Assert.Throws<InvalidOperationException>(() => demo.Require("existing-participant"));
        var session = await experiments.CreateTestSessionAsync(student.UserId, mode);
        await Complete(12);
        await Complete(13);
        Assert.Equal(ExperimentService.RequiresApproval(mode) ? ExperimentPhase.Adaptation : ExperimentPhase.Measurement, session.Phase);
        if (ExperimentService.RequiresApproval(mode))
        {
            Assert.False(session.AdaptationApplied);
            Assert.Null(session.AdaptationAccepted);
            await experiments.DecideAdaptationAsync(student.UserId, accepted);
            await experiments.DecideAdaptationAsync(student.UserId, !accepted);
            Assert.Equal(accepted, session.AdaptationAccepted);
        }
        var measurement = await tasks.StartOrResumeAsync(student.UserId, 14);
        Assert.Equal(moved, measurement!.SubmitMoved);
        Assert.Equal(moved, student.Adaptation!.SubmitMoved);
        await Complete(14);
        Assert.Equal(ExperimentPhase.Completed, session.Phase);
        Assert.Equal(3, student.Attempts.Count);
        Assert.All(student.Attempts, attempt => Assert.Equal(attempt.Total, attempt.Correct));
        var surveys = new ExperimentSurveyService(db, demo);
        var surveyModel = new ExperimentSurveyViewModel
        {
            Mc1Answer = 1, Mc2Answer = 2,
            Q1Rating = 3, Q2Rating = 3, Q3Rating = 3, Q4Rating = 3, Q5Rating = 3,
            Q6Rating = 3, Q7Rating = 3, Q8Rating = 3, Q9Rating = 3, Q10Rating = 3,
            Q11Rating = 3, Q12Rating = 3, Q13Rating = 3, Q14Rating = 3, Q15Rating = 3
        };
        var survey = await surveys.SubmitAsync(student.UserId, surveyModel);
        Assert.Same(survey, await surveys.GetAsync(student.UserId));
        Assert.Same(survey, await surveys.SubmitAsync(student.UserId, surveyModel));
        Assert.Equal(mode, (await experiments.CreateTestSessionAsync(student.UserId, ExperimentMode.A)).Mode);
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Empty(await db.ExperimentSessions.ToListAsync());
        Assert.Empty(await db.ExperimentTasks.ToListAsync());
        Assert.Empty(await db.QuizAttempts.ToListAsync());
        Assert.Empty(await db.QuizAnswers.ToListAsync());
        Assert.Empty(await db.ExperimentEvents.ToListAsync());
        Assert.Empty(await db.ExperimentSurveys.ToListAsync());
        Assert.Empty(await db.StudyHistories.ToListAsync());
        Assert.Null(new DemoMemory().Find(token));
        await Assert.ThrowsAsync<ArgumentException>(() => repository.SaveProgressAsync(student.UserId, 1, LearningStatus.Learned));

        async Task Complete(int exerciseId)
        {
            var task = await tasks.StartOrResumeAsync(student.UserId, exerciseId);
            var exercise = await repository.ExerciseAsync(exerciseId);
            var selections = exercise!.Questions.ToDictionary(question => question.Id, question => question.Answers.Single(answer => answer.IsCorrect).Id);
            var attempt = await quizzes.SubmitAsync(exerciseId, student.UserId, selections);
            await tasks.CompleteAsync(student.UserId, task!.AttemptToken, attempt!.Value);
            await tasks.CompleteAsync(student.UserId, task.AttemptToken, attempt.Value);
        }
    }

    [Fact]
    public async Task ProtectionBlocksTrackedBulkAndRawWritesThroughEveryExecutionApi()
    {
        using var factory = new CustomWebApplicationFactory();
        using var scope = factory.Services.CreateScope();
        var source = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(source.Database.GetDbConnection())
            .AddInterceptors(new DemoWriteProtection(), new DemoSaveProtection()).Options);
        db.Grades.Add(new Grade { Number = 6, Name = "Must not persist" });
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Throws<InvalidOperationException>(() => db.Grades.ExecuteUpdate(setters => setters.SetProperty(grade => grade.Name, "blocked")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Grades.ExecuteUpdateAsync(setters => setters.SetProperty(grade => grade.Name, "blocked")));
        Assert.Throws<InvalidOperationException>(() => db.Database.ExecuteSqlRaw("DELETE FROM Grades"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM Grades"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Grades.FromSqlRaw("DELETE FROM Grades RETURNING *").ToListAsync());
        Assert.Empty(await source.Grades.ToListAsync());
    }
}
