using EnglishLearning.Application.Interfaces;
using EnglishLearning.Domain.Entities;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Infrastructure.Repositories;

namespace EnglishLearning.Web.Services;

public sealed class DemoLearningRepository(LearningRepository content, DemoRequest request) : ILearningRepository
{
    public Task<List<Grade>> GradesAsync() => content.GradesAsync();
    public Task<List<Topic>> TopicsAsync(int gradeId) => content.TopicsAsync(gradeId);
    public Task<Topic?> TopicAsync(int id) => content.TopicAsync(id);
    public Task<List<Vocabulary>> SearchAsync(string term) => content.SearchAsync(term);
    public Task<Exercise?> ExerciseAsync(int id) => content.ExerciseAsync(id);
    public Task SaveProgressAsync(string userId, int vocabularyId, LearningStatus status)
        => throw new ArgumentException("Learning progress writes are disabled in Demo Mode.");
    public Task<List<UserVocabularyProgress>> ProgressAsync(string userId)
    { request.Require(userId); return Task.FromResult(new List<UserVocabularyProgress>()); }
    public Task<List<QuizAttempt>> HistoryAsync(string userId)
        => Task.FromResult(request.Require(userId).Attempts.OrderByDescending(attempt => attempt.SubmittedAtUtc).ToList());
    public async Task<int> SaveAttemptAsync(QuizAttempt attempt)
    {
        var student = request.Require(attempt.UserId);
        if (student.Attempts.Count >= 100) throw new InvalidOperationException("Start a fresh demo student to continue.");
        attempt.Exercise = await content.ExerciseAsync(attempt.ExerciseId)
            ?? throw new InvalidOperationException("Quiz is unavailable.");
        attempt.Id = student.Attempts.Count + 1;
        student.Attempts.Add(attempt);
        return attempt.Id;
    }
    public Task<QuizAttempt?> AttemptAsync(int id, string userId)
        => Task.FromResult(request.Require(userId).Attempts.SingleOrDefault(attempt => attempt.Id == id));
}
