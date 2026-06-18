using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ModelForge.Api.Contracts;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Controllers;

[ApiController]
[Route("api/benchmark-cases")]
[Authorize]
public sealed class BenchmarkCasesController(IBenchmarkSuiteService benchmarkSuiteService) : ControllerBase
{
    [HttpPut("{id:guid}")]
    public Task<BenchmarkCaseDto> UpdateCase(Guid id, UpsertBenchmarkCaseRequest request, CancellationToken cancellationToken)
    {
        return benchmarkSuiteService.UpdateCaseAsync(User.GetRequiredUserId(), id, request, cancellationToken);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteCase(Guid id, CancellationToken cancellationToken)
    {
        await benchmarkSuiteService.DeleteCaseAsync(User.GetRequiredUserId(), id, cancellationToken);
        return NoContent();
    }
}
