using System.Net.Http.Json;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Tests.Runs;

public sealed class RunsControllerTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Create_Run_Computes_Total_Job_Count()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var suites = await client.GetFromJsonAsync<PagedResponse<BenchmarkSuiteDto>>("/api/benchmark-suites");
        var models = await client.GetFromJsonAsync<PagedResponse<ModelEndpointDto>>("/api/models?includeDisabled=true");

        var suite = Assert.Single(suites!.Items.Where(item => item.Name == "General Intelligence"));
        var selectedModels = models!.Items.Take(2).ToArray();

        var response = await client.PostAsJsonAsync("/api/runs", new CreateRunRequest
        {
            SuiteId = suite.Id,
            ModelIds = selectedModels.Select(item => item.Id).ToList(),
            Temperature = 0.4m,
            TopP = 1m,
            MaxTokens = 256,
            Repetitions = 2,
            RequestTimeoutSeconds = 30,
            UseStreaming = true,
            Parallelism = 2,
            RankingProfile = RankingProfile.Balanced
        });

        response.EnsureSuccessStatusCode();
        var run = await response.Content.ReadFromJsonAsync<RunSummaryDto>();

        Assert.NotNull(run);
        Assert.Equal(suite.CaseCount * selectedModels.Length * 2, run!.TotalJobs);
    }

    [Fact]
    public async Task Cancel_Run_Sets_Cancellation_Request()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var pendingRun = await CreateQueuedRunAsync(client);

        var cancelResponse = await client.PostAsync($"/api/runs/{pendingRun.Id}/cancel", null);
        cancelResponse.EnsureSuccessStatusCode();

        var run = await client.GetFromJsonAsync<RunDetailDto>($"/api/runs/{pendingRun.Id}");
        Assert.NotNull(run);
        Assert.True(run!.CancellationRequested);
    }

    [Fact]
    public async Task Comparison_Returns_Ranked_Entries()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var runs = await client.GetFromJsonAsync<PagedResponse<RunSummaryDto>>("/api/runs");
        var completedRun = runs!.Items.First(item => item.Status == RunStatus.Completed);

        var comparison = await client.GetFromJsonAsync<RunComparisonDto>($"/api/runs/{completedRun.Id}/comparison?profile=Balanced");

        Assert.NotNull(comparison);
        Assert.NotEmpty(comparison!.Rankings);
        Assert.Equal(1, comparison.Rankings.Min(entry => entry.Rank));
    }

    private static async Task<RunSummaryDto> CreateQueuedRunAsync(HttpClient client)
    {
        var suites = await client.GetFromJsonAsync<PagedResponse<BenchmarkSuiteDto>>("/api/benchmark-suites");
        var models = await client.GetFromJsonAsync<PagedResponse<ModelEndpointDto>>("/api/models?includeDisabled=true");

        var suite = Assert.Single(suites!.Items.Where(item => item.Name == "General Intelligence"));
        var selectedModel = Assert.Single(models!.Items.Take(1));

        var response = await client.PostAsJsonAsync("/api/runs", new CreateRunRequest
        {
            Name = "Cancellation test run",
            SuiteId = suite.Id,
            ModelIds = [selectedModel.Id],
            Temperature = 0.4m,
            TopP = 1m,
            MaxTokens = 256,
            Repetitions = 1,
            RequestTimeoutSeconds = 30,
            UseStreaming = true,
            Parallelism = 1,
            RankingProfile = RankingProfile.Balanced
        });

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RunSummaryDto>())!;
    }
}
