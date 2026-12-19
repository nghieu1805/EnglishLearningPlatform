using EnglishLearning.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using EnglishLearning.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using EnglishLearning.Domain.Enums;

namespace EnglishLearning.Web.Controllers;

[Authorize]
[ResponseCache(
    Duration = 0,
    Location = ResponseCacheLocation.None,
    NoStore = true)]
public class ExperimentController(
    ExperimentService experimentService,
    IWebHostEnvironment environment,
    ApplicationDbContext db, DemoRequest? demo = null) : Controller
{
    
[HttpGet]
public async Task<IActionResult> Index(
    CancellationToken cancellationToken)
{
    var userId = User.FindFirstValue(
        ClaimTypes.NameIdentifier);

    if (string.IsNullOrWhiteSpace(userId))
    {
        return Challenge();
    }

    var session = await experimentService.GetAsync(
        userId,
        cancellationToken);

    ViewData["NextQuizId"] = null;
    ViewData["NextQuizLabel"] = null;

    if (session is not null)
    {
        var tasks = demo?.Student is { } student
            ? student.Tasks.Where(task => task.Phase == session.Phase).OrderBy(task => task.TaskNumber).ToList()
            : await db.ExperimentTasks
            .AsNoTracking()
            .Where(task =>
                task.ExperimentSessionId == session.Id &&
                task.Phase == session.Phase)
            .OrderBy(task => task.TaskNumber)
            .ToListAsync(cancellationToken);

        // Nếu đang làm dở quiz, tiếp tục đúng quiz đó.
        var unfinishedTask = tasks.FirstOrDefault(
            task => task.CompletedAtUtc == null);

        if (unfinishedTask is not null)
        {
            ViewData["NextQuizId"] =
                unfinishedTask.ExerciseId;

            ViewData["NextQuizLabel"] =
                unfinishedTask.TaskNumber == 1 &&
                session.Phase == ExperimentPhase.Familiarisation
                    ? "Tiếp tục Assignment 01"
                    : session.Phase == ExperimentPhase.Familiarisation
                        ? "Tiếp tục Assignment 02"
                        : "Tiếp tục Assignment 03";
        }
        else if (session.Phase ==
                 ExperimentPhase.Familiarisation)
        {
            var completedCount = tasks.Count(
                task =>
                    task.CompletedAtUtc.HasValue &&
                    task.QuizAttemptId.HasValue);

            if (completedCount == 0)
            {
                ViewData["NextQuizId"] = 12;
                ViewData["NextQuizLabel"] =
                    "Bắt đầu Assignment 01";
            }
            else if (completedCount == 1)
            {
                ViewData["NextQuizId"] = 13;
                ViewData["NextQuizLabel"] =
                    "Bắt đầu Assignment 02";
            }
        }
        else if (session.Phase ==
                 ExperimentPhase.Measurement)
        {
            ViewData["NextQuizId"] = 14;
            ViewData["NextQuizLabel"] =
                "Bắt đầu Assignment 03";
        }
    }

    return View(session);
}


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await experimentService.GetOrCreateAsync(
            userId,
            cancellationToken);

        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartTest(
    ExperimentMode? mode,
    CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        if (!ModelState.IsValid ||
            !mode.HasValue ||
            !Enum.IsDefined(typeof(ExperimentMode), mode.Value))
        {
            return BadRequest("Nhóm kiểm thử không hợp lệ.");
        }

        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await experimentService.CreateTestSessionAsync(
            userId,
            mode.Value,
            cancellationToken);

        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TriggerAdaptation(
        CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var session = await experimentService.GetAsync(
            userId,
            cancellationToken);

        if (session is null)
        {
            return RedirectToAction(nameof(Index));
        }

        await experimentService.TriggerAdaptationAsync(
            userId,
            cancellationToken);

        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DecideAdaptation(
        bool? accepted,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        if (!ModelState.IsValid || !accepted.HasValue)
        {
            TempData["Message"] =
                "Vui lòng chọn áp dụng thay đổi hoặc giữ bố cục.";

            return RedirectToAction(nameof(Index));
        }

        await experimentService.DecideAdaptationAsync(
            userId,
            accepted.Value,
            cancellationToken);

        var session = await experimentService.GetAsync(
            userId,
            cancellationToken);

        if (session?.Phase == ExperimentPhase.Measurement &&
            session.AdaptationAccepted.HasValue)
        {
            return RedirectToAction(
                "Take",
                "Quiz",
                new { id = 14 });
        }

        return RedirectToAction(nameof(Index));
    }
}
