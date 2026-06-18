using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/benchmark-suites")]
[Authorize]
public sealed class BenchmarkSuitesController(IBenchmarkSuiteService benchmarkSuiteService) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<BenchmarkSuiteDto>> GetSuites([FromQuery] QueryParameters query, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.GetSuitesAsync(User.GetRequiredUserId(), query, cancellationToken);
    }

    [HttpGet("{id:guid}")]
    public Task<BenchmarkSuiteDto> GetSuite(Guid id, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.GetSuiteAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpPost]
    public Task<BenchmarkSuiteDto> CreateSuite(UpsertSuiteRequest request, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.CreateSuiteAsync(User.GetRequiredUserId(), request, cancellationToken);
    }

    [HttpPut("{id:guid}")]
    public Task<BenchmarkSuiteDto> UpdateSuite(Guid id, UpsertSuiteRequest request, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.UpdateSuiteAsync(User.GetRequiredUserId(), id, request, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteSuite(Guid id, CancellationToken cancellationToken)
    {
        await benchmarkSuiteService.DeleteSuiteAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/duplicate")]
    public Task<BenchmarkSuiteDto> DuplicateSuite(Guid id, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.DuplicateSuiteAsync(User.GetRequiredUserId(), id, cancellationToken);
    }

    [HttpGet("{id:guid}/export")]
    public async Task<IActionResult> Export(Guid id, CancellationToken cancellationToken)
    {
        var json = await benchmarkSuiteService.ExportSuiteJsonAsync(User.GetRequiredUserId(), id, cancellationToken);
        return File(System.Text.Encoding.UTF8.GetBytes(json), "application/json", $"benchmark-suite-{id}.json");
    }

    [HttpPost("import")]
    public Task<BenchmarkSuiteDto> Import(ImportSuiteRequest request, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.ImportSuiteAsync(User.GetRequiredUserId(), request, cancellationToken);
    }

    [HttpPost("{suiteId:guid}/cases")]
    public Task<BenchmarkCaseDto> AddCase(Guid suiteId, UpsertBenchmarkCaseRequest request, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.AddCaseAsync(User.GetRequiredUserId(), suiteId, request, cancellationToken);
    }

    [HttpPut("{suiteId:guid}/cases/order")]
    public async Task<IActionResult> ReorderCases(Guid suiteId, ReorderCasesRequest request, CancellationToken cancellationToken)
    {
        await benchmarkSuiteService.ReorderCasesAsync(User.GetRequiredUserId(), suiteId, request, cancellationToken);
        return Ok(new ApiMessageResponse("Case order updated."));
    }
}
