using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController(IReportService reportService) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public Task<ModelForge.Api.Contracts.ReportExportDto> GetReport(Guid id, CancellationToken cancellationToken)
    {
        return reportService.GetReportAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpGet("{id:guid}/json")]
    public async Task<IActionResult> GetJson(Guid id, CancellationToken cancellationToken)
    {
        var json = await reportService.GetJsonAsync(User.GetRequiredUserId(), id, cancellationToken);
        return Content(json, "application/json");
    }

    [HttpGet("{id:guid}/csv")]
    public async Task<IActionResult> GetCsv(Guid id, CancellationToken cancellationToken)
    {
        var csv = await reportService.GetCsvAsync(User.GetRequiredUserId(), id, cancellationToken);
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", $"report-{id}.csv");
    }

    [HttpGet("{id:guid}/markdown")]
    public async Task<IActionResult> GetMarkdown(Guid id, CancellationToken cancellationToken)
    {
        var markdown = await reportService.GetMarkdownAsync(User.GetRequiredUserId(), id, cancellationToken);
        return Content(markdown, "text/markdown");
    }

    [HttpGet("{id:guid}/print")]
    public async Task<IActionResult> GetPrint(Guid id, CancellationToken cancellationToken)
    {
        var html = await reportService.GetPrintHtmlAsync(User.GetRequiredUserId(), id, cancellationToken);
        return Content(html, "text/html");
    }
}
