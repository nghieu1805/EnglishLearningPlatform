using EnglishLearning.Application.Interfaces;
using EnglishLearning.Domain.Enums;
using EnglishLearning.Web.Services;
using EnglishLearning.Web.ViewModels;
using EnglishLearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace EnglishLearning.Web.Controllers;

public class DictionaryController(
    ILearningRepository repository,
    DictionaryApiService dictionaryApi,
    ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? q,
        CancellationToken cancellationToken)
    {
        string query = q?.Trim() ?? string.Empty;

        var model = new DictionaryPage
        {
            Query = query,
            HasSearched =
                !string.IsNullOrWhiteSpace(query)
        };

        await LoadCurrentGradeWordsAsync(model);

        if (!model.HasSearched)
        {
            await LoadStatusesAsync(model);
            return View(model);
        }

        if (query.Length > 100)
        {
            model.ErrorMessage =
                "Từ khóa không được dài quá 100 ký tự.";

            return View(model);
        }

        model.Results =
            await repository.SearchAsync(query);

        if (model.Results.Count > 0)
        {
            await LoadStatusesAsync(model);

            return View(model);
        }

        model.ExternalResult =
            await dictionaryApi.SearchAsync(
                query,
                cancellationToken);

        if (!model.ExternalResult.IsAvailable)
        {
            model.ErrorMessage =
                model.ExternalResult.ErrorMessage;
        }

        return View(model);
    }

    private async Task LoadCurrentGradeWordsAsync(DictionaryPage model)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        int? gradeNumber = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.CurrentGrade)
            .FirstOrDefaultAsync();

        if (!gradeNumber.HasValue)
        {
            return;
        }

        model.GradeName = $"Lớp {gradeNumber.Value}";
        model.GradeVocabulary = await db.Vocabularies
            .AsNoTracking()
            .Include(word => word.Topic)
                .ThenInclude(topic => topic!.Grade)
            .Include(word => word.TopicSource)
            .Include(word => word.Examples)
            .Include(word => word.Audios)
            .AsSplitQuery()
            .Where(word => word.Topic != null &&
                word.Topic.IsPublished &&
                word.Topic.Grade!.Number == gradeNumber.Value)
            .OrderBy(word => word.Topic!.Name)
            .ThenBy(word => word.Word)
            .ToListAsync();
    }

    private async Task LoadStatusesAsync(
        DictionaryPage model)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        string? userId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        var progress =
            await repository.ProgressAsync(userId);

        var resultIds =
            model.Results
                .Concat(model.GradeVocabulary)
                .Select(result => result.Id)
                .ToHashSet();

        model.Statuses = progress
            .Where(item =>
                resultIds.Contains(
                    item.VocabularyId))
            .ToDictionary(
                item => item.VocabularyId,
                item => item.Status);
    }
}
