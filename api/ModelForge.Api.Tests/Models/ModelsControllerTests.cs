using System.Net.Http.Json;
using ModelForge.Api.Contracts;
using ModelForge.Api.Domain;

namespace ModelForge.Api.Tests.Models;

public sealed class ModelsControllerTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Create_Model_Stores_Masked_Api_Key()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var response = await client.PostAsJsonAsync("/api/models", new UpsertModelRequest
        {
            DisplayName = "Custom OpenAI",
            Description = "Integration test model",
            Provider = ModelProvider.OpenAiCompatible,
            ModelName = "gpt-test",
            BaseUrl = "https://example.com",
            Tags = ["test"],
            ContextWindow = 8192,
            SupportsStreaming = true,
            SupportsJsonMode = true,
            MaxOutputTokens = 512,
            RequestTimeoutSeconds = 30,
            IsEnabled = true,
            ApiKey = "sk-test-secret-1234"
        });

        response.EnsureSuccessStatusCode();
        var model = await response.Content.ReadFromJsonAsync<ModelEndpointDto>();

        Assert.NotNull(model);
        Assert.NotEqual("sk-test-secret-1234", model!.MaskedApiKey);
        Assert.Contains("1234", model.MaskedApiKey);

        var loaded = await client.GetFromJsonAsync<ModelEndpointDto>($"/api/models/{model.Id}");
        Assert.NotNull(loaded);
        Assert.Equal(model.MaskedApiKey, loaded!.MaskedApiKey);
    }
}
