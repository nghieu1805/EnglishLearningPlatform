using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using EnglishLearning.Domain.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace EnglishLearning.Web.Services;

// Only opaque authentication handles leave this process. No Identity entity is created.
public sealed class DemoMemory
{
    public const string Scheme = "LocalDemo";
    public const string Cookie = "ULEARN.Demo.Session";
    private readonly ConcurrentDictionary<string, DemoStudent> students = new();

    public (string Token, DemoStudent Student) Create()
    {
        foreach (var entry in students.Where(entry => entry.Value.Expires <= DateTimeOffset.UtcNow))
            students.TryRemove(entry.Key, out _);
        if (students.Count >= 100) throw new InvalidOperationException("Demo capacity reached. Restart the application.");
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var student = new DemoStudent();
        students[token] = student;
        return (token, student);
    }

    public DemoStudent? Find(string? token) => token is not null
        && students.TryGetValue(token, out var student) && student.Expires > DateTimeOffset.UtcNow ? student : null;
    public void Remove(string? token) { if (token is not null) students.TryRemove(token, out _); }
}

public sealed class DemoStudent
{
    public string UserId { get; } = "ulearn-demo-" + Guid.NewGuid().ToString("N");
    public DateTimeOffset Expires { get; } = DateTimeOffset.UtcNow.AddHours(8);
    public SemaphoreSlim Gate { get; } = new(1, 1);
    public ExperimentSession? Session { get; set; }
    public List<ExperimentTask> Tasks { get; } = [];
    public List<QuizAttempt> Attempts { get; } = [];
    public List<ExperimentEvent> Events { get; } = [];
    public ExperimentAdaptationLog? Adaptation { get; set; }
    public ExperimentSurvey? Survey { get; set; }
}

public sealed class DemoRequest(DemoMode mode, DemoMemory memory, IHttpContextAccessor accessor)
{
    public DemoStudent? Student => mode.Enabled && accessor.HttpContext is { } context
        && mode.Allows(context) && context.User.Identity?.AuthenticationType == DemoMemory.Scheme
        ? memory.Find(context.Request.Cookies[DemoMemory.Cookie]) : null;

    public DemoStudent Require(string userId)
    {
        var student = Student;
        if (student is null || student.UserId != userId)
            throw new InvalidOperationException("A current local demo identity is required.");
        return student;
    }
}

public sealed class DemoAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, DemoMode mode, DemoMemory memory)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var student = mode.Allows(Context) ? memory.Find(Request.Cookies[DemoMemory.Cookie]) : null;
        if (student is null) return Task.FromResult(AuthenticateResult.NoResult());
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, student.UserId),
            new Claim(ClaimTypes.Name, "ULEARN Demo Student"),
            new Claim(ClaimTypes.Role, "Student")], DemoMemory.Scheme));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Redirect("/Account/Login");
        return Task.CompletedTask;
    }
}
