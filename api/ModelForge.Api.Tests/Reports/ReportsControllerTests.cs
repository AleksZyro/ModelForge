using System.Net.Http.Json;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Tests.Reports;

public sealed class ReportsControllerTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Report_Exports_Are_Available()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var runs = await client.GetFromJsonAsync<PagedResponse<RunSummaryDto>>("/api/runs");
        var completedRun = runs!.Items.First(item => item.Status == RunStatus.Completed);

        var json = await client.GetFromJsonAsync<ReportExportDto>($"/api/reports/{completedRun.Id}/json");
        var csv = await client.GetStringAsync($"/api/reports/{completedRun.Id}/csv");
        var markdown = await client.GetStringAsync($"/api/reports/{completedRun.Id}/markdown");

        Assert.NotNull(json);
        Assert.Equal(completedRun.Name, json!.Run.Name);
        Assert.Contains("model,case,category", csv);
        Assert.Contains("#", markdown);
    }
}
